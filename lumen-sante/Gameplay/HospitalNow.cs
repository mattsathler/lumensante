using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace lumen_sante.Gameplay
{
    // Read-only projections: no game handles, RNG, reservations or simulation updates.
    internal static class HospitalNow
    {
        internal sealed class Activity
        {
            public string StaffId { get; set; }
            public string Description { get; set; }
            public string Place { get; set; }
            public bool Destination { get; set; }
        }

        internal sealed class Observation
        {
            public string Id { get; set; }
            public string Name { get; set; }
            public string Role { get; set; }
            public bool Alive { get; set; }
            public bool Present { get; set; }
            public bool Entering { get; set; }
            public bool Leaving { get; set; }
            public bool Retiring { get; set; }
            public bool Available { get; set; }
            public bool Reserved { get; set; }
            public string Description { get; set; }
            public string Place { get; set; }
            public bool Destination { get; set; }
        }

        internal sealed class Turn
        {
            public DateTime Start { get; set; }
            public DateTime End { get; set; }
            // 0=current, 1=anticipated arrival, 2=ended.
            public int Kind { get; set; }
        }

        internal sealed class Row
        {
            public string Id { get; set; }
            public string Name { get; set; }
            public string Role { get; set; }
            public string RoleLabel { get; set; }
            public string Start { get; set; }
            public string End { get; set; }
            public string Remaining { get; set; }
            public string TurnStatus { get; set; }
            public string EndSort { get; set; }
            public int RemainingMinutes { get; set; }
            public int Situation { get; set; }
            public string SituationLabel { get; set; }
            public string Description { get; set; }
            public string Place { get; set; }
            public string Area { get; set; }
            public bool Destination { get; set; }
            public bool Present { get; set; }
            public bool Busy { get; set; }
            public bool Available { get; set; }
            public bool Scheduled { get; set; }
        }

        internal sealed class Snapshot
        {
            public Row[] Rows { get; set; }
            public bool ClockAvailable { get; set; }
            public bool RosterAvailable { get; set; }
            public int Present => Rows.Count(row => row.Present);
            public int Busy => Rows.Count(row => row.Busy);
            public int Available => Rows.Count(row => row.Available);
            public string UpdatedAt { get; set; }
        }

        internal static Turn ResolveTurn(StaffRoster.Member member, DateTime now, bool includeAdjacent)
            => ResolveOccurrence(member, now, includeAdjacent, true);

        // Only named locations already supplied by the simulation establish an area.
        // Emergency is reserved for a future operational location.
        internal static string AreaForPlace(string place)
        {
            if (string.IsNullOrEmpty(place)) return "unknown";
            if (place.StartsWith("Quarto ", StringComparison.OrdinalIgnoreCase) ||
                place.StartsWith("Enfermaria ", StringComparison.OrdinalIgnoreCase)) return "ward";
            if (place.StartsWith("Sala Diagnóstico", StringComparison.OrdinalIgnoreCase) ||
                place.StartsWith("Corredor Diagnóstico", StringComparison.OrdinalIgnoreCase) ||
                place.StartsWith("Posto de exame", StringComparison.OrdinalIgnoreCase) ||
                place.StartsWith("Acesso aos diagnósticos", StringComparison.OrdinalIgnoreCase) ||
                place.StartsWith("Centro da sala de MRI", StringComparison.OrdinalIgnoreCase) ||
                place.StartsWith("Centro da sala de Raio X", StringComparison.OrdinalIgnoreCase) ||
                place.StartsWith("Sala do funcionário da MRI", StringComparison.OrdinalIgnoreCase) ||
                place.StartsWith("Sala do funcionário do Raio X", StringComparison.OrdinalIgnoreCase)) return "clinic";
            if (place.IndexOf("recepção", StringComparison.OrdinalIgnoreCase) >= 0) return "support";
            return "unknown";
        }

        private static Turn ResolveOccurrence(StaffRoster.Member member, DateTime now, bool includeAdjacent, bool allowAnticipation)
        {
            if (member?.Schedule == null || now == default(DateTime)) return null;
            const long week = TimeSpan.TicksPerDay * 7;
            var turns = new List<Turn>();
            foreach (StaffRoster.Interval interval in member.Schedule.Where(item => item != null))
            {
                if (interval.StartMinute < 0 || interval.StartMinute >= 10080 ||
                    interval.DurationMinutes <= 0 || interval.DurationMinutes > 10080) continue;
                long offset = interval.StartMinute * TimeSpan.TicksPerMinute;
                long elapsed = ((now.Ticks - offset) % week + week) % week;
                long start = now.Ticks - elapsed;
                long duration = interval.DurationMinutes * TimeSpan.TicksPerMinute;
                if (start >= 0 && start <= DateTime.MaxValue.Ticks - duration)
                    turns.Add(new Turn { Start = new DateTime(start), End = new DateTime(start + duration),
                        Kind = now.Ticks < start + duration ? 0 : 2 });
                long next = start + week;
                if (next >= 0 && next <= DateTime.MaxValue.Ticks - duration)
                    turns.Add(new Turn { Start = new DateTime(next), End = new DateTime(next + duration), Kind = 1 });
            }
            Turn current = turns.Where(turn => turn.Kind == 0).OrderByDescending(turn => turn.Start).FirstOrDefault();
            if (current != null || !includeAdjacent) return current;
            Turn anticipated = turns.Where(turn => turn.Kind == 1 && turn.Start.Ticks - now.Ticks <= TimeSpan.TicksPerMinute * 10)
                .OrderBy(turn => turn.Start).FirstOrDefault();
            return (allowAnticipation ? anticipated : null) ?? turns.Where(turn => turn.Kind == 2).OrderByDescending(turn => turn.End).FirstOrDefault();
        }

        internal static Snapshot Capture(StaffRoster.Data roster, DateTime now,
            IEnumerable<Observation> observations, IEnumerable<Activity> activities)
        {
            var live = (observations ?? Enumerable.Empty<Observation>()).Where(item => item != null && item.Alive && !string.IsNullOrEmpty(item.Id))
                .GroupBy(item => item.Id, StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
            // Callers provide activities in authority order. A generic reservation is never an exam.
            var work = (activities ?? Enumerable.Empty<Activity>()).Where(item => item != null && !string.IsNullOrEmpty(item.StaffId))
                .GroupBy(item => item.StaffId, StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
            var people = new Dictionary<string, StaffRoster.Member>(StringComparer.Ordinal);
            foreach (StaffRoster.Member member in roster?.Staff ?? new List<StaffRoster.Member>())
                if (member != null && !string.IsNullOrEmpty(member.Id)) people["npc-staff:" + member.Id] = member;
            foreach (string id in live.Keys) if (!people.ContainsKey(id)) people.Add(id, null);
            var rows = new List<Row>();
            foreach (var person in people)
            {
                live.TryGetValue(person.Key, out Observation observed);
                Turn turn = ResolveOccurrence(person.Value, now, observed != null, observed?.Retiring != true && observed?.Leaving != true);
                if (observed == null && turn?.Kind != 0) continue;
                // Observation is ignored if the owner has already released its reservation.
                work.TryGetValue(person.Key, out Activity activity);
                if (observed?.Reserved != true) activity = null;
                bool present = observed?.Present == true && !observed.Entering && !observed.Leaving;
                bool busy = present && activity != null && observed?.Leaving != true;
                bool available = present && observed.Available && !busy && !observed.Reserved &&
                    !observed.Retiring && (turn == null || turn.Kind == 0);
                int situation = observed == null ? 0 : observed.Leaving ? 4 : observed.Entering ? 1 :
                    observed.Retiring || turn?.Kind == 2 ? 3 : 2;
                string role = person.Value?.Role ?? observed?.Role ?? "unknown";
                int minutes = turn == null ? -1 : (int)Math.Max(0, Math.Ceiling((turn.End - now).TotalMinutes));
                rows.Add(new Row
                {
                    Id = person.Key, Name = person.Value?.Name ?? observed?.Name ?? "Funcionário",
                    Role = role, RoleLabel = role == "doctor" ? "Médico" : role == "nurse" ? "Enfermagem" : role == "surgeon" ? "Cirurgião" : role == "reception" ? "Recepção" : "Não informada",
                    Start = turn?.Start.ToString("dd/MM HH:mm", CultureInfo.InvariantCulture) ?? "Não informado",
                    End = turn?.End.ToString("dd/MM HH:mm", CultureInfo.InvariantCulture) ?? "Não informado",
                    RemainingMinutes = minutes,
                    EndSort = turn == null ? "" : (turn.End.Ticks / TimeSpan.TicksPerMinute).ToString(CultureInfo.InvariantCulture),
                    Remaining = turn == null ? "Horário indisponível" : turn.Kind == 2 ? "Plantão encerrado" :
                        turn.Kind == 1 ? "Inicia às " + turn.Start.ToString("HH:mm", CultureInfo.InvariantCulture) :
                        (minutes / 60).ToString("00") + "h" + (minutes % 60).ToString("00"),
                    TurnStatus = turn == null ? "Sem escala disponível" : turn.Kind == 0 ? "Em plantão" : turn.Kind == 1 ? "Chegada antecipada" : "Plantão encerrado",
                    Situation = situation,
                    SituationLabel = situation == 0 ? "Escalado · presença não confirmada" : situation == 1 ? "Em chegada" :
                        situation == 4 ? "Saindo" : situation == 3 ? "Finalizando plantão" : "Presente",
                    Description = activity?.Description ?? (observed?.Reserved == true ? "Atividade não informada" : observed?.Description) ?? "Atividade não informada",
                    Place = activity?.Place ?? observed?.Place ?? "Não informado",
                    Area = AreaForPlace(activity?.Place ?? observed?.Place),
                    Destination = activity?.Destination ?? observed?.Destination ?? false,
                    Present = present, Busy = busy, Available = available, Scheduled = turn?.Kind == 0
                });
            }
            return new Snapshot { Rows = rows.OrderBy(row => row.Name, StringComparer.CurrentCulture).ThenBy(row => row.Id, StringComparer.Ordinal).ToArray(),
                ClockAvailable = now != default(DateTime), RosterAvailable = roster != null,
                UpdatedAt = now == default(DateTime) ? "Relógio indisponível" : now.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture) };
        }
    }
}
