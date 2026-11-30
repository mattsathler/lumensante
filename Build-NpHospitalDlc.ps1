#Requires -Version 5.1
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$StreamDirectory,
    [string]$OutputPath = (Join-Path $PSScriptRoot 'Packages\Maps\NP-Hospital-Legacy\dlc.rpf'),
    [string]$CodeWalkerPath = 'C:\Users\Block\Desktop\DlcPackCreator v.1.1\CodeWalker.Core.dll'
)

$ErrorActionPreference = 'Stop'
$source = (Resolve-Path -LiteralPath $StreamDirectory).Path
$output = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputPath)
if (!(Test-Path -LiteralPath $source -PathType Container)) { throw 'StreamDirectory precisa apontar para a pasta stream do resource.' }
if (!(Test-Path -LiteralPath $CodeWalkerPath -PathType Leaf)) { throw "CodeWalker.Core.dll não encontrado: $CodeWalkerPath" }
if ([IO.Path]::GetExtension($output) -ine '.rpf') { throw 'A saída deve ter extensão .rpf.' }

$files = @(Get-ChildItem -LiteralPath $source -File | Sort-Object Name)
$allowedExtensions = @('.ydr', '.ytd', '.ybn', '.ymap', '.ytyp', '.ymf')
if ($files.Count -eq 0 -or @($files | Where-Object { $_.Extension.ToLowerInvariant() -notin $allowedExtensions }).Count -gt 0) {
    throw 'A pasta stream está vazia ou contém extensões sem regra de empacotamento.'
}
if (@($files | Group-Object { $_.Name.ToLowerInvariant() } | Where-Object Count -gt 1).Count -gt 0) {
    throw 'Há nomes duplicados sem distinção entre maiúsculas e minúsculas.'
}

Add-Type -Path $CodeWalkerPath
$encryption = [CodeWalker.GameFiles.RpfEncryption]::OPEN
$rootDirectory = Split-Path -Parent $output
[IO.Directory]::CreateDirectory($rootDirectory) | Out-Null
$scratch = Join-Path $rootDirectory ('.np-hospital-' + [Guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($scratch) | Out-Null

try {
    $models = @($files | Where-Object { $_.Extension.ToLowerInvariant() -in @('.ydr', '.ytd', '.ybn') })
    $metadata = @($files | Where-Object { $_.Extension.ToLowerInvariant() -in @('.ymap', '.ytyp', '.ymf') })
    if (@($metadata | Where-Object Extension -eq '.ymap').Count -eq 0 -or
        @($metadata | Where-Object Extension -eq '.ytyp').Count -eq 0 -or
        @($metadata | Where-Object { $_.Name -eq '_manifest.ymf' }).Count -eq 0) {
        throw 'O mapa precisa fornecer YMAP, YTYP e _manifest.ymf.'
    }

    $contentXml = @'
<?xml version="1.0" encoding="utf-8"?>
<CDataFileMgr__ContentsOfDataFileXml><disabledFiles /><includedXmlFiles /><includedDataFiles /><dataFiles>
  <Item><filename>dlc_np_hospital:/%PLATFORM%/levels/gta5/np_hospital.rpf</filename><fileType>RPF_FILE</fileType><overlay value="true" /><disabled value="true" /><persistent value="true" /></Item>
  <Item><filename>dlc_np_hospital:/%PLATFORM%/levels/gta5/np_hospital_metadata.rpf</filename><fileType>RPF_FILE</fileType><overlay value="true" /><disabled value="true" /><persistent value="true" /><contents>CONTENTS_DLC_MAP_DATA</contents></Item>
</dataFiles><contentChangeSets><Item><changeSetName>CCS_np_hospital_NG_STREAMING_MAP</changeSetName><filesToEnable>
  <Item>dlc_np_hospital:/%PLATFORM%/levels/gta5/np_hospital.rpf</Item>
  <Item>dlc_np_hospital:/%PLATFORM%/levels/gta5/np_hospital_metadata.rpf</Item>
</filesToEnable><executionConditions><activeChangesetConditions /><genericConditions>$level=MO_JIM_L11</genericConditions></executionConditions></Item></contentChangeSets><patchFiles /></CDataFileMgr__ContentsOfDataFileXml>
'@
    $setupXml = @'
<?xml version="1.0" encoding="utf-8"?>
<SSetupData><deviceName>dlc_np_hospital</deviceName><datFile>content.xml</datFile><timeStamp>29/11/2026 12:00:00 PM</timeStamp><nameHash>np_hospital</nameHash><contentChangeSets /><contentChangeSetGroups><Item><NameHash>GROUP_UPDATE_STREAMING</NameHash><ContentChangeSets><Item>CCS_np_hospital_NG_STREAMING_MAP</Item></ContentChangeSets></Item></contentChangeSetGroups><startupScript /><scriptCallstackSize value="0" /><type>EXTRACONTENT_LEVEL_PACK</type><order value="2" /><minorOrder value="0" /><isLevelPack value="true" /><dependencyPackHash /><requiredVersion /><subPackCount value="0" /></SSetupData>
'@
    $workingOuterPath = Join-Path $scratch 'dlc.rpf'
    $outer = [CodeWalker.GameFiles.RpfFile]::CreateNew($scratch, 'dlc.rpf', $encryption)
    [void][CodeWalker.GameFiles.RpfFile]::CreateFile($outer.Root, 'content.xml', [Text.Encoding]::UTF8.GetBytes($contentXml), $true)
    [void][CodeWalker.GameFiles.RpfFile]::CreateFile($outer.Root, 'setup2.xml', [Text.Encoding]::UTF8.GetBytes($setupXml), $true)
    $x64 = [CodeWalker.GameFiles.RpfFile]::CreateDirectory($outer.Root, 'x64')
    $levels = [CodeWalker.GameFiles.RpfFile]::CreateDirectory($x64, 'levels')
    $gta5 = [CodeWalker.GameFiles.RpfFile]::CreateDirectory($levels, 'gta5')
    $modelArchive = [CodeWalker.GameFiles.RpfFile]::CreateNew($gta5, 'np_hospital.rpf', $encryption)
    $metadataArchive = [CodeWalker.GameFiles.RpfFile]::CreateNew($gta5, 'np_hospital_metadata.rpf', $encryption)
    foreach ($file in $models) {
        [void][CodeWalker.GameFiles.RpfFile]::CreateFile($modelArchive.Root, $file.Name,
            [IO.File]::ReadAllBytes($file.FullName), $true)
    }
    foreach ($file in $metadata) {
        [void][CodeWalker.GameFiles.RpfFile]::CreateFile($metadataArchive.Root, $file.Name,
            [IO.File]::ReadAllBytes($file.FullName), $true)
    }

    # Re-open both nested archives and compare each extracted resource with its input.
    $checkOuter = [CodeWalker.GameFiles.RpfFile]::new($workingOuterPath, 'dlc.rpf')
    $scanErrors = [Collections.Generic.List[string]]::new()
    $checkOuter.ScanStructure($null, [Action[string]] { param($message) $scanErrors.Add($message) })
    if ($scanErrors.Count -gt 0) { throw ('Falha ao ler o DLC recém-gerado: ' + ($scanErrors -join '; ')) }
    $contentEntry = $checkOuter.AllEntries | Where-Object { $_.Path.EndsWith('content.xml', [StringComparison]::OrdinalIgnoreCase) } | Select-Object -First 1
    $setupEntry = $checkOuter.AllEntries | Where-Object { $_.Path.EndsWith('setup2.xml', [StringComparison]::OrdinalIgnoreCase) } | Select-Object -First 1
    if (!$contentEntry -or !$setupEntry) { throw 'content.xml ou setup2.xml ausente no DLC.' }
    [xml]$checkContent = [Text.Encoding]::UTF8.GetString($checkOuter.ExtractFile([CodeWalker.GameFiles.RpfFileEntry]$contentEntry))
    [xml]$checkSetup = [Text.Encoding]::UTF8.GetString($checkOuter.ExtractFile([CodeWalker.GameFiles.RpfFileEntry]$setupEntry))
    $expectedNames = @(
        'dlc_np_hospital:/%PLATFORM%/levels/gta5/np_hospital.rpf',
        'dlc_np_hospital:/%PLATFORM%/levels/gta5/np_hospital_metadata.rpf'
    )
    $rpfItems = @($checkContent.SelectNodes('/CDataFileMgr__ContentsOfDataFileXml/dataFiles/Item[fileType="RPF_FILE"]'))
    $actualNames = @($rpfItems | ForEach-Object { $_.filename })
    $enabledNames = @($checkContent.SelectNodes('/CDataFileMgr__ContentsOfDataFileXml/contentChangeSets/Item/filesToEnable/Item') | ForEach-Object { $_.InnerText })
    if (($actualNames -join '|') -ne ($expectedNames -join '|') -or ($enabledNames -join '|') -ne ($expectedNames -join '|')) {
        throw 'As referências RPF_FILE e filesToEnable não correspondem ao pack NP Hospital.'
    }
    foreach ($item in $rpfItems) {
        if ($item.overlay.value -ne 'true' -or $item.disabled.value -ne 'true' -or $item.persistent.value -ne 'true') {
            throw "Flags de ativação inválidos: $($item.filename)"
        }
    }
    if ($rpfItems[1].contents -ne 'CONTENTS_DLC_MAP_DATA' -or
        $checkSetup.SSetupData.deviceName -ne 'dlc_np_hospital' -or
        $checkSetup.SSetupData.nameHash -ne 'np_hospital' -or
        $checkSetup.SSetupData.type -ne 'EXTRACONTENT_LEVEL_PACK' -or
        $checkSetup.SSetupData.contentChangeSetGroups.Item.NameHash -ne 'GROUP_UPDATE_STREAMING' -or
        $checkContent.CDataFileMgr__ContentsOfDataFileXml.contentChangeSets.Item.executionConditions.genericConditions -ne '$level=MO_JIM_L11') {
        throw 'Metadata de level pack não corresponde à configuração validada.'
    }
    foreach ($name in @('np_hospital.rpf', 'np_hospital_metadata.rpf')) {
        $entry = $checkOuter.AllEntries | Where-Object { $_.Path.EndsWith('\' + $name, [StringComparison]::OrdinalIgnoreCase) } | Select-Object -First 1
        if (!$entry) { throw "RPF interno ausente: $name" }
        $nestedPath = Join-Path $scratch $name
        [IO.File]::WriteAllBytes($nestedPath, $checkOuter.ExtractFile([CodeWalker.GameFiles.RpfFileEntry]$entry))
        $nested = [CodeWalker.GameFiles.RpfFile]::new($nestedPath, $name)
        $nested.ScanStructure($null, [Action[string]] { param($message) $scanErrors.Add($message) })
        if ($scanErrors.Count -gt 0) { throw ('Falha ao abrir ' + $name + ': ' + ($scanErrors -join '; ')) }
        $expected = if ($name -eq 'np_hospital.rpf') { $models } else { $metadata }
        foreach ($file in $expected) {
            $resource = $nested.AllEntries | Where-Object { $_.Path.EndsWith('\' + $file.Name, [StringComparison]::OrdinalIgnoreCase) } | Select-Object -First 1
            if (!$resource) { throw "Arquivo ausente no RPF: $($file.Name)" }
            $extracted = $nested.ExtractFile([CodeWalker.GameFiles.RpfFileEntry]$resource)
            $original = [IO.File]::ReadAllBytes($file.FullName)
            $isRsc7 = $original.Length -ge 16 -and [BitConverter]::ToUInt32($original, 0) -eq 927159122
            if ($isRsc7 -and $resource.GetType().Name -ne 'RpfResourceFileEntry') {
                throw "RSC7 entry has the wrong type: $($file.Name)"
            }
            if (!$isRsc7 -and $resource.GetType().Name -eq 'RpfResourceFileEntry') {
                throw "Non-RSC7 entry was written as a resource: $($file.Name)"
            }
            if ($isRsc7) {
                $compressedPayload = New-Object byte[] ($original.Length - 16)
                [Array]::Copy($original, 16, $compressedPayload, 0, $compressedPayload.Length)
                $normalizedSource = [CodeWalker.GameFiles.ResourceBuilder]::Decompress($compressedPayload)
            } else {
                $normalizedSource = $original
            }
            $sha = [Security.Cryptography.SHA256]::Create()
            try { $sourceHash = [BitConverter]::ToString($sha.ComputeHash($normalizedSource)).Replace('-', '') }
            finally { $sha.Dispose() }
            $sha = [Security.Cryptography.SHA256]::Create()
            try { $extractHash = [BitConverter]::ToString($sha.ComputeHash($extracted)).Replace('-', '') }
            finally { $sha.Dispose() }
            if ($sourceHash -ne $extractHash) {
                $firstDifference = 0
                while ($firstDifference -lt [Math]::Min($extracted.Length, $normalizedSource.Length) -and
                    $extracted[$firstDifference] -eq $normalizedSource[$firstDifference]) { $firstDifference++ }
                Write-Verbose ("Hash divergente {0}: fonte={1} bytes/{2}, extraído={3} bytes/{4}, primeira diferença={5}, início fonte={6}, início extraído={7}" -f
                    $file.Name, $normalizedSource.Length, $sourceHash, $extracted.Length, $extractHash, $firstDifference,
                    [BitConverter]::ToString($normalizedSource[0..([Math]::Min(15, $normalizedSource.Length - 1))]),
                    [BitConverter]::ToString($extracted[0..([Math]::Min(15, $extracted.Length - 1))]))
                throw "SHA-256 divergente após extração: $($file.Name)"
            }
        }
    }
    if (Test-Path -LiteralPath $output) {
        $backup = Join-Path $scratch 'previous-dlc.rpf'
        [IO.File]::Replace($workingOuterPath, $output, $backup)
    } else {
        [IO.File]::Move($workingOuterPath, $output)
    }
    Write-Output "DLC NP Hospital gerado e verificado: $output"
    Write-Output "Assets preservados: $($files.Count) ($($models.Count) modelos/colisões, $($metadata.Count) metadata)."
} finally {
    $scratchFull = [IO.Path]::GetFullPath($scratch)
    $rootFull = [IO.Path]::GetFullPath($rootDirectory).TrimEnd('\') + '\'
    if (!$scratchFull.StartsWith($rootFull, [StringComparison]::OrdinalIgnoreCase)) {
        throw "Diretório temporário fora da pasta de saída: $scratchFull"
    }
    if (Test-Path -LiteralPath $scratchFull) { Remove-Item -LiteralPath $scratchFull -Recurse -Force }
}
