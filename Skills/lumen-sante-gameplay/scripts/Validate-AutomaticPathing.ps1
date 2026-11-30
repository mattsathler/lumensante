#Requires -Version 5.1
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '../../..')).Path
$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio/Installer/vswhere.exe'
$compiler = & $vswhere -latest -products '*' -requires Microsoft.Component.MSBuild -find 'MSBuild\**\Bin\Roslyn\csc.exe' | Select-Object -First 1
if (!$compiler) { throw 'Compilador C# Roslyn ausente.' }
$temp = Join-Path ([IO.Path]::GetTempPath()) ('lumen-pathing-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $temp | Out-Null
# Compile production graph files against minimal Rage vector stubs.
$shim = @'
using System;
using System.Collections.Generic;
using System.Linq;
namespace Rage {
 public struct Vector3 {
  public float X,Y,Z;
  public Vector3(float x,float y,float z){X=x;Y=y;Z=z;}
  public static Vector3 operator +(Vector3 a,Vector3 b)=>new Vector3(a.X+b.X,a.Y+b.Y,a.Z+b.Z);
  public static Vector3 operator -(Vector3 a,Vector3 b)=>new Vector3(a.X-b.X,a.Y-b.Y,a.Z-b.Z);
  public static Vector3 operator *(Vector3 a,float b)=>new Vector3(a.X*b,a.Y*b,a.Z*b);
  public float LengthSquared()=>X*X+Y*Y+Z*Z;
 }
 public class Ped { public Vector3 Position; public bool Exists()=>true; }
 public static class Game { public static void LogTrivial(string message){} }
}
namespace lumen_sante.Gameplay {
 internal class HospitalStaffRoutes {}
 internal static class GameClock {internal static long NowMilliseconds;internal static long FromRealMilliseconds(int value)=>value*30L;}
 internal class HospitalLayout {
  internal string Layout="configured-v1",Id="test";
  internal Dictionary<string,HospitalPath.Point> Points=new Dictionary<string,HospitalPath.Point>();
  internal Dictionary<string,HospitalPath.Point[]> Routes=new Dictionary<string,HospitalPath.Point[]>();
  internal struct Edge {internal HospitalPath.Point From,To;}
  internal IEnumerable<Edge> Edges=>Routes.Values.SelectMany(r=>r.Zip(r.Skip(1),(a,b)=>new Edge{From=a,To=b}));
 }
 internal static class Harness {
  private static void Assert(bool condition,string message){if(!condition)throw new Exception(message);}
  private static HospitalPath Make(float gap,float height,out HospitalPath.Point first,out HospitalPath.Point last){
   GameClock.NowMilliseconds=0;
   var layout=new HospitalLayout();
   first=new HospitalPath.Point("a",new Rage.Vector3(0,0,1),0);
   var b=new HospitalPath.Point("b",new Rage.Vector3(1,0,1),0);
   var c=new HospitalPath.Point("c",new Rage.Vector3(1+gap,0,1+height),0);
   last=new HospitalPath.Point("d",new Rage.Vector3(2+gap,0,1+height),0);
   foreach(var p in new[]{first,b,c,last})layout.Points[p.Name]=p;
   layout.Routes["one"]=new[]{first,b};layout.Routes["two"]=new[]{c,last};
   var graph=new HospitalPath();graph.UseLayout(layout);return graph;
  }
  public static void Main(){
   HospitalPath.Point a,d;
   var graph=Make(3,0,out a,out d);
   var route=graph.FindRoute(a,d);
   Assert(route!=null && route.Length==3,"Disconnected routes should connect immediately through the closest pair.");
   Assert(graph.FindRoute(d,a).Length==3,"Connection must be bidirectional.");
   var door=new HospitalPath.Point("door detour",new Rage.Vector3(0,-8,1),0);
   graph.ConnectBothWays(a,door);
   HospitalPath.Point liveOrigin;
   var livePosition=new Rage.Vector3(0.8f,0,1);
   var liveRoute=graph.FindRouteFromPosition(livePosition,d,out liveOrigin);
   Assert(liveOrigin.Position.X==livePosition.X,"Live routing must retain actual position.");
   Assert(liveRoute!=null && !liveRoute.Contains(door) && !liveRoute.Contains(a),"An internal arrival must not detour through the door or spawn.");
   Assert(graph.FindRouteFromPosition(d.Position,d,out liveOrigin).Length==1,"Arrival at destination must support a zero-length graph leg.");
   var local=new HospitalPath.Point("synthetic chair access",new Rage.Vector3(0.01f,0,1),0);
   graph.ConnectBothWays(a,local);
   Assert(graph.FindNearestWaypoint(local.Position)==a,"Nearest waypoint must exclude synthetic access points.");
   graph=Make(8,0,out a,out d);Assert(graph.FindRoute(a,d)!=null,"Trusted access must not impose an arbitrary distance limit.");
   graph=Make(3,4,out a,out d);Assert(graph.FindRoute(a,d)!=null,"Trusted access uses 3D proximity without collision or height gates.");
   var layout=new HospitalLayout();
   var bend=new HospitalPath.Point("bend",new Rage.Vector3(5,0,1),0);
   var stair=new HospitalPath.Point("stair",new Rage.Vector3(5,1,3),0);
   a=new HospitalPath.Point("start",new Rage.Vector3(0,0,1),0);
   d=new HospitalPath.Point("end",new Rage.Vector3(0,0,4),0);
   foreach(var point in new[]{a,bend,stair,d})layout.Points[point.Name]=point;
   layout.Routes["guided"]=new[]{a,bend,stair,d};
   graph=new HospitalPath();graph.UseLayout(layout);route=graph.FindRoute(a,d);
   Assert(route.Length==3 && route[0]==bend && route[1]==stair,"Do not shortcut guided bends/stairs inside an existing component.");
   layout=new HospitalLayout();graph=new HospitalPath();graph.UseLayout(layout);
   Assert(graph.FindNearestWaypoint(a.Position)==null,"Empty calibration must not invent a waypoint.");
   Console.WriteLine("Automatic pathing: nearest-component bridges, bidirectionality, recorded-only anchor access, trusted distance/height, explicit bends/stairs and empty layout passed.");
  }
 }
}

'@
try {
    $source = Join-Path $temp 'Harness.cs'
    [IO.File]::WriteAllText($source, $shim)
    $exe = Join-Path $temp 'Harness.exe'
    & $compiler /nologo /langversion:latest /target:exe "/out:$exe" $source (Join-Path $root 'lumen-sante/Gameplay/HospitalPath.cs') (Join-Path $root 'lumen-sante/Gameplay/HospitalPath.Automatic.cs')
    if ($LASTEXITCODE -ne 0) { throw 'Falha ao compilar harness de pathing.' }
    & $exe
    if ($LASTEXITCODE -ne 0) { throw 'Falha na validação de pathing automático.' }
} finally {
    Remove-Item -LiteralPath (Join-Path $temp 'Harness.cs'), (Join-Path $temp 'Harness.exe') -Force -ErrorAction SilentlyContinue
    Remove-Item -LiteralPath $temp -Force
}
