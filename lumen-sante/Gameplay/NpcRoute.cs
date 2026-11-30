using System;
using System.Collections.Generic;
using Rage;
using Point = lumen_sante.Gameplay.HospitalPath.Point;

namespace lumen_sante.Gameplay
{
    internal sealed class NpcRoute
    {
        private Point origin;
        private Point[] route;
        private int nextPoint;
        private long deadline;
        private float reachDistanceSquared;
        private float speed = NpcWalking.Speed;
        private bool teleportOnTimeout;
        private bool virtualWalking;
        private Ped clinicalGaitPed;
        private Func<int?> painIntensityProvider;
        private int? lastPainIntensity;
        private bool gaitApplied;
        private bool gaitPending;
        private long segmentStartedAt;
        private long segmentDuration;
        private bool BackgroundSimulation
        {
            get
            {
                var player = Game.LocalPlayer.Character;
                return origin != null && (player == null || !player.Exists() || (player.Position - origin.Position).LengthSquared() > 160f * 160f);
            }
        }

        internal bool IsWalking => route != null;
        internal Point LastGraphPoint { get; private set; }

        internal void Start(Ped ped, Point from, IReadOnlyList<Point> waypoints, bool teleportOnTimeout = true,
            float speed = NpcWalking.Speed, int? painIntensity = null, bool applyClinicalGait = false,
            Func<int?> painIntensityProvider = null)
        {
            Clear();
            origin = from;
            LastGraphPoint = from;
            this.teleportOnTimeout = teleportOnTimeout;
            this.speed = Math.Max(0.25f, speed);
            route = HospitalPath.RoundCorners(origin, waypoints);
            if (applyClinicalGait)
            {
                clinicalGaitPed = ped;
                lastPainIntensity = painIntensity;
                this.painIntensityProvider = painIntensityProvider;
                gaitPending = !NpcWalking.ApplyPainGait(ped, painIntensity) && NpcWalking.UsesPainGait(painIntensity);
                gaitApplied = NpcWalking.UsesPainGait(painIntensity) && !gaitPending;
            }
            nextPoint = 0;
            WalkToNextPoint(ped);
        }

        internal bool Update(Ped ped)
        {
            Point target = route[nextPoint];
            if (virtualWalking != BackgroundSimulation)
            {
                ped.Tasks.Clear();
                if (!BackgroundSimulation) NpcWalking.TeleportToWaypoint(ped, (LastGraphPoint ?? origin).Position);
                WalkToNextPoint(ped);
                return false;
            }
            RefreshClinicalMovement(ped);
            if (virtualWalking)
            {
                if (GameClock.NowMilliseconds < deadline) return false;
            }
            else if ((ped.Position - target.Position).LengthSquared() > reachDistanceSquared)
            {
                if (GameClock.NowMilliseconds < deadline)
                {
                    return false;
                }

                if (teleportOnTimeout)
                {
                    NpcWalking.TeleportToWaypoint(ped, target.Position);
                    Game.LogTrivial("[Lumen Santé] NPC reposicionado em " + target.Name + ".");
                }
                else
                {
                    ped.Tasks.Clear();
                    WalkToNextPoint(ped);
                    Game.LogTrivial("[Lumen Santé] Nova tentativa de caminhar até " + target.Name + ".");
                    return false;
                }
            }

            if (!target.IsCurve)
            {
                LastGraphPoint = target;
            }

            if (++nextPoint == route.Length)
            {
                if (virtualWalking) NpcWalking.TeleportToWaypoint(ped, target.Position);
                Clear();
                return true;
            }

            WalkToNextPoint(ped);
            return false;
        }

        internal void Clear()
        {
            route = null;
            virtualWalking = false;
            NpcWalking.RestoreGait(clinicalGaitPed);
            clinicalGaitPed = null;
            painIntensityProvider = null;
            lastPainIntensity = null;
            gaitApplied = false;
            gaitPending = false;
            segmentDuration = 0;
        }

        private void WalkToNextPoint(Ped ped)
        {
            Point target = route[nextPoint];
            float reachDistance = ReachDistanceFor(target);
            reachDistanceSquared = reachDistance * reachDistance;
            virtualWalking = BackgroundSimulation;
            // Distant interiors may have no physical floor loaded. Virtual travel
            // advances its clock/waypoints without letting gravity move the ped.
            ped.IsPositionFrozen = virtualWalking;
            Vector3 from = nextPoint == 0 ? origin.Position : route[nextPoint - 1].Position;
            int timeout = virtualWalking
                ? Math.Max(250, (int)Math.Ceiling(Math.Sqrt((target.Position - from).LengthSquared()) * 1000 / speed))
                : NpcWalking.TimeoutFor(ped.Position, target.Position, speed);
            if (!virtualWalking) NpcWalking.GoStraight(ped, target.Position, target.Heading, timeout, speed);
            segmentStartedAt = GameClock.NowMilliseconds;
            segmentDuration = GameClock.FromRealMilliseconds(timeout);
            deadline = segmentStartedAt + segmentDuration;
        }

        private void RefreshClinicalMovement(Ped ped)
        {
            if (clinicalGaitPed == null) return;
            int? pain = lastPainIntensity;
            if (painIntensityProvider != null)
            {
                try { pain = painIntensityProvider(); }
                catch (Exception error)
                {
                    Game.LogTrivial("[Lumen Santé] Falha ao atualizar marcha clínica; mantendo a última condição: " + error.Message);
                    painIntensityProvider = null;
                }
            }

            float updatedSpeed = NpcWalking.SpeedForPain(pain);
            bool speedChanged = Math.Abs(updatedSpeed - speed) > 0.001f;
            bool gaitWanted = NpcWalking.UsesPainGait(pain);
            lastPainIntensity = pain;

            if (gaitWanted != gaitApplied || gaitPending)
            {
                bool applied = NpcWalking.ApplyPainGait(ped, pain);
                gaitPending = !applied && gaitWanted;
                if (applied) gaitApplied = gaitWanted;
            }

            if (!speedChanged) return;
            speed = updatedSpeed;
            if (virtualWalking)
            {
                long now = GameClock.NowMilliseconds;
                double remainingFraction = segmentDuration <= 0 ? 0 :
                    Math.Max(0, Math.Min(1, (double)(deadline - now) / segmentDuration));
                Point target = route[nextPoint];
                Point previous = nextPoint == 0 ? origin : route[nextPoint - 1];
                int timeout = Math.Max(250, (int)Math.Ceiling(
                    Math.Sqrt((target.Position - previous.Position).LengthSquared()) * 1000 / speed));
                segmentStartedAt = now;
                segmentDuration = GameClock.FromRealMilliseconds(timeout);
                deadline = now + (long)Math.Ceiling(segmentDuration * remainingFraction);
            }
            else
            {
                ped.Tasks.Clear();
                WalkToNextPoint(ped);
            }
        }

        private float ReachDistanceFor(Point target)
        {
            if (target.PassingDistance.HasValue)
            {
                return target.PassingDistance.Value;
            }

            if (nextPoint == route.Length - 1)
            {
                return 1.5f;
            }

            Point previous = nextPoint == 0 ? origin : route[nextPoint - 1];
            float segmentLength = (float)Math.Sqrt((target.Position - previous.Position).LengthSquared());
            return target.IsCurve
                ? Math.Min(0.85f, Math.Max(0.55f, segmentLength * 0.7f))
                : Math.Min(2f, Math.Max(1f, segmentLength * 0.55f));
        }
    }
}
