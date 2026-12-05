param(
    [Parameter(Mandatory = $true)][string]$YnvPath,
    [Parameter(Mandatory = $true)][string]$Floor1YtypXml,
    [Parameter(Mandatory = $true)][string]$Floor2YtypXml,
    [int]$OriginalPolygonCount = 3064,
    [int]$FirstFloorPolygonCount = 544,
    [int]$SecondFloorPolygonCount = 354,
    [int]$ExteriorPolygon = 2509
)

$ErrorActionPreference = 'Stop'
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
Add-Type -Path (Join-Path $repoRoot 'Dependencies/.nuget/sharpdx/4.2.0/lib/net45/SharpDX.dll')
Add-Type -Path (Join-Path $repoRoot 'Dependencies/.nuget/sharpdx.mathematics/4.2.0/lib/net45/SharpDX.Mathematics.dll')
Add-Type -Path (Join-Path $repoRoot 'Dependencies/.grzyClothTool/packages/Debug/CodeWalker.Core.dll')

$file = [CodeWalker.GameFiles.YnvFile]::new()
$file.Load([IO.File]::ReadAllBytes((Resolve-Path -LiteralPath $YnvPath).Path))
if ($file.AreaID -ne 2947 -or $file.Polys.Count -lt $OriginalPolygonCount + $FirstFloorPolygonCount + $SecondFloorPolygonCount) {
    throw 'Contagens de polígonos incompatíveis com Hospital-Legacy.'
}
if ($ExteriorPolygon -lt 0 -or $ExteriorPolygon -ge $OriginalPolygonCount) {
    throw 'ExteriorPolygon fora da faixa vanilla.'
}

$reachable = [Collections.Generic.HashSet[int]]::new()
$queueExterior = [Collections.Generic.Queue[int]]::new()
$queueExterior.Enqueue($ExteriorPolygon)
$reachable.Add($ExteriorPolygon) | Out-Null
while ($queueExterior.Count -gt 0) {
    $current = $queueExterior.Dequeue()
    foreach ($edge in $file.Polys[$current].Edges) {
        if ($edge.AreaID1 -ne $file.AreaID -or $edge.PolyID1 -ge $file.Polys.Count) { continue }
        $next = [int]$edge.PolyID1
        if ($reachable.Add($next)) { $queueExterior.Enqueue($next) }
    }
}

function Get-Rooms([string]$path, [double]$rootX, [double]$rootY) {
    [xml]$xml = Get-Content -LiteralPath $path -Raw
    $rooms = @($xml.SelectNodes('//rooms[@itemType="CMloRoomDef"]/Item'))
    $result = @()
    for ($i = 1; $i -lt $rooms.Count; $i++) {
        $room = $rooms[$i]
        $min = $room.bbMin
        $max = $room.bbMax
        $result += [pscustomobject]@{
            name = [string]$room.name
            x0 = $rootX + [Math]::Min([double]$min.x, [double]$max.x)
            x1 = $rootX + [Math]::Max([double]$min.x, [double]$max.x)
            y0 = $rootY + [Math]::Min([double]$min.y, [double]$max.y)
            y1 = $rootY + [Math]::Max([double]$min.y, [double]$max.y)
        }
    }
    return $result
}

$floorRooms = @(
    @(Get-Rooms $Floor1YtypXml 1132.428 -1560.218),
    @(Get-Rooms $Floor2YtypXml 1135.847 -1544.82458)
)
$floors = @(
    [pscustomobject]@{name='floor1'; start=$OriginalPolygonCount; count=$FirstFloorPolygonCount; rooms=$floorRooms[0]},
    [pscustomobject]@{name='floor2'; start=($OriginalPolygonCount + $FirstFloorPolygonCount); count=$SecondFloorPolygonCount; rooms=$floorRooms[1]}
)

$reports = @()
foreach ($floor in $floors) {
    $last = $floor.start + $floor.count
    $remaining = [Collections.Generic.HashSet[int]]::new()
    for ($i = $floor.start; $i -lt $last; $i++) { $remaining.Add($i) | Out-Null }
    $component = 0
    while ($remaining.Count -gt 0) {
        $seed = $remaining | Select-Object -First 1
        $remaining.Remove($seed) | Out-Null
        $queue = [Collections.Generic.Queue[int]]::new()
        $queue.Enqueue($seed)
        $members = [Collections.Generic.List[int]]::new()
        while ($queue.Count -gt 0) {
            $i = $queue.Dequeue()
            $members.Add($i)
            foreach ($edge in $file.Polys[$i].Edges) {
                if ($edge.AreaID1 -ne $file.AreaID -or $edge.PolyID1 -lt $floor.start -or $edge.PolyID1 -ge $last) { continue }
                $other = [int]$edge.PolyID1
                if ($remaining.Remove($other)) { $queue.Enqueue($other) }
            }
        }
        $roomCounts = @{}
        $xs = [Collections.Generic.List[double]]::new()
        $ys = [Collections.Generic.List[double]]::new()
        foreach ($i in $members) {
            $vertices = $file.Polys[$i].Vertices
            if (!$vertices -or $vertices.Length -eq 0) { continue }
            $cx = 0.0; $cy = 0.0
            foreach ($v in $vertices) { $cx += $v.X; $cy += $v.Y; $xs.Add($v.X); $ys.Add($v.Y) }
            $cx /= $vertices.Length; $cy /= $vertices.Length
            foreach ($room in $floor.rooms) {
                if ($cx -ge $room.x0 -and $cx -le $room.x1 -and $cy -ge $room.y0 -and $cy -le $room.y1) {
                    $roomCounts[$room.name] = 1 + [int]$roomCounts[$room.name]
                }
            }
        }
        $topRooms = @($roomCounts.GetEnumerator() | Sort-Object Value -Descending | Select-Object -First 4 | ForEach-Object { "$($_.Key):$($_.Value)" })
        $reports += [pscustomobject]@{
            floor = $floor.name
            component = $component
            polygons = $members.Count
            representative_polygon = $seed
            x_min = [Math]::Round(($xs | Measure-Object -Minimum).Minimum, 2)
            x_max = [Math]::Round(($xs | Measure-Object -Maximum).Maximum, 2)
            y_min = [Math]::Round(($ys | Measure-Object -Minimum).Minimum, 2)
            y_max = [Math]::Round(($ys | Measure-Object -Maximum).Maximum, 2)
            rooms = $topRooms
            includes_east_entrance = $members.Contains(3388)
            reachable_from_exterior = @($members | Where-Object { $reachable.Contains($_) }).Count -gt 0
            member_polygons = @($members.ToArray())
        }
        $component++
    }
}

$reports | Sort-Object floor, @{Expression='polygons';Descending=$true} | ConvertTo-Json -Depth 5
