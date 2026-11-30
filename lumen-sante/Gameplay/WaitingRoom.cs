using System;
using System.Collections.Generic;
using System.Linq;
using Rage;
using Point = lumen_sante.Gameplay.HospitalPath.Point;

namespace lumen_sante.Gameplay
{
    internal sealed class WaitingRoom
    {
        private const int MinimumOccupants = 10;
        private const int MaximumOccupants = 14;
        private readonly Random random = new Random();
        private readonly HospitalPath path;
        private readonly NpcRoute walker = new NpcRoute();
        private readonly Point[] placeApproaches;
        private long nextArrival;

        private int populationTarget;
        private Ped arrivingPatient;

        private int arrivalPlaceIndex;
        private bool priorityArrival;



        internal static readonly (string Name, string Dictionary, string Clip) ElbowOnKnee =
            ("Cotovelo no joelho", "amb@prop_human_seat_chair@male@left_elbow_on_knee@base", "base");
        internal static readonly (string Name, string Dictionary, string Clip) FootForward =
            ("Pé à frente", "amb@prop_human_seat_chair@male@right_foot_out@base", "base");

        internal static readonly (string Name, string Dictionary, string Clip)[] SeatedPoses =
        {
            ("Espera", HospitalShift.PatientChairAnimation, HospitalShift.PatientChairClip),
            ElbowOnKnee,
            FootForward
        };
        internal static readonly (string Name, string Dictionary, string Clip) ReceptionStandingIdle =
            ("Idle em pé", "amb@world_human_stand_impatient@male@no_sign@base", "base");

        private static readonly (Vector3 Position, float Heading)[] LegacySeats =
        {
            (new Vector3(352.004f, -1395.091f, 31.955f), 233.3f),
            (new Vector3(351.604f, -1395.442f, 31.955f), 233.3f),
            (new Vector3(350.055f, -1397.393f, 31.955f), 233.3f),
            (new Vector3(349.355f, -1398.244f, 31.955f), 233.3f),
            (new Vector3(349.658f, -1397.749f, 31.955f), 233.3f),
            (new Vector3(346.541f, -1396.652f, 31.947f), 232.7f),
            (new Vector3(346.941f, -1396.201f, 31.947f), 232.7f),
            (new Vector3(347.241f, -1395.701f, 31.947f), 232.7f),
            (new Vector3(347.741f, -1395.150f, 31.947f), 232.7f),
            (new Vector3(348.091f, -1394.750f, 31.947f), 232.7f),
            (new Vector3(348.391f, -1394.249f, 31.947f), 232.7f),
            (new Vector3(349.841f, -1392.748f, 31.947f), 232.7f),
            (new Vector3(350.140f, -1392.247f, 31.947f), 232.7f),
            (new Vector3(350.440f, -1391.847f, 31.947f), 232.7f)
        };


        private (Vector3 Position, float Heading)[] configuredSeats;
        private bool configuredHospital;
        private (Vector3 Position, float Heading)[] Seats => configuredSeats ?? LegacySeats;
        private (Vector3 Position, float Heading)[] configuredStandingPlaces;
        private (Vector3 Position, float Heading)[] StandingPlaces => configuredStandingPlaces ?? Array.Empty<(Vector3, float)>();
        private int PlaceCount => Seats.Length + StandingPlaces.Length;
        internal static IReadOnlyDictionary<string, Point> DefaultPoints => LegacySeats
            .Select((seat, index) => new { Key = "waiting.seat." + index, Value = new Point("Espera " + index, seat.Position, seat.Heading) })
            .ToDictionary(item => item.Key, item => item.Value);
        internal void Configure(HospitalLayout layout)
        {
            configuredHospital = layout?.Layout == "configured-v1";
            configuredSeats = null;
            configuredStandingPlaces = null;
            if (layout == null) return;
            var seats = layout.Points.Where(item => item.Key.StartsWith("waiting.seat.", StringComparison.Ordinal))
                .OrderBy(item => int.Parse(item.Key.Substring("waiting.seat.".Length), System.Globalization.CultureInfo.InvariantCulture))
                .Select(item => (item.Value.Position, item.Value.Heading)).ToArray();
            if (seats.Length > 0 || layout.Id != "central-los-santos") configuredSeats = seats;
            configuredStandingPlaces = layout.Points.Where(item => item.Key.StartsWith("waiting.standing.", StringComparison.Ordinal))
                .OrderBy(item => int.Parse(item.Key.Substring("waiting.standing.".Length), System.Globalization.CultureInfo.InvariantCulture))
                .Select(item => (item.Value.Position, item.Value.Heading)).ToArray();
        }
        private readonly Dictionary<int, HospitalReceptionist> occupants = new Dictionary<int, HospitalReceptionist>();
        private readonly List<int> queue = new List<int>();
        internal IEnumerable<HospitalReceptionist> Occupants => occupants.Values;
        internal IEnumerable<Ped> Patients => occupants.Values.Where(actor => actor.IsAlive).Select(actor => actor.Actor)
            .Concat(arrivingPatient != null && arrivingPatient.Exists() && arrivingPatient.IsAlive
                ? new[] { arrivingPatient } : Array.Empty<Ped>());
        internal int WaitingPatientCount => queue.Count(index => occupants[index].IsAlive);
        internal event Action<Ped> PatientReady;
        internal bool CanReceiveReturningPatient => PlaceCount > 0 && arrivingPatient == null &&
            Enumerable.Range(0, PlaceCount).Any(index => !occupants.TryGetValue(index, out HospitalReceptionist actor) || !actor.IsAlive);
        internal Point ArrivalSpawnPoint => StandingPlaces.Length > 0
            ? placeApproaches[Seats.Length] : path.Routes.PatientArrivalIdle;

        internal void ReceiveReturningPatient(Ped patient)
        {
            if (!TryStartArrival(patient, false)) throw new InvalidOperationException("Sem vaga livre ou rota para a recepção.");
        }

        internal bool ReceiveFromConsultation(Ped patient, Point origin) => TryStartArrival(patient, true);

        internal bool ReceiveAtReception(Ped patient) => TryStartArrival(patient, true);

        private bool TryStartArrival(Ped patient, bool priority)
        {
            if (!CanReceiveReturningPatient || patient == null || !patient.Exists()) return false;
            int place = PickFreePlace(random);
            if (place < 0) return false;
            Point[] route = path.FindRouteFromPosition(patient.Position, placeApproaches[place], out Point origin);
            if (route == null) return false;
            arrivingPatient = patient;
            arrivalPlaceIndex = place;
            priorityArrival = priority;
            patient.IsPersistent = true;
            patient.BlockPermanentEvents = true;
            patient.IsPositionFrozen = false;
            Rage.Native.NativeFunction.Natives.SET_ENTITY_COLLISION(patient, true, true);
            walker.Start(patient, origin, route);
            return true;
        }

        internal WaitingRoom(HospitalStaffRoutes routes, HospitalLayout layout)
        {
            Configure(layout);
            path = routes.Path;
            placeApproaches = Enumerable.Range(0, PlaceCount).Select(index =>
            {
                var place = PlaceAt(index);
                int placeNumber = IsStandingPlace(index) ? index - Seats.Length : index;
                return routes.AddWaitingPlace(placeNumber, place.Position, place.Heading, IsStandingPlace(index));
            }).ToArray();
        }

        private int PickFreePlace(Random selection)
        {
            int[] freeSeats = Enumerable.Range(0, Seats.Length)
                .Where(index => !occupants.TryGetValue(index, out HospitalReceptionist actor) || !actor.IsAlive)
                .ToArray();
            if (freeSeats.Length > 0) return freeSeats[selection.Next(freeSeats.Length)];
            int[] freeStandingPlaces = Enumerable.Range(Seats.Length, StandingPlaces.Length)
                .Where(index => !occupants.TryGetValue(index, out HospitalReceptionist actor) || !actor.IsAlive)
                .ToArray();
            return freeStandingPlaces.Length == 0 ? -1 : freeStandingPlaces[selection.Next(freeStandingPlaces.Length)];
        }

        private bool IsStandingPlace(int index) => index >= Seats.Length;

        private (Vector3 Position, float Heading) PlaceAt(int index) => index < Seats.Length
            ? Seats[index] : StandingPlaces[index - Seats.Length];

        internal bool IsWaiting(Ped patient) => queue.Any(index => occupants[index].IsAlive && occupants[index].Actor == patient);

        internal bool TryGetPatientStation(Ped patient, out Point approach, out Vector3 position, out float heading,
            out string dictionary, out string clip)
        {
            int index = queue.FindIndex(seat => occupants[seat].IsAlive && occupants[seat].Actor == patient);
            if (index < 0)
            {
                approach = null; position = default(Vector3); heading = 0; dictionary = null; clip = null;
                return false;
            }
            int placeIndex = queue[index];
            var place = PlaceAt(placeIndex);
            approach = placeApproaches[placeIndex]; position = place.Position; heading = place.Heading;
            dictionary = occupants[placeIndex].AnimationDictionary; clip = occupants[placeIndex].AnimationClip;
            return true;
        }

        internal Ped FirstWaiting(Func<Ped, bool> accept) => queue
            .Where(index => occupants[index].IsAlive).Select(index => occupants[index].Actor).FirstOrDefault(accept);

        internal void RemovePatient(Ped patient)
        {
            if (patient == null) return;
            if (arrivingPatient == patient)
            {
                DiscardArrival();
                return;
            }
            int index = queue.FindIndex(seat => occupants[seat].Actor == patient);
            if (index < 0) return;
            int seatIndex = queue[index];
            occupants[seatIndex].Clear();
            occupants.Remove(seatIndex);
            queue.RemoveAt(index);
        }

        internal bool TryCallPatient(out Ped patient, out Point approach, Ped requestedPatient = null)
        {
            int queueIndex = queue.FindIndex(index => occupants[index].IsAlive &&
                (requestedPatient == null || occupants[index].Actor == requestedPatient));
            if (queueIndex < 0)
            {
                patient = null;
                approach = null;
                return false;
            }

            int placeIndex = queue[queueIndex];
            patient = occupants[placeIndex].Release();
            approach = placeApproaches[placeIndex];
            queue.RemoveAt(queueIndex);
            occupants.Remove(placeIndex);
            return true;
        }

        internal void Populate()
        {
            Game.LogTrivial("[Lumen Santé] Espera " + path.Routes.Reception.Name + ": " +
                Seats.Length + " assentos, " + StandingPlaces.Length + " vagas em pé.");
            if (PlaceCount == 0) return;
            if (configuredHospital)
            {
                // In configured MLOs, have every patient enter through the calibrated route.
                populationTarget = PlaceCount;
                ScheduleArrival();
                return;
            }

            populationTarget = Math.Min(PlaceCount, random.Next(MinimumOccupants, MaximumOccupants + 1));
            int count = Math.Min(PlaceCount, random.Next(3, 5));
            for (int index = 0; index < count; index++)
            {
                OccupyPlace(PickFreePlace(random));
            }

            ScheduleArrival();
        }

        internal void Update(bool canStartArrival)
        {
            if (PlaceCount == 0) return;
            try
            {
                if (arrivingPatient == null)
                {
                    if (canStartArrival && GameClock.NowMilliseconds >= nextArrival &&
                        occupants.Values.Count(actor => actor.IsAlive) < populationTarget)
                    {
                        Point spawn = path.Routes.PatientSpawn;
                        Ped created = PatientAppearance.Create(random, spawn.Position, spawn.Heading);
                        if (created == null || !created.Exists()) throw new InvalidOperationException("Paciente indisponível.");
                        if (!TryStartArrival(created, false))
                        {
                            created.Delete();
                            throw new InvalidOperationException("Sem rota para uma vaga livre na recepção.");
                        }
                        Game.LogTrivial("[Lumen Santé] Paciente chegando à recepção " + path.Routes.Reception.Name + ".");
                    }
                    return;
                }

                if (!arrivingPatient.Exists() || !arrivingPatient.IsAlive)
                {
                    DiscardArrival();
                    return;
                }

                if (walker.IsWalking)
                {
                    if (walker.Update(arrivingPatient))
                    {
                        PlaceArrivingPatient();
                    }
                    return;
                }

            }
            catch (Exception error)
            {
                DiscardArrival();
                Game.LogTrivial("[Lumen Santé] Falha na chegada de um paciente da sala de espera: " + error.Message);
            }
        }

        private void PlaceArrivingPatient()
        {
            Ped patient = arrivingPatient;
            OccupyPlace(arrivalPlaceIndex, patient);
            arrivingPatient = null;
            ScheduleArrival();
            if (IsWaiting(patient)) PatientReady?.Invoke(patient);
        }

        private void OccupyPlace(int placeIndex, Ped pedestrian = null)
        {
            if (occupants.TryGetValue(placeIndex, out HospitalReceptionist previousOccupant))
            {
                previousOccupant.Clear();
                occupants.Remove(placeIndex);
                queue.Remove(placeIndex);
            }

            bool standing = IsStandingPlace(placeIndex);
            var pose = standing ? ReceptionStandingIdle : SeatedPoses[random.Next(SeatedPoses.Length)];
            var occupant = new HospitalReceptionist(pose.Dictionary, pose.Clip);
            var place = PlaceAt(placeIndex);
            try
            {
                HospitalReceptionist.LoadAnimation(pose.Dictionary);
                pedestrian = pedestrian ?? PatientAppearance.Create(random, place.Position, place.Heading);
                if (standing)
                {
                    occupant.CreateStanding(pedestrian);
                    HospitalReceptionist.PlaceAt(pedestrian, place.Position, place.Heading, pose.Dictionary, pose.Clip);
                }
                else occupant.Seat(pedestrian, place.Position, place.Heading);
                occupants[placeIndex] = occupant;
                if (pedestrian == arrivingPatient && priorityArrival) queue.Insert(0, placeIndex);
                else queue.Add(placeIndex);
            }
            catch (Exception error)
            {
                if (pedestrian != null && pedestrian.Exists())
                {
                    pedestrian.Delete();
                }
                occupant.Clear();
                Game.LogTrivial("[Lumen Santé] Falha ao ocupar a posição de espera " +
                    (placeIndex + 1) + ": " + error.Message);
            }
        }

        internal void ScheduleArrival()
        {
            if (PlaceCount == 0) return;
            int minimumMinutes = configuredHospital ? 1 : 12;
            int maximumMinutes = configuredHospital ? 3 : 26;
            nextArrival = GameClock.NowMilliseconds + GameClock.Minutes(random.Next(minimumMinutes, maximumMinutes));
        }

        private void DiscardArrival()
        {
            walker.Clear();
            if (arrivingPatient != null && arrivingPatient.Exists())
            {
                arrivingPatient.Delete();
            }
            arrivingPatient = null;
            ScheduleArrival();
        }

        internal void Clear()
        {
            DiscardArrival();
            foreach (HospitalReceptionist occupant in occupants.Values)
            {
                occupant.Clear();
            }

            occupants.Clear();
            queue.Clear();
        }
    }
}
