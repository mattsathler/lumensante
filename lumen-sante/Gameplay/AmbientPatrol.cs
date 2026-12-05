using System;
using System.Collections.Generic;
using System.Linq;
using Rage;
using Rage.Native;
using Point = lumen_sante.Gameplay.HospitalPath.Point;

namespace lumen_sante.Gameplay
{
    internal enum AmbientRole { Patient, Nurse, Doctor, Surgeon }

    internal sealed class AmbientPatrol
    {
        private readonly HospitalPath path;
        private readonly Point[] anchors;
        private readonly Random random;
        private readonly StaffRoster.Member staffProfile;
        private readonly NpcRoute walker = new NpcRoute();
        private Point currentStop;
        private Point reservedAnchor;
        private Point destination;
        private long nextAction;
        private long departureEligibleAt;
        private bool seated;
        private bool assignedToExam;
        private bool retiring;
        private AmbientPatrol socialPartner;
        private long socialUntil;
        private long nextSocialAllowed;
        private bool socialGreetingStarted;
        private AmbientPatrol lookTarget;
        private AmbientPatrol lookedAtBy;
        private long nextLookAllowed;
        private long lookUntil;
        private long nextHandoverAllowed;
        private long optionalActionUntil;
        private bool usingPhone;
        private Travel travel;
        private (string Dictionary, string Clip) lastAnimation;

        private enum Travel { Inside, EnteringToReception, LeavingToOutside }

        internal AmbientPatrol(AmbientRole role, string model, HospitalPath path, Point start, Point[] anchors, Random random, string name = null, string staffId = null, StaffRoster.Member staffProfile = null)
        {
            Role = role;
            Name = name;
            StaffId = staffId;
            this.staffProfile = staffProfile;
            Actor = new HospitalReceptionist(modelName: staffProfile == null ? model :
                (staffProfile.Female ? "mp_f_freemode_01" : "mp_m_freemode_01"), employeeName: name);
            this.path = path;
            this.anchors = anchors;
            this.random = random;
            currentStop = start;
        }

        internal HospitalReceptionist Actor { get; }
        internal AmbientRole Role { get; }
        internal string Name { get; }
        internal string StaffId { get; }
        internal StaffRoster.Member StaffMember => staffProfile;
        internal bool IsDoctor => Role == AmbientRole.Doctor || Role == AmbientRole.Surgeon;
        internal void SetRetiring(bool value)
        {
            bool changed = retiring != value;
            retiring = value;
            if (value && changed)
            {
                CancelSocial();
                CancelOptionalAction();
                CancelLook();
                // Idle rest must not hold up the next shift; clinical work and
                // an active route still retain their own completion guards.
                nextAction = GameClock.NowMilliseconds;
                departureEligibleAt = GameClock.NowMilliseconds;
            }
        }
        internal bool CountsInside => Actor.IsAlive && travel == Travel.Inside;
        internal bool IsEntering => travel == Travel.EnteringToReception;
        internal bool IsLeaving => travel == Travel.LeavingToOutside;
        internal bool CanLeave => CountsInside && !walker.IsWalking &&
            !assignedToExam && socialPartner == null && GameClock.NowMilliseconds >= Math.Max(nextAction, departureEligibleAt);
        internal bool CanTakeExam => Role == AmbientRole.Nurse && CountsInside && !retiring && !assignedToExam;
        internal bool CanTakeDoctorWork => IsDoctor && CountsInside && !retiring && !assignedToExam && !walker.IsWalking;

        internal HospitalNow.Observation Observe()
        {
            bool alive = Actor.IsAlive;
            return new HospitalNow.Observation
            {
                Id = StaffId, Name = Name,
                Role = Role == AmbientRole.Nurse ? "nurse" : Role == AmbientRole.Surgeon ? "surgeon" : "doctor",
                Alive = alive, Present = alive && CountsInside, Entering = IsEntering, Leaving = IsLeaving,
                Retiring = retiring, Reserved = assignedToExam,
                Available = Role == AmbientRole.Nurse ? CanTakeExam : CanTakeDoctorWork,
                Description = assignedToExam ? "Atividade não informada" : IsEntering ? "Chegando ao hospital" : IsLeaving ? "Saindo do hospital" :
                    usingPhone ? "Usando telefone" : socialPartner != null ? "Conversando com colega" : walker.IsWalking ? "Circulando" : retiring ? "Aguardando saída" : "Disponível",
                Place = assignedToExam ? null : walker.IsWalking ? destination?.Name : currentStop?.Name,
                Destination = !assignedToExam && walker.IsWalking
            };
        }

        internal void TryStartWalkingGlance(AmbientPatrol other)
        {
            long now = GameClock.NowMilliseconds;
            if (other == null || other == this || Role == AmbientRole.Patient || !walker.IsWalking ||
                !Actor.IsAlive || lookTarget != null || lookedAtBy != null || now < nextLookAllowed ||
                other.Role == AmbientRole.Patient || !other.Actor.IsAlive || !other.walker.IsWalking ||
                other.lookTarget != null || other.lookedAtBy != null) return;
            float distanceSquared = (Actor.Actor.Position - other.Actor.Actor.Position).LengthSquared();
            if (distanceSquared < 9f || distanceSquared > 100f) return;

            try
            {
                NativeFunction.Natives.TASK_LOOK_AT_ENTITY(Actor.Actor, other.Actor.Actor, 1200, 2048, 3);
                lookTarget = other;
                other.lookedAtBy = this;
                lookUntil = now + GameClock.FromRealMilliseconds(1200);
                other.lookUntil = lookUntil;
                nextLookAllowed = now + GameClock.FromRealMilliseconds(random.Next(25000, 50001));
            }
            catch (Exception error)
            {
                Game.LogTrivial("[Lumen Santé] Olhar contextual não iniciado: " + error.Message);
            }
        }

        internal bool TryStartSocialWith(AmbientPatrol other)
        {
            long now = GameClock.NowMilliseconds;
            if (other == null || other == this || Role == AmbientRole.Patient || other.Role == AmbientRole.Patient ||
                !CanStartSocial(now) || !other.CanStartSocial(now) || currentStop == other.currentStop ||
                currentStop.SeatedAnchor.HasValue || (Actor.Actor.Position - other.Actor.Actor.Position).LengthSquared() > 16f)
                return false;

            return StartSocialInteraction(other, now);
        }

        internal bool TryStartHandoverWith(AmbientPatrol incoming)
        {
            long now = GameClock.NowMilliseconds;
            if (incoming == null || incoming == this || staffProfile == null || incoming.staffProfile == null ||
                !retiring || incoming.retiring || Role != incoming.Role || !CanWaitForHandover(now) ||
                !incoming.CanWaitForHandover(now) || now < nextHandoverAllowed || now < incoming.nextHandoverAllowed ||
                (Actor.Actor.Position - incoming.Actor.Actor.Position).LengthSquared() > 16f)
                return false;

            if (!StartSocialInteraction(incoming, now)) return false;
            nextHandoverAllowed = incoming.nextHandoverAllowed = now + GameClock.Minutes(10);
            return true;
        }

        private bool StartSocialInteraction(AmbientPatrol other, long now)
        {

            try
            {
                const string dictionary = "gestures@m@standing@casual";
                HospitalReceptionist.LoadAnimation(dictionary);
                socialPartner = other;
                other.socialPartner = this;
                socialGreetingStarted = other.socialGreetingStarted = false;
                socialUntil = other.socialUntil = now + GameClock.FromRealMilliseconds(700);
                Actor.Actor.Tasks.Clear();
                other.Actor.Actor.Tasks.Clear();
                NativeFunction.Natives.TASK_LOOK_AT_ENTITY(Actor.Actor, other.Actor.Actor, 700, 2048, 3);
                NativeFunction.Natives.TASK_LOOK_AT_ENTITY(other.Actor.Actor, Actor.Actor, 700, 2048, 3);
                return true;
            }
            catch (Exception error)
            {
                CancelSocial();
                other.CancelSocial();
                Game.LogTrivial("[Lumen Santé] Interação breve entre funcionários não iniciada: " + error.Message);
                return false;
            }
        }

        internal Point AssignToExam()
        {
            // Clinical work can interrupt an ambient walk. Release the old walker
            // and resume from the calibrated node nearest the actual live position.
            Point origin = walker.IsWalking
                ? path.FindNearestWaypoint(Actor.Actor.Position) ?? walker.LastGraphPoint ?? currentStop
                : currentStop;
            walker.Clear();
            CancelSocial();
            CancelOptionalAction();
            CancelLook();
            LeaveStop(Actor.Actor);
            currentStop = origin;
            assignedToExam = true;
            return currentStop;
        }

        internal void ResumeAfterExam(Point point)
        {
            currentStop = point;
            assignedToExam = false;
            nextAction = GameClock.NowMilliseconds + GameClock.FromRealMilliseconds(2000);
        }

        internal void RefreshUniform(string role, bool female)
        {
            if (staffProfile == null || staffProfile.Role != role || staffProfile.Female != female || !Actor.IsAlive) return;
            DoctorAppearance.Wear(Actor.Actor, staffProfile.Uniform);
        }

        internal void Start(bool entering = false)
        {
            try
            {
                if (Role == AmbientRole.Patient)
                {
                    Actor.CreateStanding(PatientAppearance.Create(random, currentStop.Position, currentStop.Heading));
                }
                else
                {
                    Actor.CreateStanding(currentStop.Position, currentStop.Heading);
                }
                if (staffProfile != null)
                {
                    DoctorAppearance.Apply(Actor.Actor, staffProfile.Face);
                    DoctorAppearance.Wear(Actor.Actor, staffProfile.Uniform);
                }
                else if (Role != AmbientRole.Patient)
                {
                    NativeFunction.Natives.SET_PED_RANDOM_COMPONENT_VARIATION(Actor.Actor, false);
                }

                if (entering)
                {
                    FollowPortal(HospitalStaffRoutes.Reception, Travel.EnteringToReception);
                    return;
                }

                SetDepartureTime();
                if (currentStop.IsAnchor && path.TryReserveAnchor(currentStop))
                {
                    reservedAnchor = currentStop;
                    RestAtAnchor(Actor.Actor);
                }
                else
                {
                    nextAction = GameClock.NowMilliseconds + GameClock.FromRealMilliseconds(random.Next(12000, 36001));
                }
            }
            catch (Exception error)
            {
                ReleaseAnchor();
                Actor.Clear();
                Game.LogTrivial("[Lumen Santé] Falha ao criar NPC de ambiente em " + currentStop.Name + ": " + error.Message);
            }
        }

        internal bool TryLeave()
        {
            if (!CanLeave)
            {
                return false;
            }

            CancelOptionalAction();
            FollowPortal(HospitalStaffRoutes.PatientSpawn, Travel.LeavingToOutside);
            return true;
        }

        internal void Update()
        {
            if (!Actor.IsAlive)
            {
                CancelLook();
                walker.Clear();
                LeaveStop(Actor.Actor);
                return;
            }

            if (assignedToExam)
            {
                return;
            }

            if (usingPhone)
            {
                if (GameClock.NowMilliseconds < optionalActionUntil) return;
                usingPhone = false;
                RestAtAnchor(Actor.Actor);
                return;
            }

            if (socialPartner != null)
            {
                if (!Actor.IsAlive || !socialPartner.Actor.IsAlive) CancelSocial();
                else if (GameClock.NowMilliseconds >= socialUntil && !socialGreetingStarted)
                {
                    StartSocialGreeting();
                    return;
                }
                else if (GameClock.NowMilliseconds >= socialUntil) FinishSocial();
                else return;
            }

            Ped ped = Actor.Actor;
            long now = GameClock.NowMilliseconds;
            if ((lookTarget != null || lookedAtBy != null) && now >= lookUntil) CancelLook();
            if (!walker.IsWalking)
            {
                if (now >= nextAction)
                {
                    if (TryStartPhoneAction(ped)) return;
                    FindNextDestination(ped);
                }
                return;
            }

            if (!walker.Update(ped))
            {
                return;
            }

            currentStop = destination;
            if (travel == Travel.LeavingToOutside)
            {
                Clear();
                return;
            }
            if (travel == Travel.EnteringToReception)
            {
                travel = Travel.Inside;
                SetDepartureTime();
                nextAction = now;
                return;
            }

            if (currentStop == reservedAnchor)
            {
                RestAtAnchor(ped);
            }
            else
            {
                ped.Tasks.StandStill(8000);
                nextAction = now + GameClock.FromRealMilliseconds(random.Next(8000, 16001));
            }
        }

        internal void Clear()
        {
            CancelSocial();
            CancelOptionalAction();
            CancelLook();
            walker.Clear();
            ReleaseAnchor();
            Actor.Clear();
        }

        private bool CanStartSocial(long now) => Actor.IsAlive && Role != AmbientRole.Patient && CountsInside &&
            !retiring && !assignedToExam && socialPartner == null && !usingPhone && !walker.IsWalking &&
            currentStop.IsAnchor && reservedAnchor == currentStop && !currentStop.SeatedAnchor.HasValue &&
            now >= nextAction && now >= nextSocialAllowed;

        private bool CanWaitForHandover(long now) => Actor.IsAlive && Role != AmbientRole.Patient && CountsInside &&
            !assignedToExam && socialPartner == null && !usingPhone && !walker.IsWalking &&
            currentStop.IsAnchor && reservedAnchor == currentStop && !currentStop.SeatedAnchor.HasValue &&
            now >= nextAction && now >= nextSocialAllowed;

        private void FinishSocial()
        {
            AmbientPatrol partner = socialPartner;
            socialPartner = null;
            socialGreetingStarted = false;
            if (Actor.IsAlive)
            {
                Actor.Actor.Tasks.Clear();
                Actor.Actor.Tasks.StandStill(500);
                nextAction = GameClock.NowMilliseconds + GameClock.FromRealMilliseconds(500);
                nextSocialAllowed = GameClock.NowMilliseconds + GameClock.FromRealMilliseconds(random.Next(45000, 90001));
            }
            if (partner != null && partner.socialPartner == this) partner.FinishSocialPartner(this);
        }

        private void FinishSocialPartner(AmbientPatrol partner)
        {
            if (socialPartner != partner) return;
            socialPartner = null;
            socialGreetingStarted = false;
            if (Actor.IsAlive)
            {
                Actor.Actor.Tasks.Clear();
                Actor.Actor.Tasks.StandStill(500);
                nextAction = GameClock.NowMilliseconds + GameClock.FromRealMilliseconds(500);
                nextSocialAllowed = GameClock.NowMilliseconds + GameClock.FromRealMilliseconds(random.Next(45000, 90001));
            }
        }

        private void CancelSocial()
        {
            AmbientPatrol partner = socialPartner;
            if (socialPartner == null) return;
            socialPartner = null;
            socialGreetingStarted = false;
            if (Actor.IsAlive)
            {
                Actor.Actor.Tasks.Clear();
                Actor.Actor.Tasks.StandStill(500);
            }
            if (partner != null && partner.socialPartner == this)
            {
                partner.socialPartner = null;
                partner.socialGreetingStarted = false;
                if (partner.Actor.IsAlive)
                {
                    partner.Actor.Actor.Tasks.Clear();
                    partner.Actor.Actor.Tasks.StandStill(500);
                }
            }
        }

        private void StartSocialGreeting()
        {
            AmbientPatrol partner = socialPartner;
            if (partner == null || !Actor.IsAlive || !partner.Actor.IsAlive)
            {
                CancelSocial();
                return;
            }

            const string dictionary = "gestures@m@standing@casual";
            const string clip = "gesture_hello";
            Actor.Actor.Tasks.Clear();
            partner.Actor.Actor.Tasks.Clear();
            NativeFunction.Natives.TASK_PLAY_ANIM(Actor.Actor, dictionary, clip, 4f, -4f, 1500, 0, 0f, false, false, false);
            NativeFunction.Natives.TASK_PLAY_ANIM(partner.Actor.Actor, dictionary, clip, 4f, -4f, 1500, 0, 0f, false, false, false);
            socialGreetingStarted = partner.socialGreetingStarted = true;
            socialUntil = partner.socialUntil = GameClock.NowMilliseconds + GameClock.FromRealMilliseconds(1500);
        }

        private bool TryStartPhoneAction(Ped ped)
        {
            long now = GameClock.NowMilliseconds;
            if (Role == AmbientRole.Patient || retiring || assignedToExam || usingPhone ||
                !currentStop.IsAnchor || reservedAnchor != currentStop || currentStop.SeatedAnchor.HasValue ||
                random.Next(4) != 0) return false;
            try
            {
                ped.Tasks.Clear();
                NativeFunction.Natives.TASK_USE_MOBILE_PHONE_TIMED(ped, 5000);
                usingPhone = true;
                optionalActionUntil = now + GameClock.FromRealMilliseconds(5000);
                return true;
            }
            catch (Exception error)
            {
                ped.Tasks.Clear();
                nextAction = now + GameClock.FromRealMilliseconds(10000);
                Game.LogTrivial("[Lumen Santé] Uso opcional de telefone não iniciado: " + error.Message);
                return false;
            }
        }

        private void CancelOptionalAction()
        {
            if (!usingPhone) return;
            usingPhone = false;
            optionalActionUntil = 0;
            if (Actor.IsAlive) Actor.Actor.Tasks.Clear();
        }

        private void CancelLook()
        {
            AmbientPatrol target = lookTarget;
            AmbientPatrol viewer = lookedAtBy;
            lookTarget = null;
            lookedAtBy = null;
            lookUntil = 0;
            if (target != null && target.lookedAtBy == this) target.lookedAtBy = null;
            if (viewer != null && viewer.lookTarget == this)
            {
                viewer.lookTarget = null;
                viewer.lookUntil = 0;
                if (viewer.Actor.IsAlive) NativeFunction.Natives.TASK_CLEAR_LOOK_AT(viewer.Actor.Actor);
            }
            if (Actor.IsAlive) NativeFunction.Natives.TASK_CLEAR_LOOK_AT(Actor.Actor);
        }

        private void SetDepartureTime() =>
            departureEligibleAt = GameClock.NowMilliseconds + GameClock.FromRealMilliseconds(random.Next(60000, 120001));

        private void FollowPortal(Point target, Travel nextTravel)
        {
            Point[] waypoints = path.FindRoute(currentStop, target);
            if (waypoints == null)
            {
                throw new InvalidOperationException("Sem rota de " + currentStop.Name + " até " + target.Name + ".");
            }

            Ped ped = Actor.Actor;
            LeaveStop(ped);
            travel = nextTravel;
            if (waypoints.Length == 0) waypoints = new[] { target };
            FollowRoute(ped, waypoints);
        }

        private void FindNextDestination(Ped ped)
        {
            Point[] openAnchors = anchors.Where(anchor => anchor != currentStop && !path.IsAnchorReserved(anchor)).ToArray();
            Point[] preferredAnchors = openAnchors.Where(IsRoleAppropriateAnchor).ToArray();
            IEnumerable<Point> available = preferredAnchors.Length > 0 && random.Next(4) != 0
                ? preferredAnchors.OrderBy(_ => random.Next()).Concat(openAnchors.Except(preferredAnchors).OrderBy(_ => random.Next()))
                : openAnchors.OrderBy(_ => random.Next());
            foreach (Point anchor in available)
            {
                Point[] waypoints = path.FindRoute(currentStop, anchor);
                if (waypoints != null && waypoints.Length > 0 && path.TryReserveAnchor(anchor))
                {
                    LeaveStop(ped);
                    reservedAnchor = anchor;
                    FollowRoute(ped, waypoints);
                    return;
                }
            }

            // Liberar o posto evita que NPCs em anchors ocupados fiquem esperando uns pelos outros.
            Point exit = currentStop.IsAnchor ? path.FindExit(currentStop) : null;
            if (exit != null)
            {
                LeaveStop(ped);
                FollowRoute(ped, new[] { exit });
            }
            else
            {
                nextAction = GameClock.NowMilliseconds + GameClock.FromRealMilliseconds(random.Next(6000, 12001));
            }
        }

        private bool IsRoleAppropriateAnchor(Point anchor)
        {
            string name = anchor.Name ?? string.Empty;
            if (Role == AmbientRole.Nurse)
                return name.IndexOf("funcionários", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("recovery room", StringComparison.OrdinalIgnoreCase) >= 0;
            if (IsDoctor)
                return name.IndexOf("doctor", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("funcionários", StringComparison.OrdinalIgnoreCase) >= 0;
            return false;
        }

        private void FollowRoute(Ped ped, Point[] waypoints)
        {
            CancelLook();
            destination = waypoints[waypoints.Length - 1];
            walker.Start(ped, currentStop, waypoints);
        }

        private void RestAtAnchor(Ped ped)
        {
            var animations = currentStop.Animations;
            int animationIndex = random.Next(animations.Length);
            if (animations.Length > 1)
            {
                var selected = animations[animationIndex];
                if (selected.Dictionary == lastAnimation.Dictionary && selected.Clip == lastAnimation.Clip)
                {
                    animationIndex = (animationIndex + random.Next(1, animations.Length)) % animations.Length;
                }
            }
            var animation = animations[animationIndex];
            int duration = currentStop.SeatedAnchor.HasValue
                ? random.Next(45000, 105001) : random.Next(25000, 65001);
            long stay = Role == AmbientRole.Patient
                ? GameClock.Minutes(currentStop.SeatedAnchor.HasValue ? random.Next(90, 181) : random.Next(60, 121))
                : GameClock.FromRealMilliseconds(duration);
            try
            {
                HospitalReceptionist.LoadAnimation(animation.Dictionary);
                Vector3 position = currentStop.SeatedAnchor ?? currentStop.Position;
                ped.Tasks.Clear();
                if (currentStop.SeatedAnchor.HasValue)
                {
                    NativeFunction.Natives.SET_ENTITY_COLLISION(ped, false, true);
                    NativeFunction.Natives.SET_ENTITY_COORDS_NO_OFFSET(ped,
                        position.X, position.Y, position.Z, false, false, false);
                    ped.IsPositionFrozen = true;
                    seated = true;
                }

                NativeFunction.Natives.TASK_PLAY_ANIM_ADVANCED(ped, animation.Dictionary, animation.Clip,
                    position.X, position.Y, position.Z, 0f, 0f, currentStop.Heading, 8f, 4f,
                    animation.Loop ? -1 : animation.Duration, animation.Loop ? (int)AnimationFlags.Loop : 0,
                    0f, 0, 0);
                if (animations.Length > 1)
                {
                    lastAnimation = (animation.Dictionary, animation.Clip);
                }
                nextAction = GameClock.NowMilliseconds + stay;
            }
            catch (InvalidOperationException error)
            {
                Game.LogTrivial("[Lumen Santé] Falha na animação de ambiente em " + currentStop.Name + ": " + error.Message);
                LeaveStop(ped);
                nextAction = GameClock.NowMilliseconds + GameClock.FromRealMilliseconds(6000);
            }
        }

        private void LeaveStop(Ped ped)
        {
            if (seated && ped != null && ped.Exists())
            {
                ped.IsPositionFrozen = false;
                if (ped.IsAlive)
                {
                    NpcWalking.TeleportToWaypoint(ped, currentStop.Position);
                }
                NativeFunction.Natives.SET_ENTITY_COLLISION(ped, true, true);
            }
            seated = false;
            ReleaseAnchor();
        }

        private void ReleaseAnchor()
        {
            if (reservedAnchor != null)
            {
                path.ReleaseAnchor(reservedAnchor);
                reservedAnchor = null;
            }
        }
    }
}
