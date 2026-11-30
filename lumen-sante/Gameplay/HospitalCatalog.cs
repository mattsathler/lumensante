using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace lumen_sante.Gameplay
{
    /// <summary>Editable hospital metadata. Definitions are copied once and never overwrite player edits.</summary>
    internal sealed class HospitalCatalog
    {
        internal sealed class Definition
        {
            public int Version { get; set; } = 1;
            public int LayoutRevision { get; set; } = 1;
            public string Id { get; set; }
            public string Name { get; set; }
            public bool Enabled { get; set; }
            public string Layout { get; set; }
            public string[] RequiredInteriors { get; set; } = new string[0];
            public string[] Capabilities { get; set; } = new string[0];
            public Dictionary<string, PointDefinition> Points { get; set; } = new Dictionary<string, PointDefinition>();
            public Dictionary<string, string[]> Routes { get; set; } = new Dictionary<string, string[]>();
            public List<DiagnosticRoomDefinition> DiagnosticRooms { get; set; } = new List<DiagnosticRoomDefinition>();
            public List<InpatientRoomDefinition> InpatientRooms { get; set; } = new List<InpatientRoomDefinition>();
            public List<AnchorGroupDefinition> AnchorGroups { get; set; } = new List<AnchorGroupDefinition>();
            public string DisabledReason { get; set; }
        }

        internal sealed class AnchorGroupDefinition
        {
            public string Id { get; set; }
            public string Name { get; set; }
            public string Kind { get; set; }
            public bool AllowProfessionals { get; set; }
            public bool AllowGeneral { get; set; }
            public Dictionary<string, string> Anchors { get; set; } = new Dictionary<string, string>();
        }

        internal sealed class DiagnosticRoomDefinition
        {
            public string Id { get; set; }
            public string Name { get; set; }
            public string DoctorSeat { get; set; }
            public float DoctorHeading { get; set; }
            public string DoctorInteraction { get; set; }
            public string PatientSeat { get; set; }
            public float PatientHeading { get; set; }
            public string Table { get; set; }
            public float TableHeading { get; set; }
            public string TableExit { get; set; }
            public string Route { get; set; }
        }

        internal sealed class InpatientRoomDefinition
        {
            public string Id { get; set; }
            public string Name { get; set; }
            public string Bed { get; set; }
            public float Heading { get; set; }
            public string InteractionPoint { get; set; }
            public string Unit { get; set; }
        }

        internal sealed class PointDefinition
        {
            public string Name { get; set; }
            public float X { get; set; }
            public float Y { get; set; }
            public float Z { get; set; }
            public float Heading { get; set; }
            public bool IsDoor { get; set; }
            public bool IsCurve { get; set; }
            public float? PassingDistance { get; set; }
            public float? SeatedAnchorX { get; set; }
            public float? SeatedAnchorY { get; set; }
            public float? SeatedAnchorZ { get; set; }
        }

        private const int MaximumBytes = 1024 * 1024;
        private static readonly Regex SafeId = new Regex("^[a-z0-9][a-z0-9-]{0,63}$", RegexOptions.CultureInvariant);
        private static readonly Regex SafePointKey = new Regex("^[A-Za-z0-9][A-Za-z0-9_.-]{0,95}$", RegexOptions.CultureInvariant);
        private readonly Dictionary<string, Definition> definitions;
        internal IReadOnlyList<string> Diagnostics { get; }
        internal IReadOnlyList<Definition> Items => definitions.Values.OrderBy(item => item.Id, StringComparer.Ordinal).ToArray();
        internal Definition Central => Get("central-los-santos");

        private HospitalCatalog(Dictionary<string, Definition> values, List<string> diagnostics)
        {
            definitions = values;
            Diagnostics = diagnostics;
        }

        internal Definition Get(string id)
        {
            Definition value;
            return id != null && definitions.TryGetValue(id, out value) ? value : null;
        }

        internal static string IdFromName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Nome do hospital vazio.", nameof(name));
            string normalized = name.Normalize(NormalizationForm.FormD);
            var builder = new StringBuilder();
            bool separator = false;
            foreach (char character in normalized)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(character) == UnicodeCategory.NonSpacingMark) continue;
                char value = char.ToLowerInvariant(character);
                bool allowed = value >= 'a' && value <= 'z' || value >= '0' && value <= '9';
                if (allowed)
                {
                    if (separator && builder.Length > 0) builder.Append('-');
                    builder.Append(value);
                    separator = false;
                }
                else separator = true;
            }
            string id = builder.ToString().Trim('-');
            if (!SafeId.IsMatch(id)) throw new ArgumentException("O nome não pode ser convertido em um ID seguro; use letras e números.", nameof(name));
            return id;
        }

        internal bool CanStart(string id, out string reason)
        {
            Definition definition = Get(id);
            if (definition == null) { reason = "Hospital não cadastrado."; return false; }
            if (!definition.Enabled) { reason = definition.DisabledReason ?? "Unidade desabilitada na configuração."; return false; }
            if (definition.Layout != "central-legacy-v1")
            {
                if (definition.Layout != "configured-v1")
                { reason = "Layout configurável inválido."; return false; }
            }
            reason = null;
            return true;
        }

        internal static HospitalCatalog Load(string installationRoot, Action<string> log)
        {
            string folder = Path.Combine(installationRoot, "Hospitals", "Definitions");
            var diagnostics = new List<string>();
            var values = new Dictionary<string, Definition>(StringComparer.Ordinal);
            try
            {
                Directory.CreateDirectory(folder);
                foreach (string resource in new[] { "lumen_sante.Data.Hospital.central-los-santos.json", "lumen_sante.Data.Hospital.st-fiacre.json" })
                {
                    string file = Path.Combine(folder, resource.Substring("lumen_sante.Data.Hospital.".Length));
                    if (File.Exists(file)) continue;
                    using (Stream stream = typeof(HospitalCatalog).Assembly.GetManifestResourceStream(resource))
                    {
                        if (stream == null) { diagnostics.Add("Definição padrão ausente: " + resource); continue; }
                        using (var output = new FileStream(file, FileMode.CreateNew, FileAccess.Write, FileShare.None)) stream.CopyTo(output);
                    }
                }
                foreach (string file in Directory.GetFiles(folder, "*.json", SearchOption.TopDirectoryOnly))
                {
                    string name = Path.GetFileName(file);
                    try
                    {
                        var info = new FileInfo(file);
                        if (info.Length <= 0 || info.Length > MaximumBytes) throw new InvalidDataException("Tamanho inválido.");
                        var serializer = new JavaScriptSerializer { MaxJsonLength = MaximumBytes };
                        Definition definition = serializer.Deserialize<Definition>(File.ReadAllText(file, Encoding.UTF8));
                        string error;
                        if (!Valid(definition, out error)) throw new InvalidDataException(error);
                        if (!StringComparer.Ordinal.Equals(name, definition.Id + ".json")) throw new InvalidDataException("Nome do arquivo deve corresponder ao ID.");
                        if (values.ContainsKey(definition.Id)) throw new InvalidDataException("ID duplicado no catálogo.");
                        values.Add(definition.Id, definition);
                    }
                    catch (Exception error) when (error is IOException || error is InvalidDataException || error is UnauthorizedAccessException || error is ArgumentException || error is InvalidOperationException || error is FormatException)
                    {
                        diagnostics.Add(name + ": " + error.Message);
                    }
                }
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is ArgumentException)
            {
                diagnostics.Add("Não foi possível carregar definições de hospitais: " + error.Message);
            }
            if (!values.ContainsKey("central-los-santos")) diagnostics.Add("Central Los Santos Medical Center indisponível: configuração ausente ou inválida.");
            var catalog = new HospitalCatalog(values, diagnostics);
            foreach (string message in diagnostics) log?.Invoke(message);
            return catalog;
        }

        internal static bool Valid(Definition value, out string error)
        {
            error = null;
            if (value != null && value.AnchorGroups == null) value.AnchorGroups = new List<AnchorGroupDefinition>();
            if (value == null || value.Version != 1 || value.LayoutRevision < 1 || string.IsNullOrWhiteSpace(value.Id) || !SafeId.IsMatch(value.Id) ||
                string.IsNullOrWhiteSpace(value.Name) || value.Name.Length > 100 || string.IsNullOrWhiteSpace(value.Layout) ||
                value.RequiredInteriors == null || value.Capabilities == null || value.Points == null || value.Routes == null ||
                value.DiagnosticRooms == null || value.InpatientRooms == null)
            { error = "Campos obrigatórios ou versão inválidos."; return false; }
            if (value.RequiredInteriors.Any(item => string.IsNullOrWhiteSpace(item)) ||
                value.Capabilities.Any(item => string.IsNullOrWhiteSpace(item)) ||
                value.Capabilities.Distinct(StringComparer.Ordinal).Count() != value.Capabilities.Length)
            { error = "Interiores ou capacidades inválidos/duplicados."; return false; }
            if (value.AnchorGroups.Any(group => group == null ||
                string.IsNullOrWhiteSpace(group.Id) || !SafeId.IsMatch(group.Id) || string.IsNullOrWhiteSpace(group.Name) ||
                group.Name.Length > 100 || !ExpectedAnchorRoles(group.Kind).Any() || group.Anchors == null ||
                group.Anchors.Count != ExpectedAnchorRoles(group.Kind).Length ||
                ExpectedAnchorRoles(group.Kind).Any(role => !group.Anchors.ContainsKey(role)) ||
                group.Anchors.Any(anchor => !ExpectedAnchorRoles(group.Kind).Contains(anchor.Key, StringComparer.Ordinal) ||
                    string.IsNullOrWhiteSpace(anchor.Value) || !SafePointKey.IsMatch(anchor.Value))) ||
                value.AnchorGroups.Select(group => group.Id).Distinct(StringComparer.Ordinal).Count() != value.AnchorGroups.Count ||
                value.AnchorGroups.SelectMany(group => group.Anchors.Values).Distinct(StringComparer.Ordinal).Count() !=
                    value.AnchorGroups.Sum(group => group.Anchors.Count))
            { error = "Grupo de anchors inválido ou duplicado."; return false; }
            if (value.Enabled && value.Layout == "central-legacy-v1" &&
                new[] { "duty", "reception", "patientSpawn" }.Any(key => !value.Points.ContainsKey(key)))
            { error = "Unidade habilitada sem ponto de plantão, recepção ou entrada externa."; return false; }
            if (value.Layout == "central-legacy-v1" && value.Id != "central-los-santos")
            { error = "Layout legado do Central não pode ser atribuído a outro hospital."; return false; }
            if (value.Routes.Any(route => string.IsNullOrWhiteSpace(route.Key) || route.Value == null ||
                route.Value.Length == 0 || route.Value.Any(point => !value.Points.ContainsKey(point))))
            { error = "Rota sem pontos válidos."; return false; }
            if (value.Layout == "configured-v1")
            {
                if (value.DiagnosticRooms.Any(room => room == null || string.IsNullOrWhiteSpace(room.Id) ||
                    string.IsNullOrWhiteSpace(room.Name) || !value.Points.ContainsKey(room.DoctorSeat) ||
                    !value.Points.ContainsKey(room.DoctorInteraction) || !value.Points.ContainsKey(room.PatientSeat) ||
                    !value.Points.ContainsKey(room.Table) || !value.Points.ContainsKey(room.TableExit) ||
                    !value.Routes.ContainsKey(room.Route) || !ValidHeading(room.DoctorHeading) ||
                    !ValidHeading(room.PatientHeading) || !ValidHeading(room.TableHeading)) ||
                    value.DiagnosticRooms.Select(room => room.Id).Distinct(StringComparer.Ordinal).Count() != value.DiagnosticRooms.Count)
                { error = "Consultório inválido ou com referência inexistente."; return false; }
                if (value.InpatientRooms.Any(room => room == null || string.IsNullOrWhiteSpace(room.Id) ||
                    string.IsNullOrWhiteSpace(room.Name) || !value.Points.ContainsKey(room.Bed) ||
                    !value.Points.ContainsKey(room.InteractionPoint) || !ValidHeading(room.Heading) ||
                    (room.Unit != "room" && room.Unit != "ward")) ||
                    value.InpatientRooms.Select(room => room.Id).Distinct(StringComparer.Ordinal).Count() != value.InpatientRooms.Count)
                { error = "Leito inválido ou com referência inexistente."; return false; }
            }
            foreach (var point in value.Points)
            {
                if (string.IsNullOrWhiteSpace(point.Key) || point.Value == null ||
                    float.IsNaN(point.Value.X) || float.IsInfinity(point.Value.X) ||
                    float.IsNaN(point.Value.Y) || float.IsInfinity(point.Value.Y) ||
                    float.IsNaN(point.Value.Z) || float.IsInfinity(point.Value.Z) ||
                    float.IsNaN(point.Value.Heading) || float.IsInfinity(point.Value.Heading) ||
                    Math.Abs(point.Value.X) > 10000 || Math.Abs(point.Value.Y) > 10000 || Math.Abs(point.Value.Z) > 2000 ||
                    point.Value.Heading < 0 || point.Value.Heading >= 360)
                { error = "Ponto inválido: " + point.Key; return false; }
                if (point.Value.PassingDistance.HasValue && (float.IsNaN(point.Value.PassingDistance.Value) ||
                    float.IsInfinity(point.Value.PassingDistance.Value) || point.Value.PassingDistance.Value <= 0 || point.Value.PassingDistance.Value > 10))
                { error = "Distância de passagem inválida: " + point.Key; return false; }
                bool anySeatCoordinate = point.Value.SeatedAnchorX.HasValue || point.Value.SeatedAnchorY.HasValue || point.Value.SeatedAnchorZ.HasValue;
                bool allSeatCoordinates = point.Value.SeatedAnchorX.HasValue && point.Value.SeatedAnchorY.HasValue && point.Value.SeatedAnchorZ.HasValue;
                if (anySeatCoordinate != allSeatCoordinates || (allSeatCoordinates &&
                    (float.IsNaN(point.Value.SeatedAnchorX.Value) || float.IsInfinity(point.Value.SeatedAnchorX.Value) ||
                     float.IsNaN(point.Value.SeatedAnchorY.Value) || float.IsInfinity(point.Value.SeatedAnchorY.Value) ||
                     float.IsNaN(point.Value.SeatedAnchorZ.Value) || float.IsInfinity(point.Value.SeatedAnchorZ.Value))))
                { error = "Âncora de assento inválida: " + point.Key; return false; }
            }
            foreach (var route in value.Routes)
            {
                if (route.Value == null) { error = "Rota sem pontos válidos: " + route.Key; return false; }
            }
            return true;
        }

        private static bool ValidHeading(float value) => !float.IsNaN(value) && !float.IsInfinity(value) && value >= 0 && value < 360;

        internal static string[] ExpectedAnchorRoles(string kind)
        {
            switch (kind)
            {
                case "idle": return new[] { "idle" };
                case "hospital-entry": return new[] { "outside", "inside" };
                case "waiting": return new[] { "seat" };
                case "reception-standing":
                case "receptionStanding": return new[] { "idle" }; // Legacy spelling accepted for definitions saved during preview builds.
                case "diagnostic": return new[] { "medicalComputer", "patientChair", "bed" };
                case "mri": return new[] { "bed", "staffChair" };
                case "xray": return new[] { "bed", "staffChair" };
                case "laboratory": return new[] { "analysisTable" };
                case "ward": return new[] { "bed" };
                case "room": return new[] { "bed" };
                default: return new string[0];
            }
        }
    }
}
