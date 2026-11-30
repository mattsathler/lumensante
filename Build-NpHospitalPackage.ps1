#Requires -Version 5.1
[CmdletBinding()]
param(
    [string]$DlcPath = (Join-Path $PSScriptRoot 'Packages\Maps\NP-Hospital-Legacy\dlc.rpf'),
    [string]$OutputPath = (Join-Path $PSScriptRoot 'NP Hospital 4.0 - Legacy.oiv')
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$dlc = (Resolve-Path -LiteralPath $DlcPath).Path
$output = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputPath)
if ([IO.Path]::GetExtension($output) -ine '.oiv') { throw 'A saída deve ter extensão .oiv.' }

$manifest = @'
<?xml version="1.0" encoding="UTF-8"?>
<package version="2.2" id="{FFF8C930-9868-47B8-91EF-41AD9FA1A5A0}" target="Five">
  <metadata>
    <name>NP Hospital 4.0 - Legacy SP</name>
    <version><major>1</major><minor>0</minor></version>
    <author><displayName>Conversão Single Player / Lumen Santé</displayName></author>
    <description footerLink="" footerLinkTitle=""><![CDATA[Instalador independente do NP Hospital 4.0 para GTA V Legacy. Este mapa ocupa o mesmo prédio do hospital incluído no OIV Lumen Santé - Resources; use apenas um dos dois mapas. Instale na pasta mods.]]></description>
  </metadata>
  <colors>
    <headerBackground useBlackTextColor="False">$FF23366A</headerBackground>
    <iconBackground>$FF3B5998</iconBackground>
  </colors>
  <content>
    <archive path="update\update.rpf" createIfNotExist="False" type="RPF7">
      <xml path="common\data\dlclist.xml">
        <add append="Last" xpath="/SMandatoryPacksData/Paths[not(Item[normalize-space(.)='dlcpacks:/np_hospital/' or normalize-space(.)='dlcpacks:\np_hospital\'])]">
          <Item>dlcpacks:/np_hospital/</Item>
        </add>
      </xml>
    </archive>
    <add source="dlc.rpf">update\x64\dlcpacks\np_hospital\dlc.rpf</add>
  </content>
</package>
'@

[xml]$xml = $manifest
$description = $xml.SelectSingleNode('/package/metadata/description')
if (!$description -or !$description.HasAttribute('footerLink') -or !$description.HasAttribute('footerLinkTitle') -or
    !$xml.SelectSingleNode('/package/colors/headerBackground') -or !$xml.SelectSingleNode('/package/colors/iconBackground') -or
    !$xml.SelectSingleNode('/package/content/archive/xml/add/Item[.="dlcpacks:/np_hospital/"]') -or
    !$xml.SelectSingleNode('/package/content/add[@source="dlc.rpf"][.="update\x64\dlcpacks\np_hospital\dlc.rpf"]')) {
    throw 'Manifesto OIV incompleto ou com destino incorreto.'
}

$staged = $output + '.' + [Guid]::NewGuid().ToString('N') + '.tmp'
try {
    $zip = [IO.Compression.ZipFile]::Open($staged, 'Create')
    try {
        [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $dlc, 'content/dlc.rpf')
        $writer = [IO.StreamWriter]::new($zip.CreateEntry('assembly.xml').Open(), [Text.UTF8Encoding]::new($false))
        try { $writer.Write($manifest) } finally { $writer.Dispose() }
    } finally { $zip.Dispose() }

    $zip = [IO.Compression.ZipFile]::OpenRead($staged)
    try {
        $entries = @($zip.Entries | ForEach-Object FullName)
        if ($entries.Count -ne 2 -or $entries -notcontains 'assembly.xml' -or $entries -notcontains 'content/dlc.rpf') {
            throw 'Estrutura OIV inválida; esperado assembly.xml e content/dlc.rpf.'
        }
        $embedded = $zip.GetEntry('content/dlc.rpf').Open()
        $sha = [Security.Cryptography.SHA256]::Create()
        try { $embeddedHash = [BitConverter]::ToString($sha.ComputeHash($embedded)).Replace('-', '') }
        finally { $embedded.Dispose(); $sha.Dispose() }
        if ($embeddedHash -ne (Get-FileHash -LiteralPath $dlc -Algorithm SHA256).Hash) {
            throw 'SHA-256 do RPF no OIV diverge do DLC de origem.'
        }
        $reader = [IO.StreamReader]::new($zip.GetEntry('assembly.xml').Open())
        try { [xml]$reopenedManifest = $reader.ReadToEnd() } finally { $reader.Dispose() }
        if ($reopenedManifest.SelectSingleNode('/package/content/add[@source="dlc.rpf"]').InnerText -ne
            'update\x64\dlcpacks\np_hospital\dlc.rpf') { throw 'Destino do DLC no OIV reaberto está incorreto.' }
    } finally { $zip.Dispose() }

    if (Test-Path -LiteralPath $output) {
        $backup = $staged + '.bak'
        [IO.File]::Replace($staged, $output, $backup)
        Remove-Item -LiteralPath $backup
    } else {
        [IO.File]::Move($staged, $output)
    }
} finally {
    if (Test-Path -LiteralPath $staged) { Remove-Item -LiteralPath $staged }
}

Write-Output "OIV independente gerado e validado: $output"
