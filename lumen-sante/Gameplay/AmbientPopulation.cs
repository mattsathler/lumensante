using System;
using System.Collections.Generic;
using System.Linq;
using Rage;
using Point = lumen_sante.Gameplay.HospitalPath.Point;

namespace lumen_sante.Gameplay
{
    internal sealed class AmbientPopulation
    {
        private const int PreferredInitialPatients = 12;

        private readonly HospitalPath path;
        private readonly PopulationSettings settings;
        private readonly StaffRoster roster;
        private readonly Point[] staffAnchors;
        private readonly Point[] patientAnchors;
        private readonly Point[] staffStarts;
        private readonly Point[] patientStarts;
        private readonly int maxDoctors;
        private readonly Random random = new Random();
        private readonly List<AmbientPatrol> patrols = new List<AmbientPatrol>();
        private long nextArrival;
        private long nextDeparture;
        private long nextDoctorReplacement;
        private readonly Dictionary<string, long> nextRosterSpawn = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, int> rosterSpawnFailures = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private bool invalidRosterClock;


        internal AmbientPopulation(HospitalPath path, PopulationSettings settings, Point[] staffAnchors,
            Point[] patientAnchors, Point[] staffStarts, Point[] patientStarts, StaffRoster roster = null)
        {
            this.path = path;
            this.settings = settings;
            this.roster = roster;
            this.staffAnchors = staffAnchors;
            this.patientAnchors = patientAnchors;
            this.staffStarts = staffStarts;
            this.patientStarts = patientStarts;
            maxDoctors = Math.Max(PopulationSettings.MinimumDoctors, (int)Math.Ceiling(settings.MaxWorkers / 4d));
        }

        internal IEnumerable<HospitalReceptionist> Actors => patrols.Select(patrol => patrol.Actor);
        internal StaffRoster Roster => roster;
        internal HospitalNow.Observation[] ObserveStaff() => patrols.Where(patrol => patrol.Role != AmbientRole.Patient)
            .Select(patrol => patrol.Observe()).ToArray();
        internal IEnumerable<AmbientPatrol> AvailableDoctors => patrols.Where(patrol => patrol.CanTakeDoctorWork);

        internal void RefreshUniform(string role, bool female)
        {
            foreach (AmbientPatrol patrol in patrols) patrol.RefreshUniform(role, female);
        }

        internal AmbientPatrol FindNurse(Point destination) => patrols
            .Where(patrol => patrol.CanTakeExam)
            .OrderBy(patrol => (patrol.Actor.Actor.Position - destination.Position).LengthSquared())
            .FirstOrDefault();

        internal void Populate()
        {
            int initialPatients = Math.Min(settings.MaxAmbientNpcPatients,
                Math.Max(PreferredInitialPatients, PopulationSettings.MinimumInitialPopulation - settings.MaxWorkers));
            int initialWorkers = PopulationSettings.MinimumInitialPopulation - initialPatients;
            int initialDoctors = Math.Max(PopulationSettings.MinimumDoctors,
                Math.Max(initialWorkers - (settings.MaxWorkers - maxDoctors), Math.Min(maxDoctors, initialWorkers / 4)));
            if (roster?.Value != null)
            {
                ReconcileRoster();
            }
            else
            {
                int workersSpawned = 0;
                foreach (Point start in staffStarts)
                {
                    if (workersSpawned == initialWorkers) break;
                    if (Spawn(workersSpawned < initialDoctors ? AmbientRole.Doctor : AmbientRole.Nurse, start)) workersSpawned++;
                }
            }
            int patientsSpawned = 0;
            foreach (Point start in patientStarts)
            {
                if (path.IsAnchorReserved(start) || patrols.Any(patrol => patrol.Actor.IsAlive &&
                    (patrol.Actor.Actor.Position - start.Position).LengthSquared() < 2.25f)) continue;
                if (patientsSpawned == initialPatients)
                {
                    break;
                }
                if (Spawn(AmbientRole.Patient, start))
                {
                    patientsSpawned++;
                }
            }

            ScheduleArrival();
            nextDeparture = GameClock.NowMilliseconds + GameClock.Minutes(random.Next(45, 91));
        }

        internal void Update(bool allowTurnover, bool allowPatrolMovement)
        {
            for (int index = patrols.Count - 1; index >= 0; index--)
            {
                if (!patrols[index].Actor.IsAlive)
                {
                    patrols[index].Clear();
                    patrols.RemoveAt(index);
                }
            }

            if (allowTurnover)
            {
                if (roster?.Value != null)
                {
                    ReconcileRoster();
                    StartDeparture(patientsOnly: true);
                    StartArrival(patientsOnly: true);
                }
                else
                {
                    EnsureMinimumDoctors();
                    StartDeparture();
                    StartArrival();
                }
            }

            if (!allowPatrolMovement) return;

            // Opportunistic staff interactions are considered before patrols choose a new route.
            // Each actor keeps its own nearby standing anchor reserved throughout the interaction.
            for (int first = 0; first < patrols.Count; first++)
            {
                for (int second = first + 1; second < patrols.Count; second++)
                {
                    patrols[first].TryStartWalkingGlance(patrols[second]);
                    patrols[second].TryStartWalkingGlance(patrols[first]);
                    if (patrols[first].TryStartSocialWith(patrols[second])) break;
                }
            }

            foreach (AmbientPatrol patrol in patrols)
            {
                try
                {
                    patrol.Update();
                }
                catch (InvalidOperationException error)
                {
                    patrol.Clear();
                    Game.LogTrivial("[Lumen Santé] Falha na circulação de ambiente: " + error.Message);
                }
            }
        }

        private void StartArrival(bool patientsOnly = false)
        {
            long now = GameClock.NowMilliseconds;
            if (now < nextArrival || patrols.Count(patrol => patrol.IsEntering) >= 2)
            {
                return;
            }

            int patients = patrols.Count(patrol => patrol.Role == AmbientRole.Patient);
            int workers = patrols.Count - patients;
            bool patientSlot = patientAnchors.Length > 0 && patients < settings.MaxAmbientNpcPatients;
            bool workerSlot = staffAnchors.Length > 0 && !patientsOnly && workers < settings.MaxWorkers;
            if (!patientSlot && !workerSlot)
            {
                return;
            }

            AmbientRole role = patientSlot && (!workerSlot || random.Next(2) == 0)
                ? AmbientRole.Patient : PickWorkerRole();
            Spawn(role, HospitalStaffRoutes.PatientSpawn, entering: true);
            ScheduleArrival();
        }

        internal void ScheduleArrival() =>
            nextArrival = GameClock.NowMilliseconds + GameClock.Minutes(random.Next(15, 31));

        private void EnsureMinimumDoctors()
        {
            int doctors = patrols.Count(patrol => patrol.IsDoctor && patrol.CountsInside);
            if (doctors >= PopulationSettings.MinimumDoctors || GameClock.NowMilliseconds < nextDoctorReplacement) return;
            int entering = patrols.Count(patrol => patrol.IsDoctor && patrol.IsEntering);
            if (doctors + entering >= PopulationSettings.MinimumDoctors ||
                patrols.Count(patrol => patrol.Role != AmbientRole.Patient) >= settings.MaxWorkers) return;
            nextDoctorReplacement = GameClock.NowMilliseconds + GameClock.FromRealMilliseconds(5000);
            Point start = staffStarts.FirstOrDefault(point => !path.IsAnchorReserved(point) &&
                patrols.All(patrol => !patrol.Actor.IsAlive ||
                    (patrol.Actor.Actor.Position - point.Position).LengthSquared() > 2.25f));
            if (start != null) Spawn(AmbientRole.Doctor, start);
        }

        private AmbientRole PickWorkerRole()
        {
            int doctors = patrols.Count(patrol => patrol.Role == AmbientRole.Doctor && !patrol.IsLeaving);
            int nurses = patrols.Count(patrol => patrol.Role == AmbientRole.Nurse);
            if (doctors < PopulationSettings.MinimumDoctors) return AmbientRole.Doctor;
            return doctors < maxDoctors && (nurses >= settings.MaxWorkers - maxDoctors || doctors * 3L <= nurses)
                ? AmbientRole.Doctor : AmbientRole.Nurse;
        }

        private void StartDeparture(bool patientsOnly = false)
        {
            if (GameClock.NowMilliseconds < nextDeparture || patrols.Count(patrol => patrol.IsLeaving) >= 2 ||
                patrols.Count(patrol => patrol.CountsInside) <= PopulationSettings.MinimumInsideForDeparture)
            {
                return;
            }

            int doctorsInside = patrols.Count(patrol => patrol.IsDoctor && patrol.CountsInside);
            AmbientPatrol[] available = patrols.Where(patrol => patrol.CanLeave &&
                (!patientsOnly || patrol.Role == AmbientRole.Patient) &&
                (!patrol.IsDoctor || doctorsInside > PopulationSettings.MinimumDoctors)).ToArray();
            if (available.Length > 0 && available[random.Next(available.Length)].TryLeave())
            {
                nextDeparture = GameClock.NowMilliseconds + GameClock.Minutes(random.Next(45, 91));
            }
        }

        private void ReconcileRoster()
        {
            DateTime now;
            try { now = MedicalAgenda.ReadGameDate(); }
            catch (Exception error)
            {
                if (!invalidRosterClock)
                    Game.LogTrivial("[Lumen Santé] Data inválida no relógio do jogo; escala preservada: " + error.Message);
                invalidRosterClock = true;
                EnsureClockFallback();
                return;
            }
            if (now == default(DateTime))
            {
                EnsureClockFallback();
                return;
            }
            invalidRosterClock = false;

            HashSet<string> desired = new HashSet<string>(roster.Value.Staff
                .Where(member => StaffRoster.IsScheduled(member, now) ||
                    StaffRoster.IsScheduled(member, now.AddMinutes(10)))
                .Select(member => "npc-staff:" + member.Id), StringComparer.OrdinalIgnoreCase);
            foreach (string id in nextRosterSpawn.Keys.Where(id => !desired.Contains(id)).ToArray()) nextRosterSpawn.Remove(id);
            foreach (string id in rosterSpawnFailures.Keys.Where(id => !desired.Contains(id)).ToArray()) rosterSpawnFailures.Remove(id);

            AmbientPatrol[] retiring = patrols.Where(patrol => patrol.StaffId != null &&
                (patrol.StaffId.StartsWith("npc-staff:", StringComparison.Ordinal) ||
                    patrol.StaffId.StartsWith("npc-session:", StringComparison.Ordinal)) && !desired.Contains(patrol.StaffId)).ToArray();
            foreach (AmbientPatrol patrol in retiring) patrol.SetRetiring(true);

            foreach (AmbientPatrol patrol in patrols.Where(patrol => patrol.StaffId != null && desired.Contains(patrol.StaffId)))
                patrol.SetRetiring(false);

            int workers = patrols.Count(patrol => patrol.Role != AmbientRole.Patient);
            foreach (StaffRoster.Member member in roster.Value.Staff
                .Where(member => member.Role != "surgeon" && desired.Contains("npc-staff:" + member.Id))
                .OrderBy(member => member.Role == "nurse" ? 0 : 1))
            {
                string id = "npc-staff:" + member.Id;
                if (patrols.Any(patrol => patrol.StaffId == id) || workers >= settings.MaxWorkers) continue;
                if (nextRosterSpawn.TryGetValue(id, out long retryAt) && GameClock.NowMilliseconds < retryAt) continue;
                Point start = staffStarts.FirstOrDefault(point => !path.IsAnchorReserved(point) &&
                    patrols.All(patrol => !patrol.Actor.IsAlive ||
                        (patrol.Actor.Actor.Position - point.Position).LengthSquared() > 2.25f));
                if (start == null)
                {
                    // A busy entrance is not a failed ped creation; retry when it clears.
                    nextRosterSpawn[id] = GameClock.NowMilliseconds + GameClock.FromRealMilliseconds(5000);
                    continue;
                }
                AmbientRole role = member.Role == "nurse" ? AmbientRole.Nurse :
                    member.Role == "surgeon" ? AmbientRole.Surgeon : AmbientRole.Doctor;
                if (Spawn(role, start, id, member, entering: !start.IsAnchor))
                {
                    workers++;
                    nextRosterSpawn.Remove(id);
                    rosterSpawnFailures.Remove(id);
                }
                else ScheduleRosterRetry(id);
            }

            TryStartEligibleHandover(now);

            // Release at most one physical slot at a time. With room to overlap,
            // wait until the incoming team is actually inside before sending its
            // predecessor away. At capacity, an idle predecessor must leave first.
            if (!patrols.Any(patrol => patrol.Role != AmbientRole.Patient && patrol.IsLeaving))
            {
                foreach (AmbientPatrol patrol in retiring.Where(candidate => candidate.CanLeave))
                {
                    bool doctors = patrol.IsDoctor;
                    int needed = roster.Value.Staff.Count(member => StaffRoster.IsScheduled(member, now) &&
                        (member.Role != "nurse") == doctors);
                    int replacements = patrols.Count(candidate => candidate.StaffId != null &&
                        desired.Contains(candidate.StaffId) && candidate.CountsInside && candidate.IsDoctor == doctors);
                    bool replacementCanEnter = roster.Value.Staff.Any(member => desired.Contains("npc-staff:" + member.Id) &&
                        (member.Role != "nurse") == doctors &&
                        !patrols.Any(candidate => candidate.StaffId == "npc-staff:" + member.Id) &&
                        (!nextRosterSpawn.TryGetValue("npc-staff:" + member.Id, out long retryAt) ||
                            GameClock.NowMilliseconds >= retryAt));
                    bool replacementInTransitAtCapacity = workers >= settings.MaxWorkers && patrols.Any(candidate =>
                        candidate.StaffId != null && desired.Contains(candidate.StaffId) && candidate.IsEntering &&
                        candidate.IsDoctor == doctors);
                    if (replacements >= needed ||
                        (workers >= settings.MaxWorkers && replacementCanEnter && !replacementInTransitAtCapacity))
                    {
                        patrol.TryLeave();
                        break;
                    }
                }
            }
        }

        private void TryStartEligibleHandover(DateTime gameDate)
        {
            if (roster?.Value == null) return;
            AmbientPatrol[] staff = patrols.Where(patrol => patrol.StaffMember != null).ToArray();
            foreach (AmbientPatrol outgoing in staff)
            {
                foreach (AmbientPatrol incoming in staff)
                {
                    if (outgoing == incoming || !StaffRoster.IsHandoverWindow(
                        outgoing.StaffMember, incoming.StaffMember, gameDate)) continue;
                    if (outgoing.TryStartHandoverWith(incoming)) return;
                }
            }
        }

        private void EnsureClockFallback()
        {
            // Keep the last known team on clock errors. Only bootstrap a session
            // team if no workers exist, so recovery can replace it normally.
            if (patrols.Any(patrol => patrol.StaffId != null && patrol.StaffId.StartsWith("npc-staff:", StringComparison.Ordinal)) ||
                GameClock.NowMilliseconds < nextDoctorReplacement) return;
            nextDoctorReplacement = GameClock.NowMilliseconds + GameClock.FromRealMilliseconds(5000);
            int spawned = patrols.Count(patrol => patrol.Role != AmbientRole.Patient);
            int doctors = patrols.Count(patrol => patrol.IsDoctor);
            foreach (Point start in staffStarts)
            {
                if (spawned >= Math.Min(settings.MaxWorkers, 4)) break;
                if (path.IsAnchorReserved(start) || patrols.Any(patrol => patrol.Actor.IsAlive &&
                    (patrol.Actor.Actor.Position - start.Position).LengthSquared() <= 2.25f)) continue;
                bool doctor = doctors < PopulationSettings.MinimumDoctors;
                if (Spawn(doctor ? AmbientRole.Doctor : AmbientRole.Nurse, start))
                {
                    spawned++;
                    if (doctor) doctors++;
                }
            }
        }

        private void ScheduleRosterRetry(string id)
        {
            int failures = rosterSpawnFailures.TryGetValue(id, out int previous) ? previous + 1 : 1;
            rosterSpawnFailures[id] = failures;
            if (failures >= 6)
            {
                nextRosterSpawn[id] = long.MaxValue;
                Game.LogTrivial("[Lumen Santé] Funcionário " + id + " não foi criado após seis tentativas; cobertura degradada até a próxima escala.");
                return;
            }
            nextRosterSpawn[id] = GameClock.NowMilliseconds + GameClock.FromRealMilliseconds(5000);
        }

        private bool Spawn(AmbientRole role, Point start, bool entering = false) => Spawn(role, start, null, null, entering);

        private bool Spawn(AmbientRole role, Point start, string persistentId, StaffRoster.Member member, bool entering = true)
        {
            if (role == AmbientRole.Surgeon) return false;
            string model = role == AmbientRole.Doctor ? "s_m_m_doctor_01" : "s_f_y_scrubs_01";

            string name = role == AmbientRole.Patient ? null : member?.Name ?? PatientNames.Pick(random, role == AmbientRole.Nurse);
            string staffId = role == AmbientRole.Patient ? null : persistentId ?? "npc-session:" + Guid.NewGuid().ToString("N");
            var patrol = new AmbientPatrol(role, model, path, start,
                role == AmbientRole.Patient ? patientAnchors : staffAnchors, random, name, staffId, member);
            patrol.Start(entering);
            if (!patrol.Actor.IsAlive)
            {
                patrol.Clear();
                return false;
            }

            patrols.Add(patrol);
            return true;
        }

        internal void Clear()
        {
            foreach (AmbientPatrol patrol in patrols)
            {
                patrol.Clear();
            }
            patrols.Clear();
        }
    }
}
