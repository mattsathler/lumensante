#Requires -Version 5.1
[CmdletBinding()]
param(
    [string]$SourceDirectory = (Join-Path $PSScriptRoot 'Packages\Resources'),
    [string]$HospitalDlcPath = (Join-Path $PSScriptRoot 'Packages\Maps\Hospital-Legacy\dlc.rpf'),
    [string]$OutputPath = (Join-Path $PSScriptRoot 'Lumen Santé - Resources.oiv')
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$output = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputPath)
if ([IO.Path]::GetExtension($output) -ine '.oiv') { throw 'A saída deve ser .oiv.' }
[xml]$manifest = [IO.File]::ReadAllText((Join-Path $SourceDirectory 'assembly.xml'))
$description = $manifest.SelectSingleNode('/package/metadata/description')
if (!$description -or !$description.HasAttribute('footerLink') -or
    !$description.HasAttribute('footerLinkTitle') -or
    !$manifest.SelectSingleNode('/package/colors/headerBackground') -or
    !$manifest.SelectSingleNode('/package/colors/iconBackground')) {
    throw 'Metadados OpenIV incompletos no assembly.xml.'
}
$expectedMaps = @(
    @{ Source = 'maps/hospital/dlc.rpf'; Target = 'update\x64\dlcpacks\hospital\dlc.rpf'; DlcPath = 'dlcpacks:/hospital/' }
)
foreach ($map in $expectedMaps) {
    $add = @($manifest.SelectNodes('/package/content/add[@source]') | Where-Object { $_.GetAttribute('source') -eq $map.Source })
    if ($add.Count -ne 1 -or $add[0].InnerText -ne $map.Target) { throw "Destino de DLC inválido ou ausente: $($map.Source)" }
    $listed = @($manifest.SelectNodes('/package/content/archive/xml') | Where-Object { $_.GetAttribute('path') -eq 'common\data\dlclist.xml' } |
        ForEach-Object { $_.SelectNodes('add/Item') } | ForEach-Object { $_.InnerText })
    if ($listed -notcontains $map.DlcPath) { throw "dlclist.xml não registra $($map.DlcPath)" }
}
if ($description.FirstChild.NodeType -ne [System.Xml.XmlNodeType]::CDATA) {
    $text = $description.InnerText
    foreach ($child in @($description.ChildNodes)) { [void]$description.RemoveChild($child) }
    [void]$description.AppendChild($manifest.CreateCDataSection($text))
}
$inputs = @{}
foreach ($file in Get-ChildItem -LiteralPath (Join-Path $SourceDirectory 'content') -Recurse -File) {
    $relative = $file.FullName.Substring((Resolve-Path $SourceDirectory).Path.Length + 1).Replace('\','/')
    $inputs[$relative] = $file.FullName
}
$inputs['content/maps/hospital/dlc.rpf'] = (Resolve-Path -LiteralPath $HospitalDlcPath).Path
foreach ($add in $manifest.SelectNodes('//add[@source]')) {
    if (!$inputs.ContainsKey('content/' + $add.source.Replace('\','/'))) { throw "Recurso ausente: $($add.source)" }
}
$staged = $output + '.' + [Guid]::NewGuid().ToString('N') + '.tmp'
try {
    $zip = [IO.Compression.ZipFile]::Open($staged, 'Create')
    try {
        foreach ($entry in $inputs.GetEnumerator()) {
            [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $entry.Value, $entry.Key)
        }
        $writer = [IO.StreamWriter]::new($zip.CreateEntry('assembly.xml').Open(), [Text.UTF8Encoding]::new($false))
        try { $writer.Write($manifest.OuterXml) } finally { $writer.Dispose() }
    } finally { $zip.Dispose() }
    $zip = [IO.Compression.ZipFile]::OpenRead($staged)
    try {
        foreach ($entry in $inputs.GetEnumerator()) {
            $stream = $zip.GetEntry($entry.Key).Open()
            $sha = [Security.Cryptography.SHA256]::Create()
            try { $hash = [BitConverter]::ToString($sha.ComputeHash($stream)).Replace('-','') }
            finally { $stream.Dispose(); $sha.Dispose() }
            if ($hash -ne (Get-FileHash -LiteralPath $entry.Value -Algorithm SHA256).Hash) { throw "Integridade inválida: $($entry.Key)" }
        }
    } finally { $zip.Dispose() }
    if (Test-Path -LiteralPath $output) { $backup = $staged + '.bak'; [IO.File]::Replace($staged, $output, $backup); Remove-Item -LiteralPath $backup }
    else { [IO.File]::Move($staged, $output) }
} finally {
    if (Test-Path -LiteralPath $staged) { Remove-Item -LiteralPath $staged }
}
Write-Output "OIV geral gerado e validado: $output"
