param(
    [Parameter(Mandatory = $true)][string]$YnvPath,
    [Parameter(Mandatory = $true)][string]$ComponentsJson,
    [Parameter(Mandatory = $true)][string]$Floor,
    [Parameter(Mandatory = $true)][int]$ComponentA,
    [Parameter(Mandatory = $true)][int]$ComponentB,
    [int]$Limit = 20
)

$ErrorActionPreference = 'Stop'
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
Add-Type -Path (Join-Path $repoRoot 'Dependencies/.nuget/sharpdx/4.2.0/lib/net45/SharpDX.dll')
Add-Type -Path (Join-Path $repoRoot 'Dependencies/.nuget/sharpdx.mathematics/4.2.0/lib/net45/SharpDX.Mathematics.dll')
Add-Type -Path (Join-Path $repoRoot 'Dependencies/.grzyClothTool/packages/Debug/CodeWalker.Core.dll')
$ynv = [CodeWalker.GameFiles.YnvFile]::new()
$ynv.Load([IO.File]::ReadAllBytes((Resolve-Path -LiteralPath $YnvPath).Path))
$components = Get-Content -LiteralPath $ComponentsJson -Raw | ConvertFrom-Json
$a = $components | Where-Object { $_.floor -eq $Floor -and $_.component -eq $ComponentA } | Select-Object -First 1
$b = $components | Where-Object { $_.floor -eq $Floor -and $_.component -eq $ComponentB } | Select-Object -First 1
if (!$a -or !$b) { throw 'Componente não encontrado no relatório.' }

function Get-OpenEdges($component) {
    $edges = [Collections.Generic.List[object]]::new()
    foreach ($index in $component.member_polygons) {
        $poly = $ynv.Polys[[int]$index]
        for ($i = 0; $i -lt $poly.Vertices.Length; $i++) {
            if ($poly.Edges[$i].AreaID1 -ne 0x3fff) { continue }
            $start = $poly.Vertices[$i]
            $end = $poly.Vertices[($i + 1) % $poly.Vertices.Length]
            $edges.Add([pscustomobject]@{
                poly = [int]$index; edge = $i; start = $start; end = $end
                mid = ($start + $end) * 0.5
            })
        }
    }
    return $edges
}

$edgesA = @(Get-OpenEdges $a)
$edgesB = @(Get-OpenEdges $b)
Write-Host "Bordas abertas: $($edgesA.Count) e $($edgesB.Count)"
$results = [Collections.Generic.List[object]]::new()
foreach ($ea in $edgesA) {
    foreach ($eb in $edgesB) {
        $delta = $ea.mid - $eb.mid
        if ([Math]::Abs($delta.Z) -gt 0.5) { continue }
        if ([Math]::Abs($delta.X) -gt 5 -or [Math]::Abs($delta.Y) -gt 5) { continue }
        $distance = [Math]::Sqrt($delta.X * $delta.X + $delta.Y * $delta.Y)
        $results.Add([pscustomobject]@{
            distance_m = [Math]::Round($distance, 3)
            a = "$($ea.poly)/$($ea.edge)"
            a_start = "$($ea.start.X),$($ea.start.Y),$($ea.start.Z)"
            a_end = "$($ea.end.X),$($ea.end.Y),$($ea.end.Z)"
            b = "$($eb.poly)/$($eb.edge)"
            b_start = "$($eb.start.X),$($eb.start.Y),$($eb.start.Z)"
            b_end = "$($eb.end.X),$($eb.end.Y),$($eb.end.Z)"
        })
    }
}
Write-Host "Pares próximos: $($results.Count)"
$results | Sort-Object distance_m | Select-Object -First $Limit | ConvertTo-Json -Depth 4
