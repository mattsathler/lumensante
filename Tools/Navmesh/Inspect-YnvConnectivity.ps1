param(
    [Parameter(Mandatory = $true)][string]$YnvPath,
    [Parameter(Mandatory = $true)][int]$OriginalPolygonCount,
    [int]$FirstFloorPolygonCount = 0,
    [int]$SecondFloorPolygonCount = 0
)

$ErrorActionPreference = 'Stop'
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
Add-Type -Path (Join-Path $repoRoot 'Dependencies/.nuget/sharpdx/4.2.0/lib/net45/SharpDX.dll')
Add-Type -Path (Join-Path $repoRoot 'Dependencies/.nuget/sharpdx.mathematics/4.2.0/lib/net45/SharpDX.Mathematics.dll')
Add-Type -Path (Join-Path $repoRoot 'Dependencies/.grzyClothTool/packages/Debug/CodeWalker.Core.dll')

$file = [CodeWalker.GameFiles.YnvFile]::new()
$file.Load([IO.File]::ReadAllBytes((Resolve-Path -LiteralPath $YnvPath).Path))
if ($OriginalPolygonCount -lt 0 -or $OriginalPolygonCount -gt $file.Polys.Count) {
    throw 'OriginalPolygonCount fora da faixa.'
}
if ($FirstFloorPolygonCount -lt 0 -or $OriginalPolygonCount + $FirstFloorPolygonCount -gt $file.Polys.Count) {
    throw 'FirstFloorPolygonCount fora da faixa.'
}
if ($SecondFloorPolygonCount -lt 0 -or $OriginalPolygonCount + $FirstFloorPolygonCount + $SecondFloorPolygonCount -gt $file.Polys.Count) {
    throw 'SecondFloorPolygonCount fora da faixa.'
}

function Get-Group([int]$index) {
    if ($index -lt $OriginalPolygonCount) { return 'original' }
    if ($FirstFloorPolygonCount -eq 0 -or $index -lt $OriginalPolygonCount + $FirstFloorPolygonCount) { return 'floor1' }
    if ($SecondFloorPolygonCount -eq 0 -or $index -lt $OriginalPolygonCount + $FirstFloorPolygonCount + $SecondFloorPolygonCount) { return 'floor2' }
    return 'connector'
}

$links = @{}
$adjacency = @{}
for ($index = 0; $index -lt $file.Polys.Count; $index++) {
    $adjacency[$index] = [Collections.Generic.HashSet[int]]::new()
    foreach ($edge in $file.Polys[$index].Edges) {
        if ($edge.AreaID1 -ne $file.AreaID -or $edge.PolyID1 -ge $file.Polys.Count) { continue }
        $other = [int]$edge.PolyID1
        $adjacency[$index].Add($other) | Out-Null
        $key = "$(Get-Group $index)->$(Get-Group $other)"
        $links[$key] = [int]$links[$key] + 1
    }
}

$groups = @()
foreach ($name in @('floor1', 'floor2')) {
    $members = @($OriginalPolygonCount..($file.Polys.Count - 1) | Where-Object { (Get-Group $_) -eq $name })
    if ($members.Count -eq 0) { continue }
    $remaining = [Collections.Generic.HashSet[int]]::new()
    foreach ($index in $members) { $remaining.Add($index) | Out-Null }
    $componentSizes = @()
    while ($remaining.Count -gt 0) {
        $start = $remaining | Select-Object -First 1
        $remaining.Remove($start) | Out-Null
        $queue = [Collections.Generic.Queue[int]]::new()
        $queue.Enqueue($start)
        $count = 0
        while ($queue.Count -gt 0) {
            $index = $queue.Dequeue()
            $count++
            foreach ($other in $adjacency[$index]) {
                if ((Get-Group $other) -eq $name -and $remaining.Remove($other)) { $queue.Enqueue($other) }
            }
        }
        $componentSizes += $count
    }
    $groups += [pscustomobject]@{
        name = $name
        polygons = $members.Count
        components = $componentSizes.Count
        largest_components = @($componentSizes | Sort-Object -Descending | Select-Object -First 10)
    }
}

[pscustomobject]@{
    area_id = $file.AreaID
    polygons = $file.Polys.Count
    links = $links
    groups = $groups
} | ConvertTo-Json -Depth 5
