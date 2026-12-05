#Requires -Version 5.1
[CmdletBinding()]
param(
    [string]$YnvPath = (Join-Path $PSScriptRoot '../../lumen-sante/obj/Navmesh/Hospital-Legacy/preview/ground_floor_portals_probe.ynv'),
    [string]$OutputPath = (Join-Path $PSScriptRoot '../../Navmesh/Hospital-Legacy/Hospital-Legacy-Navmesh-Preview.oiv'),
    [switch]$DiagnosticRewrite,
    [switch]$DiagnosticFloor1,
    [switch]$DiagnosticFloors12
)

$ErrorActionPreference = 'Stop'
if (([int]$DiagnosticRewrite.IsPresent + [int]$DiagnosticFloor1.IsPresent + [int]$DiagnosticFloors12.IsPresent) -gt 1) {
    throw 'Selecione somente um modo de diagnostico.'
}
$ynv = (Resolve-Path -LiteralPath $YnvPath).Path
$output = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputPath)
if ([IO.Path]::GetExtension($output) -ine '.oiv') { throw 'Saída deve ser .oiv.' }
if (Test-Path -LiteralPath $output) { throw "O pacote já existe: $output" }

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
Add-Type -Path (Join-Path $repoRoot 'Dependencies/.nuget/sharpdx/4.2.0/lib/net45/SharpDX.dll')
Add-Type -Path (Join-Path $repoRoot 'Dependencies/.nuget/sharpdx.mathematics/4.2.0/lib/net45/SharpDX.Mathematics.dll')
Add-Type -Path (Join-Path $repoRoot 'Dependencies/.grzyClothTool/packages/Debug/CodeWalker.Core.dll')
$cell = [CodeWalker.GameFiles.YnvFile]::new()
$cell.Load([IO.File]::ReadAllBytes($ynv))
$expectedPolygonCount = if ($DiagnosticFloor1) { 3608 } elseif ($DiagnosticFloors12) { 3962 } else { 3966 }
if ($cell.AreaID -ne 2947 -or $cell.Polys.Count -ne $expectedPolygonCount) {
    throw "Esperado o YNV do Hospital-Legacy com $expectedPolygonCount poligonos."
}
$expectedDiagnosticHash = if ($DiagnosticRewrite) {
    'C511B321F64972F8FFEC1BA1E207CB3840FAB1AEF9CDF2D5B793DC6D76B32B0F'
} elseif ($DiagnosticFloor1) {
    '39F3F9DE864C32D52FE91D7A99E015146CB7A47043F5EEB0227E5C93F0DD710E'
} elseif ($DiagnosticFloors12) {
    'BC8269B96A6778F685C41B90094F703F3B9BD9CEC8CD5A5AECB14D89D6D82074'
}
if ($expectedDiagnosticHash -and (Get-FileHash -LiteralPath $ynv -Algorithm SHA256).Hash -ne $expectedDiagnosticHash) {
    throw 'O YNV nao corresponde ao diagnostico esperado.'
}

$manifest = @'
<?xml version="1.0" encoding="UTF-8"?>
<package version="2.2" id="{3C9BDE0B-7640-4BA4-B670-C4B504B9BA8B}" target="Five">
  <metadata>
    <name>Hospital-Legacy Navmesh Preview</name>
    <version><major>0</major><minor>1</minor><tag>Teste do térreo</tag></version>
    <author><displayName>Lumen Santé</displayName></author>
    <description footerLink="" footerLinkTitle=""><![CDATA[Prévia parcial da navegação do térreo para o Hospital-Legacy. Requer o mapa hospital instalado. Instale na pasta mods com o GTA fechado. O segundo piso ainda não está conectado.]]></description>
  </metadata>
  <colors>
    <headerBackground useBlackTextColor="False">$FF23366A</headerBackground>
    <iconBackground>$FF3B5998</iconBackground>
  </colors>
  <content>
    <archive path="x64f.rpf" createIfNotExist="False" type="RPF7">
      <archive path="levels\gta5\navmeshes2.rpf" createIfNotExist="False" type="RPF7">
        <add source="navmesh[141][87].ynv">navmesh[141][87].ynv</add>
      </archive>
    </archive>
  </content>
</package>
'@
if ($DiagnosticRewrite) {
    $manifest = $manifest.Replace('{3C9BDE0B-7640-4BA4-B670-C4B504B9BA8B}',
        '{094B3D43-3DF3-4DD2-B5FA-749D31545AFB}')
    $manifest = $manifest.Replace('Hospital-Legacy Navmesh Preview', 'Hospital-Legacy Navmesh Diagnostic Rewrite')
    $manifest = $manifest.Replace('Prévia parcial da navegação do térreo para o Hospital-Legacy.',
        'Teste de diagnostico com o YNV regravado pelo rage-cli. Se o GTA fechar novamente, instale o pacote Navmesh Restore.')
}
if ($DiagnosticFloor1) {
    $manifest = $manifest.Replace('{3C9BDE0B-7640-4BA4-B670-C4B504B9BA8B}',
        '{43B51B18-6882-47A1-A40E-0B4605E58158}')
    $manifest = $manifest.Replace('Hospital-Legacy Navmesh Preview', 'Hospital-Legacy Floor 1 Diagnostic')
    $manifest = $manifest.Replace('Prévia parcial da navegação do térreo para o Hospital-Legacy.',
        'Teste do primeiro piso sem pontes. Se houver crash, reinstale o pacote Navmesh Restore.')
}
if ($DiagnosticFloors12) {
    $manifest = $manifest.Replace('{3C9BDE0B-7640-4BA4-B670-C4B504B9BA8B}',
        '{56C37191-53D4-4118-83E2-54E0D2F115C2}')
    $manifest = $manifest.Replace('Hospital-Legacy Navmesh Preview', 'Hospital-Legacy Floors 1 and 2 Diagnostic')
    $manifest = $manifest.Replace('Prévia parcial da navegação do térreo para o Hospital-Legacy.',
        'Teste dos dois pisos sem pontes. Se houver crash, reinstale o pacote Navmesh Restore.')
}
[xml]$xml = $manifest
if (!$xml.SelectSingleNode('/package/content/archive/archive/add[@source="navmesh[141][87].ynv"]')) {
    throw 'Manifesto OIV inválido.'
}

Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$parent = [IO.Path]::GetDirectoryName($output)
[IO.Directory]::CreateDirectory($parent) | Out-Null
$staged = $output + '.' + [Guid]::NewGuid().ToString('N') + '.tmp'
try {
    $zip = [IO.Compression.ZipFile]::Open($staged, 'Create')
    try {
        [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $ynv, 'content/navmesh[141][87].ynv')
        $writer = [IO.StreamWriter]::new($zip.CreateEntry('assembly.xml').Open(), [Text.UTF8Encoding]::new($false))
        try { $writer.Write($manifest) } finally { $writer.Dispose() }
    } finally { $zip.Dispose() }

    $zip = [IO.Compression.ZipFile]::OpenRead($staged)
    try {
        $entries = @($zip.Entries | ForEach-Object FullName)
        if ($entries.Count -ne 2 -or $entries -notcontains 'assembly.xml' -or
            $entries -notcontains 'content/navmesh[141][87].ynv') { throw 'Entradas OIV inesperadas.' }
        $entry = $zip.GetEntry('content/navmesh[141][87].ynv')
        $stream = $entry.Open()
        $sha = [Security.Cryptography.SHA256]::Create()
        try { $embeddedHash = [BitConverter]::ToString($sha.ComputeHash($stream)).Replace('-', '') }
        finally { $stream.Dispose(); $sha.Dispose() }
        $sourceHash = (Get-FileHash -LiteralPath $ynv -Algorithm SHA256).Hash
        if ($embeddedHash -ne $sourceHash) { throw 'O YNV incorporado difere da origem.' }
    } finally { $zip.Dispose() }
    [IO.File]::Move($staged, $output)
} catch {
    if (Test-Path -LiteralPath $staged) { Remove-Item -LiteralPath $staged }
    throw
}

[pscustomobject]@{oiv=$output;ynv_sha256=$sourceHash;oiv_sha256=(Get-FileHash -LiteralPath $output -Algorithm SHA256).Hash} | ConvertTo-Json
