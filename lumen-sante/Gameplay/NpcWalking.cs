using System;
using Rage;
using Rage.Native;

namespace lumen_sante.Gameplay
{
    internal static class NpcWalking
    {
        internal const float Speed = 1f;
        private const int TimeAllowanceMilliseconds = 3000;
        private const string PainMovementClipset = "move_m@injured";
        private static long nextPainMovementRequestAt;

        internal static float SpeedForPain(int? pain) => !pain.HasValue || pain.Value <= 0 ? Speed :
            pain.Value <= 3 ? 0.9f : pain.Value <= 6 ? 0.75f : 0.55f;

        internal static bool UsesPainGait(int? pain) => pain.HasValue && pain.Value >= 4;

        internal static bool ApplyPainGait(Ped ped, int? pain)
        {
            if (!ped.Exists()) return false;
            if (UsesPainGait(pain))
            {
                if (!NativeFunction.Natives.HAS_ANIM_SET_LOADED<bool>(PainMovementClipset))
                {
                    if (GameClock.NowMilliseconds >= nextPainMovementRequestAt)
                    {
                        NativeFunction.Natives.REQUEST_ANIM_SET(PainMovementClipset);
                        nextPainMovementRequestAt = GameClock.NowMilliseconds + GameClock.FromRealMilliseconds(500);
                    }
                    return false;
                }
                NativeFunction.Natives.SET_PED_MOVEMENT_CLIPSET(ped, PainMovementClipset, 1f);
                return true;
            }
            NativeFunction.Natives.RESET_PED_MOVEMENT_CLIPSET(ped, 1f);
            return true;
        }

        internal static void RestoreGait(Ped ped)
        {
            if (ped != null && ped.Exists()) NativeFunction.Natives.RESET_PED_MOVEMENT_CLIPSET(ped, 1f);
        }

        internal static int TimeoutFor(Vector3 origin, Vector3 destination, float speed = Speed)
        {
            double distance = Math.Sqrt((destination - origin).LengthSquared());
            return (int)Math.Ceiling(distance * 1000 / Math.Max(0.25f, speed)) + TimeAllowanceMilliseconds;
        }

        internal static void GoStraight(Ped ped, Vector3 destination, float heading, int timeout, float speed = Speed)
        {
            NativeFunction.Natives.TASK_GO_STRAIGHT_TO_COORD(ped,
                destination.X, destination.Y, destination.Z, Math.Max(0.25f, speed), timeout, heading, 0.25f);
        }

        internal static void TeleportToWaypoint(Ped ped, Vector3 destination)
        {
            ped.Tasks.Clear();
            NativeFunction.Natives.SET_ENTITY_COORDS_NO_OFFSET(ped,
                destination.X, destination.Y, destination.Z, false, false, false);
        }
    }
}
