#Requires -Version 5.1
[CmdletBinding()]
param(
    [string]$DlcPath = (Join-Path $PSScriptRoot '../../Packages/Maps/Hospital-Legacy/dlc.rpf'),
    [string]$YnvPath = (Join-Path $PSScriptRoot '../../lumen-sante/obj/Navmesh/Hospital-Legacy/preview/ground_floor_portals_probe.ynv'),
    [string]$OutputPath = (Join-Path $PSScriptRoot '../../Navmesh/Hospital-Legacy/Hospital-Legacy-Navmesh-Test.oiv')
)

$ErrorActionPreference = 'Stop'
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$dlc = (Resolve-Path -LiteralPath $DlcPath).Path
$ynv = (Resolve-Path -LiteralPath $YnvPath).Path
$output = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputPath)
if ([IO.Path]::GetExtension($output) -ine '.oiv') { throw 'Saída deve ser .oiv.' }
if (Test-Path -LiteralPath $output) { throw "O pacote já existe: $output" }
$expectedDlcHash = ((Get-Content (Join-Path $repoRoot 'Packages/Maps/Hospital-Legacy/dlc.sha256') -Raw).Trim().Split(' ')[0]).ToUpperInvariant()
$dlcHash = (Get-FileHash -LiteralPath $dlc -Algorithm SHA256).Hash
if ($dlcHash -ne $expectedDlcHash) { throw 'O DLC não corresponde ao Hospital-Legacy validado.' }

Add-Type -Path (Join-Path $repoRoot 'Dependencies/.nuget/sharpdx/4.2.0/lib/net45/SharpDX.dll')
Add-Type -Path (Join-Path $repoRoot 'Dependencies/.nuget/sharpdx.mathematics/4.2.0/lib/net45/SharpDX.Mathematics.dll')
Add-Type -Path (Join-Path $repoRoot 'Dependencies/.grzyClothTool/packages/Debug/CodeWalker.Core.dll')
$cell = [CodeWalker.GameFiles.YnvFile]::new()
$cell.Load([IO.File]::ReadAllBytes($ynv))
if ($cell.AreaID -ne 2947 -or $cell.Polys.Count -ne 3966) { throw 'YNV de prévia inesperado.' }

$manifest = @'
<?xml version="1.0" encoding="UTF-8"?>
<package version="2.2" id="{9A397747-143E-4C51-91E9-8F9F9179046B}" target="Five">
  <metadata>
    <name>Hospital-Legacy + Navmesh Test</name>
    <version><major>0</major><minor>1</minor><tag>Teste do térreo</tag></version>
    <author><displayName>Lumen Santé</displayName></author>
    <description footerLink="" footerLinkTitle=""><![CDATA[Instala o mapa Hospital-Legacy e uma navmesh parcial do térreo. Escolha a pasta mods com o GTA fechado. Escada e segundo piso ainda não estão navegáveis. Não instale junto com NP Hospital.]]></description>
  </metadata>
  <colors>
    <headerBackground useBlackTextColor="False">$FF23366A</headerBackground>
    <iconBackground>$FF3B5998</iconBackground>
  </colors>
  <content>
    <archive path="update\update.rpf" createIfNotExist="False" type="RPF7">
      <xml path="common\data\dlclist.xml">
        <add append="Last" xpath="/SMandatoryPacksData/Paths[not(Item[normalize-space(.)='dlcpacks:/hospital/' or normalize-space(.)='dlcpacks:\hospital\'])]">
          <Item>dlcpacks:/hospital/</Item>
        </add>
      </xml>
    </archive>
    <add source="dlc.rpf">update\x64\dlcpacks\hospital\dlc.rpf</add>
    <archive path="x64f.rpf" createIfNotExist="False" type="RPF7">
      <archive path="levels\gta5\navmeshes2.rpf" createIfNotExist="False" type="RPF7">
        <add source="navmesh[141][87].ynv">navmesh[141][87].ynv</add>
      </archive>
    </archive>
  </content>
</package>
'@
[xml]$xml = $manifest
if (!$xml.SelectSingleNode('/package/content/add[@source="dlc.rpf"]') -or
    !$xml.SelectSingleNode('/package/content/archive/archive/add[@source="navmesh[141][87].ynv"]') -or
    !$xml.SelectSingleNode('/package/content/archive/xml/add/Item[.="dlcpacks:/hospital/"]')) {
    throw 'Manifesto OIV incompleto.'
}

Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
[IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($output)) | Out-Null
$staged = $output + '.' + [Guid]::NewGuid().ToString('N') + '.tmp'
try {
    $zip = [IO.Compression.ZipFile]::Open($staged, 'Create')
    try {
        [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $dlc, 'content/dlc.rpf')
        [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $ynv, 'content/navmesh[141][87].ynv')
        $writer = [IO.StreamWriter]::new($zip.CreateEntry('assembly.xml').Open(), [Text.UTF8Encoding]::new($false))
        try { $writer.Write($manifest) } finally { $writer.Dispose() }
    } finally { $zip.Dispose() }

    $zip = [IO.Compression.ZipFile]::OpenRead($staged)
    try {
        $names = @($zip.Entries | ForEach-Object FullName)
        if ($names.Count -ne 3 -or $names -notcontains 'assembly.xml' -or
            $names -notcontains 'content/dlc.rpf' -or
            $names -notcontains 'content/navmesh[141][87].ynv') { throw 'Entradas OIV inesperadas.' }
        foreach ($pair in @(@('content/dlc.rpf', $dlc), @('content/navmesh[141][87].ynv', $ynv))) {
            $stream = $zip.GetEntry($pair[0]).Open()
            $sha = [Security.Cryptography.SHA256]::Create()
            try { $actual = [BitConverter]::ToString($sha.ComputeHash($stream)).Replace('-', '') }
            finally { $stream.Dispose(); $sha.Dispose() }
            if ($actual -ne (Get-FileHash -LiteralPath $pair[1] -Algorithm SHA256).Hash) {
                throw "Hash incorporado difere da origem: $($pair[0])"
            }
        }
    } finally { $zip.Dispose() }
    [IO.File]::Move($staged, $output)
} catch {
    if (Test-Path -LiteralPath $staged) { Remove-Item -LiteralPath $staged }
    throw
}

[pscustomobject]@{
    oiv = $output
    bytes = (Get-Item -LiteralPath $output).Length
    sha256 = (Get-FileHash -LiteralPath $output -Algorithm SHA256).Hash
    dlc_sha256 = $dlcHash
    ynv_sha256 = (Get-FileHash -LiteralPath $ynv -Algorithm SHA256).Hash
} | ConvertTo-Json
