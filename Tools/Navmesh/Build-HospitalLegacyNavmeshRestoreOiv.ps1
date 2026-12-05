#Requires -Version 5.1
[CmdletBinding()]
param(
    [string]$VanillaYnvPath = (Join-Path $PSScriptRoot '../../lumen-sante/obj/Navmesh/Hospital-Legacy/source/vanilla_navmesh_141_87.ynv'),
    [string]$OutputPath = (Join-Path $PSScriptRoot '../../Navmesh/Hospital-Legacy/Hospital-Legacy-Navmesh-Restore.oiv'),
    [switch]$DiagnosticRewrite
)

$ErrorActionPreference = 'Stop'
$ynv = (Resolve-Path -LiteralPath $VanillaYnvPath).Path
$output = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputPath)
if ([IO.Path]::GetExtension($output) -ine '.oiv') { throw 'Saida deve ser .oiv.' }
if (Test-Path -LiteralPath $output) { throw "O pacote ja existe: $output" }

$expectedHash = if ($DiagnosticRewrite) {
    '7626A7CF8470FFC42D65124A6C2EF28129073E1120C5B439F39A314AB8509649'
} else {
    '6EBD6FC57F12BBCAF56B58A9FFDAA1E277BFFE4FF636708B951C3FB65F4E0C77'
}
$sourceHash = (Get-FileHash -LiteralPath $ynv -Algorithm SHA256).Hash
if ($sourceHash -ne $expectedHash) { throw 'O YNV nao corresponde ao tile esperado.' }

$manifest = @'
<?xml version="1.0" encoding="UTF-8"?>
<package version="2.2" id="{E9673321-1884-4259-9F0C-9B9B5B036D89}" target="Five">
  <metadata>
    <name>Hospital-Legacy Navmesh Restore</name>
    <version><major>0</major><minor>1</minor><tag>Diagnostico</tag></version>
    <author><displayName>Lumen Sante</displayName></author>
    <description footerLink="" footerLinkTitle=""><![CDATA[Restaura somente o tile navmesh[141][87].ynv original do GTA V Legacy. Instale na pasta mods com o jogo fechado. O mapa hospital permanece instalado, mas sua navmesh interna de teste sera removida.]]></description>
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
    $manifest = $manifest.Replace('{E9673321-1884-4259-9F0C-9B9B5B036D89}',
        '{EBD05159-59BC-43B3-9201-FE9B0F9E3B71}')
    $manifest = $manifest.Replace('Hospital-Legacy Navmesh Restore',
        'Hospital-Legacy Vanilla Rewrite Diagnostic')
    $manifest = $manifest.Replace('Restaura somente o tile navmesh[141][87].ynv original do GTA V Legacy.',
        'Teste de diagnostico do tile original regravado pelo rage-cli. Se houver crash, reinstale o pacote Navmesh Restore.')
}
[xml]$xml = $manifest
if (!$xml.SelectSingleNode('/package/content/archive/archive/add[@source="navmesh[141][87].ynv"]')) {
    throw 'Manifesto OIV invalido.'
}

Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
[IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($output)) | Out-Null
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
        if ($zip.Entries.Count -ne 2) { throw 'Entradas OIV inesperadas.' }
        $entry = $zip.GetEntry('content/navmesh[141][87].ynv')
        if (!$entry -or !$zip.GetEntry('assembly.xml')) { throw 'Entradas OIV incompletas.' }
        $sha = [Security.Cryptography.SHA256]::Create()
        $stream = $entry.Open()
        try { $embeddedHash = [BitConverter]::ToString($sha.ComputeHash($stream)).Replace('-', '') }
        finally { $stream.Dispose(); $sha.Dispose() }
        if ($embeddedHash -ne $sourceHash) { throw 'O YNV incorporado difere da origem.' }
    } finally { $zip.Dispose() }
    [IO.File]::Move($staged, $output)
} catch {
    if (Test-Path -LiteralPath $staged) { Remove-Item -LiteralPath $staged }
    throw
}

[pscustomobject]@{
    oiv = $output
    sha256 = (Get-FileHash -LiteralPath $output -Algorithm SHA256).Hash
    vanilla_ynv_sha256 = $sourceHash
} | ConvertTo-Json
