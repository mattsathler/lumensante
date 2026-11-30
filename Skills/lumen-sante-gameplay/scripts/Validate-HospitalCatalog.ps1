#Requires -Version 5.1
param([string]$AssemblyPath = 'lumen-sante/bin/Debug/lumen-sante.dll')
$ErrorActionPreference = 'Stop'
$assembly = [Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $AssemblyPath).Path)
$flags = [Reflection.BindingFlags]'NonPublic,Public,Static,Instance'
$type = $assembly.GetType('lumen_sante.Gameplay.HospitalCatalog', $true)
$load = $type.GetMethod('Load', $flags)
$get = $type.GetMethod('Get', $flags)
$canStart = $type.GetMethod('CanStart', $flags)
$slug = $type.GetMethod('IdFromName', $flags)
$temp = Join-Path ([IO.Path]::GetTempPath()) ('lumen-hospitals-' + [Guid]::NewGuid().ToString('N'))
$logger = [Action[string]] { param($message) }
function Assert($condition, [string]$message) { if (!$condition) { throw $message } }
function Load-Catalog { $load.Invoke($null, [object[]]@([string]$temp, [Action[string]]$logger)) }
function Can-Start($catalog, [string]$id) {
    $arguments = [object[]]@($id, $null)
    $result = $canStart.Invoke($catalog, $arguments)
    $script:lastStartReason = $arguments[1]
    return $result
}
try {
    Assert ($slug.Invoke($null, [object[]]@('St. Fiacre')) -eq 'st-fiacre') 'Hospital display names must produce safe stable IDs.'
    $accentedName = 'Centro M' + [char]0x00E9 + 'dico S' + [char]0x00E3 + 'o Lucas'
    $otherAccentedName = 'Lumen Sa' + [char]0x00FA + 'de'
    Assert ($slug.Invoke($null, [object[]]@($accentedName)) -eq 'centro-medico-sao-lucas') 'Hospital IDs must normalize Portuguese accents.'
    Assert ($slug.Invoke($null, [object[]]@($otherAccentedName)) -eq 'lumen-saude') 'Quoted hospital creation names should become a safe ID.'
    $catalog = Load-Catalog
    Assert ($null -ne $get.Invoke($catalog, @('central-los-santos'))) 'Central default is missing.'
    Assert (Can-Start $catalog 'central-los-santos') 'Central should be available with its bundled configuration.'
    Assert (!(Can-Start $catalog 'st-fiacre')) 'An uncalibrated St Fiacre must not start.'
    Assert (!(Can-Start $catalog 'missing')) 'An unknown hospital must not start.'
    $definitions = Join-Path $temp 'Hospitals/Definitions'
    $centralPath = Join-Path $definitions 'central-los-santos.json'
    $central = [IO.File]::ReadAllText($centralPath) | ConvertFrom-Json
    $central.Name = 'Central personalizado'
    $customText = $central | ConvertTo-Json -Depth 30
    [IO.File]::WriteAllText($centralPath, $customText)
    $catalog = Load-Catalog
    Assert ($get.Invoke($catalog, @('central-los-santos')).Name -eq 'Central personalizado') 'Player configuration was overwritten.'
    Assert ([IO.File]::ReadAllText($centralPath) -eq $customText) 'Loading changed user bytes.'
    # A fully specified third hospital is accepted without a hard-coded hospital ID.
    $custom = $customText | ConvertFrom-Json
    $custom.Id = 'hospital-b'
    $custom.Layout = 'configured-v1'
    $partial = $custom | ConvertTo-Json -Depth 30 | ConvertFrom-Json
    $partial.Id = 'hospital-partial'
    $partial.Enabled = $true
    $partial.Points = [pscustomobject]@{}
    $partial.Routes = [pscustomobject]@{}
    $partial | Add-Member -NotePropertyName DiagnosticRooms -NotePropertyValue @() -Force
    $partial | Add-Member -NotePropertyName InpatientRooms -NotePropertyValue @() -Force
    $partial | Add-Member -NotePropertyName AnchorGroups -NotePropertyValue @() -Force
    [IO.File]::WriteAllText((Join-Path $definitions 'hospital-partial.json'), ($partial | ConvertTo-Json -Depth 30))
    $catalog = Load-Catalog
    Assert (Can-Start $catalog 'hospital-partial') 'An enabled partial hospital without pathing, rooms, or anchors must remain selectable.'
    $partial.Points | Add-Member -NotePropertyName 'idle-point' -NotePropertyValue ([pscustomobject]@{ X=1; Y=2; Z=3; Heading=0 }) -Force
    foreach ($usage in @(@($true,$false), @($false,$true), @($true,$true), @($false,$false))) {
        $partial.AnchorGroups = @([pscustomobject]@{ Id='idle-1'; Name='Idle 1'; Kind='idle';
            AllowProfessionals=$usage[0]; AllowGeneral=$usage[1]; Anchors=[pscustomobject]@{idle='idle-point'} })
        [IO.File]::WriteAllText((Join-Path $definitions 'hospital-partial.json'), ($partial | ConvertTo-Json -Depth 30))
        $catalog = Load-Catalog
        Assert (Can-Start $catalog 'hospital-partial') 'Idle usage settings must be accepted without changing other anchors.'
        $loaded = $get.Invoke($catalog, @('hospital-partial'))
        $groups = $loaded.GetType().GetProperty('AnchorGroups', $flags).GetValue($loaded)
        Assert ($groups[0].AllowProfessionals -eq $usage[0] -and $groups[0].AllowGeneral -eq $usage[1]) 'Idle usage flags were not preserved.'
    }
    $fixturePoints = @('anchor-1','anchor-2','anchor-3','anchor-4','anchor-5','anchor-6','anchor-7','anchor-8','anchor-9','anchor-10')
    foreach ($key in $fixturePoints) {
        $point = [pscustomobject]@{ X=1; Y=2; Z=3; Heading=0; SeatedAnchorX=1; SeatedAnchorY=2; SeatedAnchorZ=3 }
        $custom.Points | Add-Member -NotePropertyName $key -NotePropertyValue $point -Force
    }
    $allKeys = @($custom.Points.PSObject.Properties.Name)
    $custom.Routes = [pscustomobject]@{ connected = $allKeys }
    $custom | Add-Member -NotePropertyName DiagnosticRooms -NotePropertyValue @(
        [pscustomobject]@{ Id='consultation'; Name='Consulta'; DoctorSeat='duty'; DoctorHeading=0;
            DoctorInteraction='duty'; PatientSeat='duty'; PatientHeading=0; Table='duty'; TableHeading=0;
            TableExit='duty'; Route='connected' }) -Force
    $custom | Add-Member -NotePropertyName InpatientRooms -NotePropertyValue @(
        [pscustomobject]@{ Id='bed'; Name='Leito'; Bed='duty'; Heading=0; InteractionPoint='duty'; Unit='ward' }) -Force
    $anchorKeys = @($allKeys | Select-Object -First 10)
    $custom | Add-Member -NotePropertyName AnchorGroups -NotePropertyValue @(
        [pscustomobject]@{ Id='diagnostic-1'; Name='Sala de Diagnóstico 1'; Kind='diagnostic'; Anchors=[pscustomobject]@{ medicalComputer=$anchorKeys[0]; patientChair=$anchorKeys[1]; bed=$anchorKeys[2] } },
        [pscustomobject]@{ Id='mri-1'; Name='Sala de MRI 1'; Kind='mri'; Anchors=[pscustomobject]@{ bed=$anchorKeys[3]; staffChair=$anchorKeys[4] } },
        [pscustomobject]@{ Id='xray-1'; Name='Sala de Raio X 1'; Kind='xray'; Anchors=[pscustomobject]@{ bed=$anchorKeys[5]; staffChair=$anchorKeys[6] } },
        [pscustomobject]@{ Id='laboratory-1'; Name='Laboratório 1'; Kind='laboratory'; Anchors=[pscustomobject]@{ analysisTable=$anchorKeys[7] } },
        [pscustomobject]@{ Id='ward-1'; Name='Leito de enfermaria 1'; Kind='ward'; Anchors=[pscustomobject]@{ bed=$anchorKeys[8] } },
        [pscustomobject]@{ Id='room-1'; Name='Quarto 1'; Kind='room'; Anchors=[pscustomobject]@{ bed=$anchorKeys[9] } }
    ) -Force
    $customPath = Join-Path $definitions 'hospital-b.json'
    [IO.File]::WriteAllText($customPath, ($custom | ConvertTo-Json -Depth 30))
    $catalog = Load-Catalog
    Assert (Can-Start $catalog 'hospital-b') ('Complete configured layout rejected: ' + $script:lastStartReason + ' ' + ($type.GetProperty('Diagnostics', $flags).GetValue($catalog) -join '; '))
    $custom.AnchorGroups[0].Anchors = [pscustomobject]@{ computer='duty'; patientChair='duty'; bed='duty' }
    [IO.File]::WriteAllText($customPath, ($custom | ConvertTo-Json -Depth 30))
    $catalog = Load-Catalog
    Assert (!(Can-Start $catalog 'hospital-b')) 'An unknown clinical anchor role was accepted.'
    $custom.AnchorGroups[0].Anchors = [pscustomobject]@{ medicalComputer=$anchorKeys[0]; patientChair=$anchorKeys[1]; bed=$anchorKeys[2] }
    [IO.File]::WriteAllText($customPath, ($custom | ConvertTo-Json -Depth 30))
    $custom.Routes.connected = @($allKeys) + @('missing-node')
    [IO.File]::WriteAllText($customPath, ($custom | ConvertTo-Json -Depth 30))
    $catalog = Load-Catalog
    Assert (!(Can-Start $catalog 'hospital-b')) 'An unknown graph node must be rejected without crashing the catalog.'
    $split = [int]($allKeys.Count / 2)
    $custom.Routes = [pscustomobject]@{ connected = @($allKeys[0..($split-1)]); two = @($allKeys[$split..($allKeys.Count-1)]) }
    [IO.File]::WriteAllText($customPath, ($custom | ConvertTo-Json -Depth 30))
    $catalog = Load-Catalog
    Assert (Can-Start $catalog 'hospital-b') 'Path connectivity must not block hospital activation.'
    $broken = Join-Path $definitions 'broken.json'
    [IO.File]::WriteAllText($broken, '{ invalid json')
    $catalog = Load-Catalog
    Assert (Can-Start $catalog 'central-los-santos') 'A broken neighboring definition disabled Central.'
    Assert ([IO.File]::ReadAllText($broken) -eq '{ invalid json') 'Broken definition must be preserved.'
    Assert ($null -eq $get.Invoke($catalog, @('broken'))) 'Broken definition was accepted.'
    $fiacrePath = Join-Path $definitions 'st-fiacre.json'
    $fiacre = [IO.File]::ReadAllText($fiacrePath) | ConvertFrom-Json
    $fiacre.Enabled = $true
    $fiacre.Layout = 'configured-v1'
    [IO.File]::WriteAllText($fiacrePath, ($fiacre | ConvertTo-Json -Depth 30))
    $catalog = Load-Catalog
    Assert (Can-Start $catalog 'st-fiacre') 'An enabled incomplete MLO must remain selectable while calibration is in progress.'
    $central.Routes | Add-Member -NotePropertyName 'invalid-route' -NotePropertyValue @('missing-node') -Force
    [IO.File]::WriteAllText($centralPath, ($central | ConvertTo-Json -Depth 30))
    $catalog = Load-Catalog
    Assert (!(Can-Start $catalog 'central-los-santos')) 'A broken graph reference was accepted.'
    $central.Routes.PSObject.Properties.Remove('invalid-route')
    $central.Id = '../outside'
    [IO.File]::WriteAllText($centralPath, ($central | ConvertTo-Json -Depth 30))
    $catalog = Load-Catalog
    Assert ($null -eq $get.Invoke($catalog, @('../outside'))) 'Unsafe hospital ID was accepted.'
    Write-Output 'Hospital defaults, partial activation, preservation, invalid JSON, optional pathing, anchor groups and safe IDs passed.'
}
finally {
    if ([IO.Directory]::Exists($temp)) { [IO.Directory]::Delete($temp, $true) }
}
