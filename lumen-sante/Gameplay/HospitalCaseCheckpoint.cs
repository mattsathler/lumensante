using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;
using lumen_sante.Clinical;

namespace lumen_sante.Gameplay
{
    /// <summary>Versioned per-hospital clinical checkpoint. Contains no game handles or animations.</summary>
    internal static class HospitalCaseCheckpoint
    {
        internal const int CurrentVersion = 1;
        private const int MaximumBytes = 16 * 1024 * 1024;

        internal sealed class Data
        {
            public int Version { get; set; } = CurrentVersion;
            public string HospitalId { get; set; }
            public int LayoutVersion { get; set; }
            public long Generation { get; set; }
            public long SavedAtTicks { get; set; }
            public List<Case> Cases { get; set; } = new List<Case>();
        }

        internal sealed class Case
        {
            public ExamOrders.Snapshot Orders { get; set; }
            public int ModelHash { get; set; }
            public int[] Appearance { get; set; }
            public int Location { get; set; }
            public int DiagnosticRoomIndex { get; set; }
            public int InpatientRoomIndex { get; set; }
            public Guid AgendaOwner { get; set; }
            public Guid AppointmentId { get; set; }
            public bool OutsideHospital { get; set; }
            public bool AwaitingReturn { get; set; }
            public bool SpontaneousReturn { get; set; }
            public long ReturnAtTicks { get; set; }
            public long NextEscortAtTicks { get; set; }
            public long NextNurseAtTicks { get; set; }
            public long NextRestoreAtTicks { get; set; }
            public long NextBedPoseAtTicks { get; set; }
            public bool Deceased { get; set; }
            public bool CoronersCalled { get; set; }
            public long CoronerPickupAtTicks { get; set; }
            public bool SeverityClockRunning { get; set; }
            public int Risk { get; set; }
            public long NextSeverityTicks { get; set; }
            public long NextVitalsTicks { get; set; }
            public long ProcessedThroughTicks { get; set; }
            public long RandomState { get; set; }
            public long ClinicalRandomState { get; set; }
            public bool HasConsulted { get; set; }
            public bool ConsultationRequestedByPlayer { get; set; }
            public bool TransferRequestedByPlayer { get; set; }
            public bool AwaitingBed { get; set; }
            public bool AwaitingExamResults { get; set; }
            public long WorkerDueAtTicks { get; set; }
            public long LastWorkerVisitTicks { get; set; }

            internal HospitalCaseEvolution.State ToEvolutionState() => new HospitalCaseEvolution.State
            {
                Orders = Orders, Risk = Risk, Deceased = Deceased, NextSeverityTicks = NextSeverityTicks,
                NextVitalsTicks = NextVitalsTicks, ProcessedThroughTicks = ProcessedThroughTicks,
                RandomState = RandomState
            };

            internal void ApplyEvolutionState(HospitalCaseEvolution.State state)
            {
                if (state == null) throw new ArgumentNullException(nameof(state));
                Orders = state.Orders;
                Risk = state.Risk;
                Deceased = state.Deceased;
                NextSeverityTicks = state.NextSeverityTicks;
                NextVitalsTicks = state.NextVitalsTicks;
                ProcessedThroughTicks = state.ProcessedThroughTicks;
                RandomState = state.RandomState;
            }
        }

        internal static string PathFor(string installationRoot, string hospitalId)
        {
            if (string.IsNullOrWhiteSpace(installationRoot) || string.IsNullOrWhiteSpace(hospitalId) ||
                hospitalId.Any(character => !((character >= 'a' && character <= 'z') ||
                    (character >= '0' && character <= '9') || character == '-')))
                throw new ArgumentException("Caminho ou ID de hospital inválido.");
            return Path.Combine(installationRoot, "Hospitals", hospitalId, "cases.json");
        }

        internal static long GameClockToTicks(DateTime date, long deadline, long nowMilliseconds)
        {
            if (deadline <= 0 || date == default(DateTime)) return 0;
            long remaining = Math.Max(0, deadline - nowMilliseconds);
            long maxDelta = (DateTime.MaxValue.Ticks - date.Ticks) / TimeSpan.TicksPerMillisecond;
            return date.Ticks + Math.Min(remaining, maxDelta) * TimeSpan.TicksPerMillisecond;
        }

        internal static long TicksToGameClock(DateTime date, long deadlineTicks, long nowMilliseconds)
        {
            if (deadlineTicks <= 0 || date == default(DateTime)) return 0;
            long remainingTicks = Math.Max(0, deadlineTicks - date.Ticks);
            long remainingMilliseconds = remainingTicks / TimeSpan.TicksPerMillisecond;
            return nowMilliseconds > long.MaxValue - remainingMilliseconds ? long.MaxValue : nowMilliseconds + remainingMilliseconds;
        }

        internal static Data Load(string path, string hospitalId, int layoutVersion, Action<string> log)
        {
            try
            {
                if (!PathMatchesHospital(path, hospitalId)) throw new InvalidDataException("Caminho do checkpoint não corresponde à unidade.");
                if (!File.Exists(path)) return new Data { HospitalId = hospitalId, LayoutVersion = layoutVersion };
                var info = new FileInfo(path);
                if (info.Length <= 0 || info.Length > MaximumBytes) throw new InvalidDataException("Tamanho de checkpoint inválido.");
                var serializer = new JavaScriptSerializer { MaxJsonLength = MaximumBytes };
                Data data = serializer.Deserialize<Data>(File.ReadAllText(path, Encoding.UTF8));
                if (!Valid(data, hospitalId, layoutVersion)) throw new InvalidDataException("Formato, hospital, versão ou casos inválidos.");
                return data;
            }
            catch (Exception error) when (StorageError(error))
            {
                log?.Invoke("Checkpoint clínico preservado, mas indisponível: " + error.Message);
                throw;
            }
        }

        internal static bool Save(string path, Data data, Action<string> log)
        {
            if (!Valid(data, data?.HospitalId, data?.LayoutVersion ?? 0) || !PathMatchesHospital(path, data?.HospitalId))
            {
                log?.Invoke("Checkpoint clínico não gravado: validação de dados falhou.");
                return false;
            }
            string temporary = path + ".tmp";
            try
            {
                string directory = Path.GetDirectoryName(path);
                Directory.CreateDirectory(directory);
                var serializer = new JavaScriptSerializer { MaxJsonLength = MaximumBytes };
                string payload = serializer.Serialize(data);
                if (Encoding.UTF8.GetByteCount(payload) > MaximumBytes) throw new InvalidDataException("Checkpoint excede o limite de tamanho.");
                File.WriteAllText(temporary, payload, new UTF8Encoding(false));
                if (File.Exists(path)) File.Replace(temporary, path, path + ".bak");
                else File.Move(temporary, path);
                return true;
            }
            catch (Exception error) when (StorageError(error))
            {
                log?.Invoke("Falha ao gravar checkpoint clínico; estado anterior preservado: " + error.Message);
                return false;
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }

        internal static bool Valid(Data data, string hospitalId, int layoutVersion)
        {
            if (data == null || data.Version != CurrentVersion || data.HospitalId != hospitalId ||
                data.LayoutVersion != layoutVersion || data.Generation < 0 || data.SavedAtTicks < 0 ||
                data.SavedAtTicks > DateTime.MaxValue.Ticks || data.Cases == null || data.Cases.Count > 1000 ||
                (data.Cases.Count > 0 && data.SavedAtTicks == 0))
                return false;
            var ids = new HashSet<Guid>();
            foreach (Case item in data.Cases)
            {
                if (item?.Orders == null || !item.Orders.IsValid() || !ids.Add(item.Orders.Id) ||
                    item.Appearance == null || item.Appearance.Length != 52 || item.Appearance.Any(value => value < -1 || value > 1000) ||
                    item.Location < 0 || item.Location > 6 || item.DiagnosticRoomIndex < 0 ||
                    item.InpatientRoomIndex < -1 || item.Risk < 0 || item.Risk > 20 ||
                    item.ProcessedThroughTicks < 0 || item.ProcessedThroughTicks > DateTime.MaxValue.Ticks ||
                    item.NextSeverityTicks < 0 || item.NextSeverityTicks > DateTime.MaxValue.Ticks ||
                    item.NextVitalsTicks < 0 || item.NextVitalsTicks > DateTime.MaxValue.Ticks || item.RandomState == 0 ||
                    item.ClinicalRandomState == 0 ||
                    item.ReturnAtTicks < 0 || item.ReturnAtTicks > DateTime.MaxValue.Ticks ||
                    item.CoronerPickupAtTicks < 0 || item.CoronerPickupAtTicks > DateTime.MaxValue.Ticks ||
                    item.NextEscortAtTicks < 0 || item.NextEscortAtTicks > DateTime.MaxValue.Ticks ||
                    item.NextNurseAtTicks < 0 || item.NextNurseAtTicks > DateTime.MaxValue.Ticks ||
                    item.NextRestoreAtTicks < 0 || item.NextRestoreAtTicks > DateTime.MaxValue.Ticks ||
                    item.NextBedPoseAtTicks < 0 || item.NextBedPoseAtTicks > DateTime.MaxValue.Ticks ||
                    item.WorkerDueAtTicks < 0 || item.WorkerDueAtTicks > DateTime.MaxValue.Ticks ||
                    item.LastWorkerVisitTicks < 0 || item.LastWorkerVisitTicks > DateTime.MaxValue.Ticks)
                    return false;
            }
            return true;
        }

        private static bool StorageError(Exception error) => error is IOException || error is InvalidDataException ||
            error is UnauthorizedAccessException || error is ArgumentException || error is InvalidOperationException ||
            error is FormatException;

        private static bool PathMatchesHospital(string path, string hospitalId)
        {
            if (string.IsNullOrWhiteSpace(path) || string.IsNullOrWhiteSpace(hospitalId)) return false;
            try
            {
                string full = Path.GetFullPath(path);
                DirectoryInfo hospital = new DirectoryInfo(Path.GetDirectoryName(full));
                DirectoryInfo hospitals = hospital.Parent;
                return string.Equals(Path.GetFileName(full), "cases.json", StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(hospital.Name, hospitalId, StringComparison.OrdinalIgnoreCase) &&
                    hospitals != null && string.Equals(hospitals.Name, "Hospitals", StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception error) when (error is ArgumentException || error is IOException || error is NotSupportedException)
            { return false; }
        }
    }
}
