param(
    [Parameter(Mandatory = $true)][string]$YnvPath,
    [int]$OriginalPolygonCount = 3064,
    [int]$ExteriorPolygon = 2509
)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
Add-Type -Path (Join-Path $root 'Dependencies/.nuget/sharpdx/4.2.0/lib/net45/SharpDX.dll')
Add-Type -Path (Join-Path $root 'Dependencies/.nuget/sharpdx.mathematics/4.2.0/lib/net45/SharpDX.Mathematics.dll')
Add-Type -Path (Join-Path $root 'Dependencies/.grzyClothTool/packages/Debug/CodeWalker.Core.dll')
$file = [CodeWalker.GameFiles.YnvFile]::new()
$file.Load([IO.File]::ReadAllBytes((Resolve-Path -LiteralPath $YnvPath).Path))
if ($file.AreaID -ne 2947) { throw 'AreaID inesperado.' }

$external = 0; $invalid = 0; $nonreciprocal = 0; $nonreciprocalAdded = 0; $degenerateVanilla = 0; $degenerateAdded = 0
$examples = [Collections.Generic.List[string]]::new()
for ($i = 0; $i -lt $file.Polys.Count; $i++) {
    $poly = $file.Polys[$i]
    $verts = $poly.Vertices
    $area = 0.0
    if ($verts.Length -ge 3) {
        for ($j = 1; $j -lt $verts.Length - 1; $j++) {
            $cross = [SharpDX.Vector3]::Cross(($verts[$j] - $verts[0]), ($verts[$j + 1] - $verts[0]))
            $area += [double]$cross.Length() * 0.5
        }
    }
    if ($area -lt 0.001) {
        if ($i -lt $OriginalPolygonCount) { $degenerateVanilla++ } else { $degenerateAdded++ }
    }
    foreach ($edge in $poly.Edges) {
        if ($edge.AreaID1 -eq 0x3fff) { continue }
        if ($edge.AreaID1 -ne $file.AreaID) { $external++; continue }
        $to = [int]$edge.PolyID1
        if ($to -lt 0 -or $to -ge $file.Polys.Count) { $invalid++; continue }
        $back = $false
        foreach ($otherEdge in $file.Polys[$to].Edges) {
            if ($otherEdge.AreaID1 -eq $file.AreaID -and $otherEdge.PolyID1 -eq $i) { $back = $true; break }
        }
        if (!$back) {
            $nonreciprocal++
            if ($i -ge $OriginalPolygonCount) { $nonreciprocalAdded++ }
            if ($examples.Count -lt 12) { $examples.Add("$i->$to") }
        }
    }
}

$seen = [Collections.Generic.HashSet[int]]::new()
$queue = [Collections.Generic.Queue[int]]::new()
$queue.Enqueue($ExteriorPolygon)
$seen.Add($ExteriorPolygon) | Out-Null
while ($queue.Count -gt 0) {
    $i = $queue.Dequeue()
    foreach ($edge in $file.Polys[$i].Edges) {
        if ($edge.AreaID1 -ne $file.AreaID -or $edge.PolyID1 -ge $file.Polys.Count) { continue }
        $to = [int]$edge.PolyID1
        if ($seen.Add($to)) { $queue.Enqueue($to) }
    }
}

[pscustomobject]@{
    path = (Resolve-Path -LiteralPath $YnvPath).Path
    sha256 = (Get-FileHash -LiteralPath $YnvPath -Algorithm SHA256).Hash
    area_id = $file.AreaID
    polygons = $file.Polys.Count
    added_polygons = $file.Polys.Count - $OriginalPolygonCount
    external_links = $external
    invalid_local_links = $invalid
    nonreciprocal_local_links = $nonreciprocal
    nonreciprocal_added_links = $nonreciprocalAdded
    nonreciprocal_examples = @($examples.ToArray())
    degenerate_vanilla = $degenerateVanilla
    degenerate_added = $degenerateAdded
    reachable_added = @($seen | Where-Object { $_ -ge $OriginalPolygonCount }).Count
    portals = $file.Portals.Count
    points = $file.Points.Count
} | ConvertTo-Json -Depth 4
