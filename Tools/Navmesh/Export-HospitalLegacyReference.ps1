param(
    [string]$OutputDirectory = (Join-Path $PSScriptRoot '../../lumen-sante/obj/Navmesh/Hospital-Legacy/source')
)

$ErrorActionPreference = 'Stop'
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$sourceRpf = Join-Path $repoRoot 'Packages/Maps/Hospital-Legacy/dlc.rpf'
$sharpDxCore = Join-Path $repoRoot 'Dependencies/.nuget/sharpdx/4.2.0/lib/net45/SharpDX.dll'
$sharpDx = Join-Path $repoRoot 'Dependencies/.nuget/sharpdx.mathematics/4.2.0/lib/net45/SharpDX.Mathematics.dll'
$codeWalker = Join-Path $repoRoot 'Dependencies/.grzyClothTool/packages/Debug/CodeWalker.Core.dll'

foreach ($required in @($sourceRpf, $sharpDxCore, $sharpDx, $codeWalker)) {
    if (-not (Test-Path -LiteralPath $required)) {
        throw "Arquivo necessário não encontrado: $required"
    }
}

Add-Type -Path $sharpDxCore
Add-Type -Path $sharpDx
Add-Type -Path $codeWalker

$rpf = [CodeWalker.GameFiles.RpfFile]::new($sourceRpf, 'hospital')
$rpf.ScanStructure([Action[string]] { param($message) }, [Action[string]] { param($message) throw $message })
if ($rpf.LastError) { throw $rpf.LastError }

$wanted = @(
    'hi@id1_33_0.ybn',
    'id1_33_0.ybn',
    'id1_h_shell_1fl_col.ybn',
    'id1_h_shell_2fl_col.ybn',
    'id1_h_shell_1fl_milo_.ymap',
    'id1_h_shell_2fl_milo_.ymap',
    'id1_h_items.ytyp',
    'id1_h_shell_1fl.ytyp',
    'id1_h_shell_2fl.ytyp'
)

$entries = @($rpf.Children | ForEach-Object { $_.AllEntries } | Where-Object { $wanted -contains $_.Name })
foreach ($name in $wanted) {
    if (@($entries | Where-Object Name -eq $name).Count -ne 1) {
        throw "Esperado exatamente um arquivo $name no DLC."
    }
}

$output = [IO.Path]::GetFullPath($OutputDirectory)
[IO.Directory]::CreateDirectory($output) | Out-Null
$utf8 = [Text.UTF8Encoding]::new($false)
$manifest = @()
foreach ($entry in $entries) {
    $data = $entry.File.ExtractFile($entry)
    if (-not $data) { throw "Falha ao extrair $($entry.Path): $($entry.File.LastError)" }
    $xmlName = ''
    $xml = [CodeWalker.GameFiles.MetaXml]::GetXml($entry, $data, [ref]$xmlName, '')
    if (-not $xml -or -not $xmlName) { throw "Falha ao converter $($entry.Path) em XML." }
    [IO.File]::WriteAllText((Join-Path $output $xmlName), $xml, $utf8)
    $manifest += [pscustomobject]@{
        source = $entry.Path
        xml = $xmlName
        extracted_bytes = $data.Length
    }
}

$report = [pscustomobject]@{
    source = $sourceRpf
    source_sha256 = (Get-FileHash -LiteralPath $sourceRpf -Algorithm SHA256).Hash.ToLowerInvariant()
    generated_at_utc = [DateTime]::UtcNow.ToString('o')
    files = $manifest
}
[IO.File]::WriteAllText((Join-Path $output 'manifest.json'), ($report | ConvertTo-Json -Depth 5), $utf8)
Write-Output "Extraídos $($manifest.Count) arquivos originais em $output"
