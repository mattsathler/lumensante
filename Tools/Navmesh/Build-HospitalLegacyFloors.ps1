param(
    [Parameter(Mandatory = $true)][string]$VanillaYnv,
    [Parameter(Mandatory = $true)][string]$NativeDirectory,
    [Parameter(Mandatory = $true)][string]$GtaExe,
    [Parameter(Mandatory = $true)][string]$OutputDirectory,
    [string]$RageExe = 'Dependencies/rage-cli/rage.exe',
    [string]$Floor1CollisionOverride
)

$ErrorActionPreference = 'Stop'
function FullPath([string]$path) {
    return (Resolve-Path -LiteralPath $path -ErrorAction Stop).Path
}

$rage = FullPath $RageExe
$vanilla = FullPath $VanillaYnv
$native = FullPath $NativeDirectory
$exe = FullPath $GtaExe
$output = [IO.Path]::GetFullPath($OutputDirectory)
[IO.Directory]::CreateDirectory($output) | Out-Null

$floor1Collision = FullPath (Join-Path $native 'hospital.rpf/id1_h_shell_1fl_col.ybn')
if ($Floor1CollisionOverride) { $floor1Collision = FullPath $Floor1CollisionOverride }
$floor2Collision = FullPath (Join-Path $native 'hospital.rpf/id1_h_shell_2fl_col.ybn')
$floor1Map = FullPath (Join-Path $native 'hospital_metadata.rpf/id1_h_shell_1fl_milo_.ymap')
$floor2Map = FullPath (Join-Path $native 'hospital_metadata.rpf/id1_h_shell_2fl_milo_.ymap')
$floor1Type = FullPath (Join-Path $native 'hospital_metadata.rpf/id1_h_shell_1fl.ytyp')
$floor2Type = FullPath (Join-Path $native 'hospital_metadata.rpf/id1_h_shell_2fl.ytyp')
$itemsType = FullPath (Join-Path $native 'hospital_metadata.rpf/id1_h_items.ytyp')

$floor1 = Join-Path $output 'full_floor1.ynv'
$floor2 = Join-Path $output 'full_floors_1_2.ynv'
$floor1Log = Join-Path $output 'build_floor1.log'
$floor2Log = Join-Path $output 'build_floor2.log'

# Windows PowerShell 5.1 trata stderr de programas nativos como erro terminante
# com ErrorActionPreference=Stop, mesmo quando o processo sai com código zero.
$ErrorActionPreference = 'Continue'
& $rage navmesh build $vanilla --ybn $floor1Collision --ymap $floor1Map `
    --ytyp $floor1Type --ytyp $itemsType --clip '1111,-1597,1154,-1524' `
    --floor-z 34.03 --game-props --exe $exe -o $floor1 `
    --obj (Join-Path $output 'full_floor1.obj') --no-update-check *> $floor1Log
$floor1ExitCode = $LASTEXITCODE
if ($floor1ExitCode -ne 0) { throw "Falha ao gerar o primeiro piso (código $floor1ExitCode). Consulte $floor1Log" }

& $rage navmesh build $floor1 --ybn $floor2Collision --ymap $floor2Map `
    --ytyp $floor2Type --ytyp $itemsType --clip '1116,-1576,1156,-1513' `
    --floor-z 38.5 --game-props --exe $exe -o $floor2 `
    --obj (Join-Path $output 'full_floor2_added.obj') --no-update-check *> $floor2Log
$floor2ExitCode = $LASTEXITCODE
$ErrorActionPreference = 'Stop'
if ($floor2ExitCode -ne 0) { throw "Falha ao gerar o segundo piso (código $floor2ExitCode). Consulte $floor2Log" }

[pscustomobject]@{floor1 = $floor1;floors_1_2 = $floor2;logs = @($floor1Log, $floor2Log)} | ConvertTo-Json
