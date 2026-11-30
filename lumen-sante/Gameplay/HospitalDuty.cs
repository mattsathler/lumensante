using System;
using System.Collections.Generic;
using System.Linq;
using Rage;
namespace lumen_sante.Gameplay {
 internal static class HospitalDuty {
  private static readonly Dictionary<string, Vector3> receptions = new Dictionary<string, Vector3>();
  internal static string Current { get; private set; }
  internal static void Register(string id, Vector3 reception) => receptions[id] = reception;
  internal static void Remove(string id) { receptions.Remove(id); if(Current == id) Current = null; }
  internal static bool IsInteractive(string id) {
   if(Current != null) return Current == id;
   var player = Game.LocalPlayer.Character;
   if(player == null || !player.Exists()) return false;
   return receptions.OrderBy(item => (player.Position-item.Value).LengthSquared()).Select(item => item.Key).FirstOrDefault() == id;
  }
  internal static bool Begin(string id) { if(Current != null) return false; Current=id; return true; }
  internal static void End(string id) { if(Current == id) Current=null; }
 }
}
