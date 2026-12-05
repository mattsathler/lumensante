param(
    [Parameter(Mandatory = $true)][string]$InputYnv,
    [Parameter(Mandatory = $true)][string]$OutputYnv
)

$ErrorActionPreference = 'Stop'
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
Add-Type -Path (Join-Path $repoRoot 'Dependencies/.nuget/sharpdx/4.2.0/lib/net45/SharpDX.dll')
Add-Type -Path (Join-Path $repoRoot 'Dependencies/.nuget/sharpdx.mathematics/4.2.0/lib/net45/SharpDX.Mathematics.dll')
Add-Type -Path (Join-Path $repoRoot 'Dependencies/.grzyClothTool/packages/Debug/CodeWalker.Core.dll')

$ynv = [CodeWalker.GameFiles.YnvFile]::new()
$ynv.Load([IO.File]::ReadAllBytes((Resolve-Path -LiteralPath $InputYnv).Path))
if ($ynv.AreaID -ne 2947 -or $ynv.Polys.Count -ne 3962) {
    throw 'Entrada inesperada: esperado o tile 2947 com 3962 polígonos dos dois pisos.'
}

$outside = $ynv.Polys[2509]
$inside = $ynv.Polys[3388]
$outsideEdge = $outside.Edges[3]
$insideEdge = $inside.Edges[1]
$open = [uint32]0x3fff
foreach ($edge in @($outsideEdge, $insideEdge)) {
    if ($edge.AreaID1 -ne $open -or $edge.PolyID1 -ne $open) {
        throw 'Uma das bordas da entrada já está ligada; abortando para evitar substituí-la.'
    }
}

function Assert-Near([SharpDX.Vector3]$actual, [float]$x, [float]$y, [float]$z) {
    if ([Math]::Abs($actual.X - $x) -gt 0.02 -or
        [Math]::Abs($actual.Y - $y) -gt 0.02 -or
        [Math]::Abs($actual.Z - $z) -gt 0.02) {
        throw "Geometria da entrada mudou: $actual"
    }
}

# Borda externa A->B e borda interna C->D. A ponte usa os sentidos opostos.
$a = $outside.Vertices[3]
$b = $outside.Vertices[4]
$c = $inside.Vertices[1]
$d = $inside.Vertices[2]
Assert-Near $a 1153.999 -1545.001 34.03253
Assert-Near $b 1153.999 -1548.000 34.03253
Assert-Near $c 1152.749 -1546.750 34.03253
Assert-Near $d 1152.749 -1544.749 34.03253

$bridge = [CodeWalker.GameFiles.YnvPoly]::new()
$bridge.Ynv = $ynv
$bridge.RawData = $inside.RawData
$bridge.Index = $ynv.Polys.Count
$bridge.PortalLinks = [uint16[]]@()
$bridge.Vertices = [SharpDX.Vector3[]]@($b, $a, $d, $c)
$bridge.Indices = [uint16[]]@(0, 0, 0, 0)
$bridge.Edges = [CodeWalker.GameFiles.YnvEdge[]]@(
    [CodeWalker.GameFiles.YnvEdge]::new(),
    [CodeWalker.GameFiles.YnvEdge]::new(),
    [CodeWalker.GameFiles.YnvEdge]::new(),
    [CodeWalker.GameFiles.YnvEdge]::new()
)

function Set-Neighbor([CodeWalker.GameFiles.YnvEdge]$edge, [CodeWalker.GameFiles.YnvPoly]$target) {
    $edge.Poly1 = $target
    $edge.Poly2 = $target
    $edge.AreaID1 = [uint32]$target.AreaID
    $edge.AreaID2 = [uint32]$target.AreaID
    $edge.PolyID1 = [uint32]$target.Index
    $edge.PolyID2 = [uint32]$target.Index
}

for ($i = 0; $i -lt 4; $i++) {
    $edge = $bridge.Edges[$i]
    $edge.Ynv = $ynv
    $edge.RawData = $insideEdge.RawData
    $edge.Poly1 = $null
    $edge.Poly2 = $null
    $edge.AreaID1 = $open
    $edge.AreaID2 = $open
    $edge.PolyID1 = $open
    $edge.PolyID2 = $open
}

Set-Neighbor $outsideEdge $bridge
Set-Neighbor $insideEdge $bridge
Set-Neighbor $bridge.Edges[0] $outside
Set-Neighbor $bridge.Edges[2] $inside
$ynv.Polys.Add($bridge)

# A primeira ponte chega a uma faixa estreita de seis polígonos. Esta segunda
# ponte une a faixa à área principal de recept1 por uma abertura de 0,75 m.
$strip = $ynv.Polys[3367]
$reception = $ynv.Polys[3366]
$stripEdge = $strip.Edges[4]
$receptionEdge = $reception.Edges[1]
foreach ($edge in @($stripEdge, $receptionEdge)) {
    if ($edge.AreaID1 -ne $open -or $edge.PolyID1 -ne $open) {
        throw 'Uma das bordas internas já está ligada; abortando.'
    }
}
$e = $strip.Vertices[4]
$f = $strip.Vertices[($strip.Vertices.Length + 0) % $strip.Vertices.Length]
$g = $reception.Vertices[1]
$h = $reception.Vertices[2]
Assert-Near $e 1151.499 -1546.251 34.03253
Assert-Near $f 1151.499 -1549.249 34.03253
Assert-Near $g 1150.751 -1549.249 34.03253
Assert-Near $h 1150.751 -1546.251 34.03253

$bridge2 = [CodeWalker.GameFiles.YnvPoly]::new()
$bridge2.Ynv = $ynv
$bridge2.RawData = $reception.RawData
$bridge2.Index = $ynv.Polys.Count
$bridge2.PortalLinks = [uint16[]]@()
$bridge2.Vertices = [SharpDX.Vector3[]]@($f, $e, $h, $g)
$bridge2.Indices = [uint16[]]@(0, 0, 0, 0)
$bridge2.Edges = [CodeWalker.GameFiles.YnvEdge[]]@(
    [CodeWalker.GameFiles.YnvEdge]::new(),
    [CodeWalker.GameFiles.YnvEdge]::new(),
    [CodeWalker.GameFiles.YnvEdge]::new(),
    [CodeWalker.GameFiles.YnvEdge]::new()
)
for ($i = 0; $i -lt 4; $i++) {
    $edge = $bridge2.Edges[$i]
    $edge.Ynv = $ynv
    $edge.RawData = $receptionEdge.RawData
    $edge.AreaID1 = $open
    $edge.AreaID2 = $open
    $edge.PolyID1 = $open
    $edge.PolyID2 = $open
}
Set-Neighbor $stripEdge $bridge2
Set-Neighbor $receptionEdge $bridge2
Set-Neighbor $bridge2.Edges[0] $strip
Set-Neighbor $bridge2.Edges[2] $reception
$ynv.Polys.Add($bridge2)

function Add-PortalBridge([int]$fromPolygon, [int]$fromEdgeIndex,
                          [int]$toPolygon, [int]$toEdgeIndex,
                          [float[]]$expected) {
    $from = $ynv.Polys[$fromPolygon]
    $to = $ynv.Polys[$toPolygon]
    $fromEdge = $from.Edges[$fromEdgeIndex]
    $toEdge = $to.Edges[$toEdgeIndex]
    foreach ($edge in @($fromEdge, $toEdge)) {
        if ($edge.AreaID1 -ne $open -or $edge.PolyID1 -ne $open) {
            throw "Portal $fromPolygon/$fromEdgeIndex -> $toPolygon/$toEdgeIndex já está ligado."
        }
    }
    $v0 = $from.Vertices[$fromEdgeIndex]
    $v1 = $from.Vertices[($fromEdgeIndex + 1) % $from.Vertices.Length]
    $v2 = $to.Vertices[$toEdgeIndex]
    $v3 = $to.Vertices[($toEdgeIndex + 1) % $to.Vertices.Length]
    Assert-Near $v0 $expected[0] $expected[1] $expected[2]
    Assert-Near $v1 $expected[3] $expected[4] $expected[5]
    Assert-Near $v2 $expected[6] $expected[7] $expected[8]
    Assert-Near $v3 $expected[9] $expected[10] $expected[11]

    $newPoly = [CodeWalker.GameFiles.YnvPoly]::new()
    $newPoly.Ynv = $ynv
    $newPoly.RawData = $to.RawData
    $newPoly.Index = $ynv.Polys.Count
    $newPoly.PortalLinks = [uint16[]]@()
    $newPoly.Vertices = [SharpDX.Vector3[]]@($v1, $v0, $v3, $v2)
    $newPoly.Indices = [uint16[]]@(0, 0, 0, 0)
    $newPoly.Edges = [CodeWalker.GameFiles.YnvEdge[]]@(
        [CodeWalker.GameFiles.YnvEdge]::new(), [CodeWalker.GameFiles.YnvEdge]::new(),
        [CodeWalker.GameFiles.YnvEdge]::new(), [CodeWalker.GameFiles.YnvEdge]::new()
    )
    foreach ($edge in $newPoly.Edges) {
        $edge.Ynv = $ynv
        $edge.RawData = $toEdge.RawData
        $edge.AreaID1 = $open; $edge.AreaID2 = $open
        $edge.PolyID1 = $open; $edge.PolyID2 = $open
    }
    Set-Neighbor $fromEdge $newPoly
    Set-Neighbor $toEdge $newPoly
    Set-Neighbor $newPoly.Edges[0] $from
    Set-Neighbor $newPoly.Edges[2] $to
    $ynv.Polys.Add($newPoly)
    return $newPoly.Index
}

# Portal MLO 19: cor2 ↔ cor3, plano x≈1134.092, y=-1550.425..-1546.602.
$cor2Cor3 = Add-PortalBridge 3358 5 3363 1 ([float[]]@(
    1134.5,-1547.251,34.03253, 1134.5,-1550.25,34.03253,
    1133.749,-1550.0,34.03253, 1133.749,-1546.999,34.03253
))

# Portal MLO 14: recept1 ↔ corlifts, plano y≈-1560.641.
$receptionLifts = Add-PortalBridge 3256 0 3214 4 ([float[]]@(
    1147.251,-1560.25,34.03253, 1149.249,-1560.25,34.03253,
    1148.75,-1561.0,34.03253, 1147.501,-1561.0,34.03253
))

$outputPath = [IO.Path]::GetFullPath($OutputYnv)
$outputDirectory = [IO.Path]::GetDirectoryName($outputPath)
[IO.Directory]::CreateDirectory($outputDirectory) | Out-Null
[IO.File]::WriteAllBytes($outputPath, $ynv.Save())

$check = [CodeWalker.GameFiles.YnvFile]::new()
$check.Load([IO.File]::ReadAllBytes($outputPath))
if ($check.Polys.Count -ne 3966) { throw 'As pontes não foram gravadas.' }
foreach ($pair in @(@(2509, 3, 3962), @(3388, 1, 3962), @(3962, 0, 2509), @(3962, 2, 3388),
                    @(3367, 4, 3963), @(3366, 1, 3963), @(3963, 0, 3367), @(3963, 2, 3366),
                    @(3358, 5, 3964), @(3363, 1, 3964), @(3964, 0, 3358), @(3964, 2, 3363),
                    @(3256, 0, 3965), @(3214, 4, 3965), @(3965, 0, 3256), @(3965, 2, 3214))) {
    $edge = $check.Polys[$pair[0]].Edges[$pair[1]]
    if ($edge.AreaID1 -ne 2947 -or $edge.PolyID1 -ne $pair[2]) {
        throw "Ligação $($pair[0])/$($pair[1]) -> $($pair[2]) não persistiu."
    }
}

[pscustomobject]@{
    path = $outputPath
    area_id = $check.AreaID
    polygons = $check.Polys.Count
    outside_to_bridge = $check.Polys[2509].Edges[3].PolyID1
    inside_to_bridge = $check.Polys[3388].Edges[1].PolyID1
    bridge_to_outside = $check.Polys[3962].Edges[0].PolyID1
    bridge_to_inside = $check.Polys[3962].Edges[2].PolyID1
    strip_to_bridge = $check.Polys[3367].Edges[4].PolyID1
    reception_to_bridge = $check.Polys[3366].Edges[1].PolyID1
    cor2_to_cor3 = $check.Polys[3358].Edges[5].PolyID1
    reception_to_lifts = $check.Polys[3256].Edges[0].PolyID1
} | ConvertTo-Json
