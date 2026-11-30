using System;
using System.Linq;
using lumen_sante.Clinical;

namespace lumen_sante.Gameplay
{
    // Pure, replayable clinical clock for cases whose hospital is not currently active.
    // Persisted dates are wall-clock DateTime ticks. Severity keeps its direct clock
    // interval; the separate pulse clock applies GameClock's 30x real-time conversion.
    internal static class HospitalCaseEvolution
    {
        // Severity intervals follow the existing case clock directly; only the pulse
        // cadence applies GameClock.FromRealMilliseconds' 30x conversion.
        private const long GameMillisecondsInDateTicks = TimeSpan.TicksPerMillisecond;
        private const long VitalsIntervalTicks = 4000L * 30L * TimeSpan.TicksPerMillisecond;
        private const int MaximumEventsPerAdvance = 4096;

        internal sealed class State
        {
            internal ExamOrders.Snapshot Orders { get; set; }
            internal int Risk { get; set; }
            internal bool Deceased { get; set; }
            internal long NextSeverityTicks { get; set; }
            internal long NextVitalsTicks { get; set; }
            internal long ProcessedThroughTicks { get; set; }
            internal long RandomState { get; set; }

            internal State Copy() => new State
            {
                Orders = CopyOrders(Orders), Risk = Risk, Deceased = Deceased,
                NextSeverityTicks = NextSeverityTicks, NextVitalsTicks = NextVitalsTicks,
                ProcessedThroughTicks = ProcessedThroughTicks, RandomState = RandomState
            };
        }

        internal static State Advance(State source, DateTime through, DiseaseDefinition disease)
        {
            Validate(source, through, disease);
            // Work only on detached state. Any exception leaves the caller's snapshot untouched.
            State next = source.Copy();
            long end = Math.Max(source.ProcessedThroughTicks, through.Ticks);
            bool pending = false;
            long lastEvent = source.ProcessedThroughTicks;
            if (!next.Deceased && next.Risk < disease.Stages.Count)
                Process(next, end, disease, out pending, out lastEvent);
            next.ProcessedThroughTicks = pending ? lastEvent : end;
            return next;
        }

        private static void Validate(State state, DateTime through, DiseaseDefinition disease)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            if (disease == null) throw new ArgumentNullException(nameof(disease));
            if (through == default(DateTime) || state.Orders == null || !state.Orders.IsValid())
                throw new ArgumentException("Estado clínico ou instante inválido.");
            if (state.Risk < 0 || state.Risk > disease.Stages.Count || state.ProcessedThroughTicks < 0 ||
                state.ProcessedThroughTicks > DateTime.MaxValue.Ticks || state.NextSeverityTicks < 0 ||
                state.NextSeverityTicks > DateTime.MaxValue.Ticks || state.NextVitalsTicks < 0 ||
                state.NextVitalsTicks > DateTime.MaxValue.Ticks || state.RandomState == 0)
                throw new ArgumentException("Relógios, risco ou estado aleatório inválido.");
            if (state.NextVitalsTicks > 0 && state.NextVitalsTicks <= state.ProcessedThroughTicks ||
                state.Risk > 0 && state.Risk < disease.Stages.Count && state.NextSeverityTicks > 0 &&
                state.NextSeverityTicks <= state.ProcessedThroughTicks)
                throw new ArgumentException("Há eventos clínicos anteriores ao watermark processado.");
            if ((state.Risk == disease.Stages.Count && !state.Deceased) || (state.Risk == 0) != state.Orders.Recovered)
                throw new ArgumentException("Risco, recuperação e óbito não correspondem.");
            bool exhaustedDateRange = state.ProcessedThroughTicks == DateTime.MaxValue.Ticks;
            if (!state.Deceased && ((!exhaustedDateRange && state.NextVitalsTicks == 0) ||
                state.Risk > 0 && state.Risk < disease.Stages.Count && !exhaustedDateRange && state.NextSeverityTicks == 0))
                throw new ArgumentException("O caso ativo precisa de próximos eventos clínicos agendados.");
            if (!string.Equals(state.Orders.Disease, disease.Id, StringComparison.Ordinal))
                throw new ArgumentException("A doença não corresponde ao caso.");
        }

        private static void Process(State state, long end, DiseaseDefinition disease, out bool pending, out long lastEvent)
        {
            pending = false;
            lastEvent = state.ProcessedThroughTicks;
            var clinical = new PatientClinicalState();
            ExamOrders.Snapshot orders = state.Orders;
            if (orders.Vitals != null)
                clinical.SetVitals((orders.Vitals.Pulse, orders.Vitals.Systolic, orders.Vitals.Diastolic,
                    orders.Vitals.RespiratoryRate, orders.Vitals.OxygenSaturation, orders.Vitals.Temperature));
            if (orders.Leukocytes.HasValue) clinical.SetLeukocytes(orders.Leukocytes.Value);
            clinical.SetNaturalRecoveryProgress(orders.NaturalRecoveryProgress);
            clinical.RestoreSymptoms(orders.Pain, orders.Nausea, orders.NasalCongestion);
            if (orders.Chemistry != null)
                foreach (var item in orders.Chemistry) clinical.SetChemistry(item.Id, item.Value);

            var random = CreateRandom(state.RandomState);
            int risk = state.Risk;
            int processedEvents = 0;
            while (!state.Deceased && processedEvents < MaximumEventsPerAdvance)
            {
                long severityAt = risk > 0 && risk < disease.Stages.Count ? state.NextSeverityTicks : 0;
                long vitalsAt = state.NextVitalsTicks;
                long eventAt = severityAt == 0 ? vitalsAt : vitalsAt == 0 ? severityAt : Math.Min(severityAt, vitalsAt);
                if (eventAt == 0 || eventAt > end) break;
                processedEvents++;
                lastEvent = eventAt;

                bool severityEvent = severityAt == eventAt;
                bool vitalsEvent = vitalsAt == eventAt || severityEvent;
                MedicationClass[] medication = orders.Medications
                    .Where(item => item.Expires > eventAt).Select(item => item.Class).ToArray();

                if (severityEvent)
                {
                    risk = clinical.AdvanceDisease(disease, risk,
                        string.Equals(orders.Treatment, disease.Id, StringComparison.Ordinal), medication, random);
                    if (risk == 0)
                    {
                        orders.Recovered = true;
                        state.NextSeverityTicks = 0;
                    }
                    else if (risk >= disease.Stages.Count)
                    {
                        risk = disease.Stages.Count;
                        state.Deceased = true;
                        state.NextSeverityTicks = 0;
                    }
                    else
                    {
                        int duration = random.Next(disease.MinimumStageDurationMilliseconds,
                            disease.MaximumStageDurationMilliseconds + 1);
                        state.NextSeverityTicks = NextEvent(eventAt, duration * GameMillisecondsInDateTicks);
                    }
                }

                if (vitalsEvent)
                {
                    if (clinical.HasVitals)
                    {
                        int stageIndex = Math.Max(0, Math.Min(disease.TerminalIndex, risk - 1));
                        DiseaseStage stage = disease.Stages[stageIndex];
                        clinical.SetVitals(orders.Recovered ? stage.AdvanceRecoveredVitals(clinical.Vitals) :
                            stage.AdvanceSupportedVitals(clinical.Vitals,
                                medication.Contains(MedicationClass.Antipyretic),
                                medication.Contains(MedicationClass.OxygenTherapy)));
                    }
                    int currentStage = Math.Max(0, Math.Min(disease.TerminalIndex, risk - 1));
                    clinical.AdvanceLeukocytes(disease, currentStage, orders.Recovered);
                    clinical.AdvanceChemistry(disease, currentStage, orders.Recovered);
                    clinical.AdvanceSymptoms(disease, currentStage, orders.Recovered, medication);
                    state.NextVitalsTicks = NextEvent(eventAt, VitalsIntervalTicks);
                }
                if (state.Deceased || eventAt == DateTime.MaxValue.Ticks)
                {
                    state.NextVitalsTicks = 0;
                    if (risk > 0 && risk < disease.Stages.Count) state.NextSeverityTicks = 0;
                    break;
                }
            }

            if (!state.Deceased && processedEvents == MaximumEventsPerAdvance)
            {
                long severityAt = risk > 0 && risk < disease.Stages.Count ? state.NextSeverityTicks : 0;
                long vitalsAt = state.NextVitalsTicks;
                long following = severityAt == 0 ? vitalsAt : vitalsAt == 0 ? severityAt : Math.Min(severityAt, vitalsAt);
                pending = following > 0 && following <= end;
            }

            state.Risk = risk;
            orders.Leukocytes = clinical.Leukocytes;
            orders.NaturalRecoveryProgress = clinical.NaturalRecoveryProgress;
            orders.Pain = clinical.PainIntensity;
            orders.Nausea = clinical.NauseaIntensity;
            orders.NasalCongestion = clinical.NasalCongestionIntensity;
            orders.Chemistry = clinical.Chemistry.Select(item => new ExamOrders.SavedParameter
                { Id = item.Key, Value = item.Value }).ToArray();
            if (clinical.HasVitals)
            {
                var vitals = clinical.Vitals;
                orders.Vitals = new ExamOrders.SavedVitals { Pulse = vitals.Pulse, Systolic = vitals.Systolic,
                    Diastolic = vitals.Diastolic, RespiratoryRate = vitals.RespiratoryRate,
                    OxygenSaturation = vitals.OxygenSaturation, Temperature = vitals.Temperature };
            }
            state.RandomState = RandomState(random);
        }

        private static long NextEvent(long value, long increment) =>
            value >= DateTime.MaxValue.Ticks - increment ? DateTime.MaxValue.Ticks : value + increment;

        internal static Random CreateRandom(long state) => new PersistedRandom(state);

        internal static long RandomState(Random random)
        {
            if (!(random is PersistedRandom persisted))
                throw new ArgumentException("O gerador não pertence a HospitalCaseEvolution.", nameof(random));
            return persisted.State;
        }

        private static ExamOrders.Snapshot CopyOrders(ExamOrders.Snapshot value)
        {
            if (value == null) return null;
            return new ExamOrders.Snapshot
            {
                Id = value.Id, Name = value.Name, Room = value.Room, Inpatient = value.Inpatient,
                Disease = value.Disease, Notes = value.Notes, Age = value.Age,
                Phone = value.Phone, BloodType = value.BloodType,
                PriorExams = value.PriorExams == null ? null : (string[])value.PriorExams.Clone(),
                PriorExamMonths = value.PriorExamMonths == null ? null : (int[])value.PriorExamMonths.Clone(),
                Visits = value.Visits, Recovered = value.Recovered, Discharged = value.Discharged,
                Protected = value.Protected, Conversation = value.Conversation, Revision = value.Revision,
                Treatment = value.Treatment, Diagnosis = value.Diagnosis,
                Symptoms = value.Symptoms?.Select(x => new ExamOrders.SavedAnswer { Stage = x.Stage, Question = x.Question, Text = x.Text }).ToArray(),
                Answers = value.Answers?.Select(x => new ExamOrders.SavedAnswer { Stage = x.Stage, Question = x.Question, Text = x.Text }).ToArray(),
                Care = value.Care?.Select(x => new ExamOrders.SavedCare { Revision = x.Revision, At = x.At, AuthorId = x.AuthorId,
                    AuthorName = x.AuthorName, Action = x.Action, Detail = x.Detail }).ToArray(),
                Exams = value.Exams?.Select(x => new ExamOrders.SavedExam { Id = x.Id, Stage = x.Stage, At = x.At,
                    Sequence = x.Sequence, Requester = x.Requester, Performer = x.Performer, Findings = x.Findings,
                    Measurements = x.Measurements?.Select(m => new ExamOrders.SavedMeasurement { Id = m.Id, Name = m.Name,
                        Unit = m.Unit, Minimum = m.Minimum, Maximum = m.Maximum, Decimals = m.Decimals, Value = m.Value }).ToArray() }).ToArray(),
                Orders = value.Orders?.Select(x => new ExamOrders.SavedExamOrder { Id = x.Id, Status = x.Status,
                    Stage = x.Stage, CompletedAtMilliseconds = x.CompletedAtMilliseconds, Sequence = x.Sequence,
                    RequestedByPlayer = x.RequestedByPlayer, RequestedBy = x.RequestedBy, PerformedBy = x.PerformedBy,
                    Findings = x.Findings, Measurements = x.Measurements?.Select(m => new ExamOrders.SavedMeasurement
                    { Id = m.Id, Name = m.Name, Unit = m.Unit, Minimum = m.Minimum, Maximum = m.Maximum,
                        Decimals = m.Decimals, Value = m.Value }).ToArray() }).ToArray(),
                Medications = value.Medications?.Select(x => new ExamOrders.SavedMedication { Class = x.Class, Expires = x.Expires }).ToArray(),
                Vitals = value.Vitals == null ? null : new ExamOrders.SavedVitals { Pulse = value.Vitals.Pulse,
                    Systolic = value.Vitals.Systolic, Diastolic = value.Vitals.Diastolic,
                    RespiratoryRate = value.Vitals.RespiratoryRate, OxygenSaturation = value.Vitals.OxygenSaturation,
                    Temperature = value.Vitals.Temperature },
                Leukocytes = value.Leukocytes, NaturalRecoveryProgress = value.NaturalRecoveryProgress,
                Pain = value.Pain, Nausea = value.Nausea, NasalCongestion = value.NasalCongestion,
                Chemistry = value.Chemistry?.Select(x => new ExamOrders.SavedParameter { Id = x.Id, Value = x.Value }).ToArray()
            };
        }

        // xorshift64* supplies a small deterministic stream whose complete state is serializable.
        private sealed class PersistedRandom : Random
        {
            internal long State { get; private set; }
            internal PersistedRandom(long state) { State = state; }
            private ulong NextBits()
            {
                ulong x = unchecked((ulong)State);
                x ^= x >> 12; x ^= x << 25; x ^= x >> 27;
                State = unchecked((long)x);
                return x * 2685821657736338717UL;
            }
            public override double NextDouble() => (NextBits() >> 11) * (1.0 / 9007199254740992.0);
            public override int Next() => Next(int.MaxValue);
            public override int Next(int maxValue)
            {
                if (maxValue < 0) throw new ArgumentOutOfRangeException(nameof(maxValue));
                return maxValue == 0 ? 0 : (int)(NextDouble() * maxValue);
            }
            public override int Next(int minValue, int maxValue)
            {
                if (minValue > maxValue) throw new ArgumentOutOfRangeException(nameof(minValue));
                long range = (long)maxValue - minValue;
                return (int)(minValue + (long)(NextDouble() * range));
            }
        }
    }
}
