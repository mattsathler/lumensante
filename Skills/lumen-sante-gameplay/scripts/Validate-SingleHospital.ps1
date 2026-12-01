#Requires -Version 5.1
[CmdletBinding()]
param([string]$AssemblyPath = 'lumen-sante/bin/Debug/lumen-sante.dll')
$ErrorActionPreference = 'Stop'
$repository = (Resolve-Path (Join-Path $PSScriptRoot '../../..')).Path
[void][Reflection.Assembly]::LoadFrom((Join-Path $repository 'Dependencies/RagePluginHookSDK.dll'))
$assembly = [Reflection.Assembly]::LoadFrom((Resolve-Path $AssemblyPath).Path)
Add-Type -AssemblyName System.Web.Extensions
$json = New-Object System.Web.Script.Serialization.JavaScriptSerializer
$json.MaxJsonLength = 16777216
$flags = [Reflection.BindingFlags]'Public,NonPublic,Static,Instance'
$root = Join-Path ([IO.Path]::GetTempPath()) ('lumen-single-' + [Guid]::NewGuid().ToString('N'))
$logger = [Action[string]]{ param($message) }
function Assert($value, $message) { if (!$value) { throw $message } }
function Put($path, $payload) {
    [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($path))
    [IO.File]::WriteAllText($path, $payload, [Text.UTF8Encoding]::new($false))
}
function Open($type, [string]$path) {
    $type.GetConstructor($flags, $null, [Type[]]@([string], [Action[string]]), $null).Invoke(@($path, $logger))
}
function Get($value, $property) { $value.GetType().GetProperty($property, $flags).GetValue($value) }
function Call($value, $method, [object[]]$arguments) {
    $unwrapped = New-Object 'object[]' $arguments.Length
    for ($index = 0; $index -lt $arguments.Length; $index++) { $unwrapped[$index] = $arguments[$index].PSObject.BaseObject }
    $value.GetType().GetMethod($method, $flags).Invoke($value, $unwrapped)
}
try {
    $sceneType = $assembly.GetType('lumen_sante.Gameplay.HospitalSceneReadiness', $true)
    $scene = [Activator]::CreateInstance($sceneType, $true)
    $observe = $sceneType.GetMethod('Observe', $flags)
    function Scene([bool]$available, [int]$player, [single]$distanceSquared, [bool]$collision, [long]$now) {
        [bool]$observe.Invoke($scene, @($available, $player, $distanceSquared, $collision, $now))
    }
    # Interior IDs are deliberately absent: a streamed custom map must not wait for a native interior.
    Assert (!(Scene $true 1 0 $true 0)) 'Scene must wait for stable collision.'
    Assert (!(Scene $true 1 0 $true 999)) 'Scene became ready too early.'
    Assert (Scene $true 1 0 $true 1000) 'Streamed custom hospital must become ready without an interior ID.'
    Assert (!(Scene $true 1 0 $false 1100)) 'Unloaded collision must reset readiness.'
    Assert (!(Scene $true 1 0 $true 2000)) 'Collision restoration must restart stability interval.'
    Assert (Scene $true 1 0 $true 3000) 'Restored collision did not become ready.'
    Assert (!(Scene $true 1 6401 $true 3100)) 'Far player must not spawn hospital population.'
    Assert (!(Scene $true 1 6400 $true 4000)) 'Returning to hospital must restart stability interval.'
    Assert (Scene $true 1 6400 $true 5000) 'Hospital radius boundary should be supported.'
    Assert (!(Scene $false 0 0 $true 5100)) 'Unavailable player must reset readiness.'
    Assert (!(Scene $true 1 0 $true 6000)) 'Player restoration must restart stability interval.'
    Assert (!(Scene $true 2 0 $true 7000)) 'A replacement player must restart stability interval.'
    Assert (Scene $true 2 0 $true 8000) 'Replacement player did not become ready.'
    Assert (!(Scene $true 2 0 $true 7500)) 'Clock rewind must restart stability interval.'
    Assert (!(Scene $true 2 ([single]::NaN) $true 9000)) 'Invalid distance must not create population.'
    Write-Output 'Hospital scene readiness passed: custom interior, stable collision, streaming loss, distance, player replacement and clock rewind.'
    foreach ($removed in @('HospitalCatalog','HospitalLayout','HospitalLayoutBindings','HospitalDuty','HospitalCalibration')) {
        Assert ($null -eq $assembly.GetType('lumen_sante.Gameplay.' + $removed)) "Expansion type remains: $removed"
    }
    Assert (@($assembly.GetManifestResourceNames() | Where-Object { $_ -match 'Hospital\.(central|st-fiacre)' }).Count -eq 0) 'Expansion definitions remain embedded.'
    $profilesType = $assembly.GetType('lumen_sante.Gameplay.DoctorProfiles', $true)
    $agendaType = $assembly.GetType('lumen_sante.Gameplay.MedicalAgenda', $true)
    $profiles = Open $profilesType $root
    $doctorA = [Guid]::NewGuid(); $doctorB = [Guid]::NewGuid()
    $pathA = Call $profiles AgendaPath @($doctorA)
    $pathB = Call $profiles AgendaPath @($doctorB)
    Assert ($pathA -ne $pathB -and $pathA -notmatch 'Hospitals') 'Agenda paths must depend only on doctor.'
    $relative = [IO.Path]::Combine('Agendas', $doctorA.ToString('N'), 'agenda.json')
    $source = Join-Path $root ('Hospitals/central-los-santos/' + $relative)
    $otherUnit = Join-Path $root ('Hospitals/st-fiacre/' + $relative)
    $now = [DateTime]::new(2026,11,30,8,0,0)
    $fresh = Open $agendaType $pathB
    Call $fresh Generate @($now, [Random]::new(8))
    Assert (Call $fresh Save @()) 'Could not seed agenda.'
    $payload = [IO.File]::ReadAllText($pathB)
    Put $source $payload
    Put $otherUnit 'other-unit-sentinel'
    Put $pathA '{"Version":1,"GeneratedThrough":0,"Appointments":[],"Records":[]}'
    $agenda = Open $agendaType $pathA
    Assert (Get $agenda Available) 'Valid Central agenda did not migrate.'
    Assert (@(Get $agenda Appointments).Count -gt 0) 'Migrated appointments missing.'
    Assert ([IO.File]::ReadAllText($pathA) -eq $payload) 'Central source not authoritative on initial migration.'
    Assert ([IO.File]::ReadAllText($source) -eq $payload) 'Source changed during migration.'
    Assert (@(Get-ChildItem -LiteralPath ([IO.Path]::GetDirectoryName($pathA)) -Filter '*.pre-single-hospital.*.bak').Count -eq 1) 'Conflicting destination not backed up.'
    Assert (Test-Path -LiteralPath ($pathA + '.single-hospital')) 'Migration completion missing.'
    Put $source 'invalid-after-completion'
    $again = Open $agendaType $pathA
    Assert (Get $again Available) 'Completed migration reapplied old source.'
    Assert ([IO.File]::ReadAllText($pathA) -eq $payload) 'Repeated load replaced migrated data.'
    Assert ([IO.File]::ReadAllText($otherUnit) -eq 'other-unit-sentinel') 'Other unit data changed.'
    $badRoot = Join-Path $root 'invalid-agenda'
    $badProfiles = Open $profilesType $badRoot
    $badPath = Call $badProfiles AgendaPath @($doctorA)
    Put $badPath $payload
    Put (Join-Path $badRoot ('Hospitals/central-los-santos/' + $relative)) '{bad-json'
    $badAgenda = Open $agendaType $badPath
    Assert (!(Get $badAgenda Available)) 'Invalid migration must disable the affected agenda.'
    Assert (!(Call $badAgenda Save @())) 'Unavailable agenda allowed save.'
    Assert ([IO.File]::ReadAllText($badPath) -eq $payload) 'Failed migration overwrote destination.'
    Assert (!(Test-Path -LiteralPath ($badPath + '.single-hospital'))) 'Failed migration marked complete.'
    $blockedRoot = Join-Path $root 'blocked-agenda'
    $blockedProfiles = Open $profilesType $blockedRoot
    $blockedPath = Call $blockedProfiles AgendaPath @($doctorA)
    Put (Join-Path $blockedRoot ('Hospitals/central-los-santos/' + $relative)) $payload
    [void][IO.Directory]::CreateDirectory($blockedPath)
    $blockedAgenda = Open $agendaType $blockedPath
    Assert (!(Get $blockedAgenda Available)) 'Failed publication left agenda writable.'
    Assert (!(Test-Path -LiteralPath ($blockedPath + '.single-hospital'))) 'Failed publication marked complete.'
    [IO.Directory]::Delete($blockedPath)
    $retriedAgenda = Open $agendaType $blockedPath
    Assert (Get $retriedAgenda Available) 'Migration did not recover after publication failure.'
    Assert ([IO.File]::ReadAllText($blockedPath) -eq $payload) 'Migration retry lost appointments.'

    $rosterType = $assembly.GetType('lumen_sante.Gameplay.StaffRoster', $true)
    $seedRoot = Join-Path $root 'roster-seed'
    $seed = Open $rosterType $seedRoot
    # Build a valid persistent roster without invoking native appearance generation.
    $staffData = [Activator]::CreateInstance($rosterType.GetNestedType('Data', $flags), $true)
    $staffData.HairRevision = 1
    $outfitType = $assembly.GetType('lumen_sante.Gameplay.DoctorProfiles+Outfit', $true)
    $faceType = $assembly.GetType('lumen_sante.Gameplay.DoctorProfiles+Appearance', $true)
    foreach ($role in @('doctor','surgeon','nurse')) {
        foreach ($female in @($false,$true)) {
            $uniform = [Activator]::CreateInstance($rosterType.GetNestedType('UniformDefinition', $flags), $true)
            $uniform.Role = $role; $uniform.Female = $female; $uniform.Outfit = [Activator]::CreateInstance($outfitType)
            $staffData.Uniforms.Add($uniform)
        }
    }
    foreach ($shift in 0..2) {
        foreach ($role in @('doctor','doctor','doctor','nurse')) {
            $member = [Activator]::CreateInstance($rosterType.GetNestedType('Member', $flags), $true)
            $member.Id = [Guid]::NewGuid().ToString('N'); $member.Name = 'Fixture'; $member.Role = $role
            $member.Face = [Activator]::CreateInstance($faceType)
            $member.Uniform = [Activator]::CreateInstance($outfitType)
            foreach ($day in 0..6) {
                $interval = [Activator]::CreateInstance($rosterType.GetNestedType('Interval', $flags), $true)
                $interval.StartMinute = $day * 1440 + $shift * 480; $interval.DurationMinutes = 480
                $member.Schedule.Add($interval)
            }
            $staffData.Staff.Add($member)
        }
    }
    Assert (Call $seed Commit @($staffData)) 'Could not seed staff.'
    $staffPayload = [IO.File]::ReadAllText((Join-Path $seedRoot 'staff.json'))
    $staffRoot = Join-Path $root 'roster-target'
    Put (Join-Path $staffRoot 'Hospitals/central-los-santos/staff.json') $staffPayload
    Put (Join-Path $staffRoot 'staff.json') 'old-root-sentinel'
    $staff = Open $rosterType $staffRoot
    Assert (Get $staff Available) 'Staff migration unavailable.'
    $seedIds = @($staffData.Staff | ForEach-Object Id) -join ','
    $staffIds = @((Get $staff Value).Staff | ForEach-Object Id) -join ','
    Assert ($staffIds -eq $seedIds) 'Staff identities changed during migration.'
    Assert (@(Get-ChildItem -LiteralPath $staffRoot -Filter '*.pre-single-hospital.*.bak').Count -eq 1) 'Staff destination backup missing.'
    $invalidStaffRoot = Join-Path $root 'invalid-staff'
    Put (Join-Path $invalidStaffRoot 'Hospitals/central-los-santos/staff.json') '{}'
    Put (Join-Path $invalidStaffRoot 'staff.json') 'preserve-staff'
    $invalidStaff = Open $rosterType $invalidStaffRoot
    Assert (!(Get $invalidStaff Available)) 'Invalid staff migration enabled new staff generation.'
    Assert ([IO.File]::ReadAllText((Join-Path $invalidStaffRoot 'staff.json')) -eq 'preserve-staff') 'Failed staff migration overwrote destination.'

    $checkpoint = $assembly.GetType('lumen_sante.Gameplay.HospitalCaseCheckpoint', $true)
    $load = $checkpoint.GetMethod('Load', $flags)
    $caseRoot = Join-Path $root 'checkpoint'
    $legacyPath = Join-Path $caseRoot 'Hospitals/central-los-santos/cases.json'
    Put $legacyPath '{"Version":1,"HospitalId":"central-los-santos","LayoutVersion":1,"Generation":42,"SavedAtTicks":0,"Cases":[]}'
    $casePath = Join-Path $caseRoot 'cases.json'
    $data = $load.Invoke($null, @([string]$casePath, $logger))
    Assert ($data.Version -eq 2 -and $data.Generation -eq 42) 'Checkpoint v1 was not upgraded to v2.'
    Assert ([IO.File]::ReadAllText($casePath) -notmatch 'HospitalId') 'Runtime checkpoint still serializes hospital identity.'
    Assert ([IO.File]::ReadAllText($legacyPath) -match 'HospitalId') 'Checkpoint original was not preserved.'
    $invalidCaseRoot = Join-Path $root 'invalid-checkpoint'
    Put (Join-Path $invalidCaseRoot 'Hospitals/central-los-santos/cases.json') '{"Version":1,"HospitalId":"st-fiacre","LayoutVersion":1,"Cases":[]}'
    $rejected = $false
    try { $null = $load.Invoke($null, @([string](Join-Path $invalidCaseRoot 'cases.json'), $logger)) } catch { $rejected = $true }
    Assert $rejected 'Legacy checkpoint from another unit was accepted.'
    Assert (!(Test-Path -LiteralPath (Join-Path $invalidCaseRoot 'cases.json'))) 'Invalid checkpoint was published.'
    Write-Output 'Single Hospital passed: expansion removal, doctor agendas, source precedence, backups, idempotence, staff identities, invalid data and checkpoint v1 migration.'
}
catch { Write-Output $_.ScriptStackTrace; throw }
finally {
    $resolved = [IO.Path]::GetFullPath($root)
    $tempBase = [IO.Path]::GetFullPath([IO.Path]::GetTempPath())
    if (!$resolved.StartsWith($tempBase, [StringComparison]::OrdinalIgnoreCase) -or !(Split-Path -Leaf $resolved).StartsWith('lumen-single-')) { throw 'Unsafe test cleanup path.' }
    if (Test-Path -LiteralPath $resolved) { Remove-Item -LiteralPath $resolved -Recurse -Force }
}
