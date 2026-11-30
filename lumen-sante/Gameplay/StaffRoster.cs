using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;
using static lumen_sante.Gameplay.DoctorProfiles;

namespace lumen_sante.Gameplay
{
    // Persistent identities and weekly coverage for ambient hospital staff.
    // The roster is deliberately separate from doctors.json (the player's profile).
    internal sealed class StaffRoster
    {
        internal const int Version = 1;
        internal const int StaffPerShift = 4;
        internal const int ShiftsPerDay = 3;
        internal const int ShiftMinutes = 8 * 60;
        private const int MinutesPerWeek = 7 * 24 * 60;
        private const int MaximumBytes = 1024 * 1024;

        internal sealed class Member
        {
            public string Id { get; set; }
            public string Name { get; set; }
            public bool Female { get; set; }
            public string Role { get; set; }
            public Appearance Face { get; set; }
            [ScriptIgnore]
            public Outfit Uniform { get; set; }
            public List<Interval> Schedule { get; set; } = new List<Interval>();
        }

        internal sealed class UniformDefinition
        {
            public string Role { get; set; }
            public bool Female { get; set; }
            public Outfit Outfit { get; set; }
        }

        internal sealed class Interval
        {
            public int StartMinute { get; set; }
            public int DurationMinutes { get; set; }
        }

        internal sealed class Data
        {
            public int Version { get; set; } = StaffRoster.Version;
            public int HairRevision { get; set; }
            public List<Member> Staff { get; set; } = new List<Member>();
            public List<UniformDefinition> Uniforms { get; set; } = new List<UniformDefinition>();
        }

        private readonly string path;
        private readonly Action<string> log;
        private readonly JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength = MaximumBytes };
        internal Data Value { get; private set; }
        internal bool Available { get; private set; } = true;
        internal string Failure { get; private set; }
        internal event Action<string, bool> UniformChanged;

        internal Outfit GetUniform(string role, bool female)
        {
            UniformDefinition definition = Value?.Uniforms?.FirstOrDefault(item => item.Role == role && item.Female == female);
            return definition?.Outfit;
        }

        internal bool SaveUniform(string role, bool female, Outfit outfit)
        {
            if (!Available || Value == null || (role != "doctor" && role != "surgeon" && role != "nurse") || outfit == null)
                return false;
            var next = new Data { Version = Value.Version, HairRevision = Value.HairRevision, Staff = Value.Staff, Uniforms = new List<UniformDefinition>(Value.Uniforms) };
            int index = next.Uniforms.FindIndex(item => item.Role == role && item.Female == female);
            if (index < 0) return false;
            next.Uniforms[index] = new UniformDefinition { Role = role, Female = female, Outfit = outfit };
            if (!Commit(next)) return false;
            Value = next;
            BindUniforms(Value);
            try { UniformChanged?.Invoke(role, female); }
            catch (Exception error) { log("Uniforme foi salvo, mas a aparência dos funcionários ativos não pôde ser atualizada: " + error.Message); }
            return true;
        }

        internal bool RestoreUniform(string role, bool female)
        {
            Outfit standard = DefaultUniform(role, female);
            return standard != null && SaveUniform(role, female, standard);
        }

        internal static Outfit DefaultUniform(string role, bool female)
        {
            using (var stream = typeof(StaffRoster).Assembly.GetManifestResourceStream("lumen_sante.Data.StaffUniformDefaults.json"))
            {
                if (stream == null) throw new InvalidDataException("Padrões de uniforme não encontrados.");
                using (var reader = new StreamReader(stream, Encoding.UTF8))
                {
                    var definitions = new JavaScriptSerializer().Deserialize<List<UniformDefinition>>(reader.ReadToEnd());
                    var match = definitions.FirstOrDefault(item => item.Role == role && item.Female == female);
                    if (match != null)
                    {
                        if (!ValidUniform(match)) throw new InvalidDataException("Uniforme padrão inválido.");
                        return match.Outfit;
                    }
                }
            }
            if (role != "surgeon") throw new InvalidDataException("Uniforme padrão ausente: " + role);
            return DoctorProfiles.Create("Uniforme", female).Outfits.First(item => item.Duty);
        }

        internal StaffRoster(string root, Action<string> log) : this(root, log, null) { }

        internal StaffRoster(string root, Action<string> log, string legacyFile)
        {
            this.log = log;
            path = Path.Combine(root, "staff.json");
            try
            {
                if (!File.Exists(path) && !string.IsNullOrWhiteSpace(legacyFile) && File.Exists(legacyFile))
                {
                    Directory.CreateDirectory(root);
                    string temporary = path + ".migration." + Guid.NewGuid().ToString("N") + ".tmp";
                    try
                    {
                        File.Copy(legacyFile, temporary, false);
                        var info = new FileInfo(temporary);
                        Data migrated = info.Length > 0 && info.Length <= MaximumBytes
                            ? json.Deserialize<Data>(File.ReadAllText(temporary, Encoding.UTF8)) : null;
                        if (!Valid(migrated)) throw new InvalidDataException("Cadastro legado inválido; nenhum arquivo foi publicado.");
                        File.Move(temporary, path);
                    }
                    finally { if (File.Exists(temporary)) File.Delete(temporary); }
                    log("Equipe antiga foi migrada para o Central; arquivo original preservado: " + legacyFile);
                }
            }
            catch (Exception error) when (StorageError(error))
            {
                Disable("Migração da equipe para o hospital falhou; dados antigos foram preservados: " + error.Message);
                return;
            }
            if (!File.Exists(path)) return;
            try
            {
                var info = new FileInfo(path);
                if (info.Length <= 0 || info.Length > MaximumBytes) throw new InvalidDataException("Tamanho de staff.json inválido.");
                Data loaded = json.Deserialize<Data>(File.ReadAllText(path, Encoding.UTF8));
                if (!Valid(loaded)) throw new InvalidDataException("Formato ou escala de staff.json inválidos.");
                bool changed = UpgradeHair(loaded);
                foreach (Member member in loaded.Staff.Where(member => member.Role == "surgeon"))
                {
                    member.Role = "doctor";
                    changed = true;
                }
                if (changed && !Commit(loaded)) return;
                BindUniforms(loaded);
                Value = loaded;
            }
            catch (Exception error) when (StorageError(error))
            {
                Disable("Cadastro persistente indisponível; staff.json foi preservado: " + error.Message +
                    " Faça uma cópia do arquivo e substitua-o manualmente por um cadastro válido; o backup não é aplicado automaticamente.");
            }
        }

        internal bool Ensure(Random random)
        {
            if (!Available) return false;
            if (Value != null) return true;
            Data generated;
            try { generated = Generate(random); }
            catch (Exception error) when (StorageError(error) || error is ArgumentException)
            {
                Disable("Não foi possível gerar cadastro persistente: " + error.Message);
                return false;
            }
            if (!Commit(generated)) return false;
            BindUniforms(generated);
            Value = generated;
            return true;
        }

        internal static Data Generate(Random random)
        {
            var data = new Data { HairRevision = 1 };
            foreach (string role in new[] { "doctor", "surgeon", "nurse" })
            {
                foreach (bool female in new[] { false, true })
                {
                    data.Uniforms.Add(new UniformDefinition
                    {
                        Role = role,
                        Female = female,
                        Outfit = DefaultUniform(role, female)
                    });
                }
            }
            for (int shift = 0; shift < ShiftsPerDay; shift++)
            {
                string[] roles = { "doctor", "doctor", "doctor", "nurse" };
                for (int index = roles.Length - 1; index > 0; index--)
                {
                    int other = random.Next(index + 1);
                    string temporary = roles[index];
                    roles[index] = roles[other];
                    roles[other] = temporary;
                }
                for (int index = 0; index < roles.Length; index++)
                {
                    bool female = random.Next(2) == 0;
                    string name = PatientNames.Pick(random, female);
                    Profile profile = DoctorProfiles.Create(name, female);
                    RandomizeFace(profile.Face, random);
                    data.Staff.Add(new Member
                    {
                        Id = Guid.NewGuid().ToString("N"),
                        Name = name,
                        Female = female,
                        Role = roles[index],
                        Face = profile.Face,
                        Uniform = data.Uniforms.First(uniform => uniform.Role == roles[index] && uniform.Female == female).Outfit,
                        Schedule = Enumerable.Range(0, 7).Select(day => new Interval
                        {
                            StartMinute = day * 1440 + shift * ShiftMinutes,
                            DurationMinutes = ShiftMinutes
                        }).ToList()
                    });
                }
            }
            if (!Valid(data)) throw new InvalidDataException("A escala gerada não cobre a semana.");
            return data;
        }

        internal static bool IsScheduled(Member member, DateTime gameDate)
        {
            int minute = ((int)gameDate.DayOfWeek + 6) % 7 * 1440 + gameDate.Hour * 60 + gameDate.Minute;
            return member?.Schedule != null && member.Schedule.Any(interval => interval != null &&
                (minute - interval.StartMinute + MinutesPerWeek) % MinutesPerWeek < interval.DurationMinutes);
        }

        internal static bool IsHandoverWindow(Member outgoing, Member incoming, DateTime gameDate)
        {
            if (outgoing?.Schedule == null || incoming?.Schedule == null || outgoing.Role != incoming.Role ||
                IsScheduled(outgoing, gameDate) || !IsScheduled(incoming, gameDate)) return false;

            int minute = ((int)gameDate.DayOfWeek + 6) % 7 * 1440 + gameDate.Hour * 60 + gameDate.Minute;
            foreach (Interval next in incoming.Schedule)
            {
                if (next == null) continue;
                int elapsed = (minute - next.StartMinute + MinutesPerWeek) % MinutesPerWeek;
                if (elapsed >= 10 || elapsed >= next.DurationMinutes) continue;
                if (outgoing.Schedule.Any(previous => previous != null &&
                    (previous.StartMinute + previous.DurationMinutes) % MinutesPerWeek ==
                    next.StartMinute % MinutesPerWeek)) return true;
            }
            return false;
        }

        internal static bool Valid(Data value)
        {
            if (value?.Version != Version || value.Staff == null || value.Staff.Count != 12 ||
                value.Uniforms == null || value.Uniforms.Count != 6 || value.Uniforms.Any(uniform => !ValidUniform(uniform)) ||
                value.Uniforms.Select(uniform => uniform.Role + ":" + uniform.Female).Distinct(StringComparer.OrdinalIgnoreCase).Count() != 6 ||
                value.Staff.Any(member => !ValidMember(member)) ||
                value.Staff.Select(member => member.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count() != value.Staff.Count)
                return false;
            if (value.Staff.Any(member => !value.Uniforms.Any(uniform => uniform.Role == member.Role && uniform.Female == member.Female)))
                return false;

            // Coverage is circular: minute 10079 and minute 0 are checked independently.
            for (int minute = 0; minute < MinutesPerWeek; minute++)
            {
                int doctors = 0, surgeons = 0, nurses = 0;
                foreach (Member member in value.Staff)
                {
                    if (!member.Schedule.Any(interval =>
                        (minute - interval.StartMinute + MinutesPerWeek) % MinutesPerWeek < interval.DurationMinutes)) continue;
                    if (member.Role == "doctor") doctors++;
                    else if (member.Role == "surgeon") surgeons++;
                    else nurses++;
                }
                if (doctors + surgeons < 3 || nurses < 1) return false;
            }
            return true;
        }

        private static bool ValidMember(Member member)
        {
            if (member == null || !Guid.TryParseExact(member.Id, "N", out Guid id) || id == Guid.Empty ||
                string.IsNullOrWhiteSpace(member.Name) || member.Name.Length > 100 || member.Face == null ||
                (member.Role != "doctor" && member.Role != "surgeon" && member.Role != "nurse") ||
                member.Schedule == null || member.Schedule.Count < 1 || member.Schedule.Count > 28 || member.Schedule.Any(interval => interval == null ||
                    interval.StartMinute < 0 || interval.StartMinute >= MinutesPerWeek ||
                    interval.DurationMinutes <= 0 || interval.DurationMinutes > MinutesPerWeek))
                return false;
            Appearance face = member.Face;
            return Sized(face.Shape, 3) && Sized(face.Skin, 3) && Sized(face.Mix, 3) && Sized(face.Features, 20) &&
                Sized(face.Overlays, 13) && Sized(face.Opacity, 13) && Sized(face.Color, 13) &&
                Sized(face.SecondaryColor, 13) && face.Tattoos != null && face.Tattoos.Count == 0 &&
                face.Shape.Concat(face.Skin).All(number => number >= 0 && number <= 100) &&
                face.Mix.All(number => number >= 0 && number <= 100) &&
                face.Features.All(number => number >= -100 && number <= 100) &&
                face.Overlays.All(number => number >= -1 && number <= 255) &&
                face.Opacity.All(number => number >= 0 && number <= 100) &&
                face.Color.Concat(face.SecondaryColor).All(number => number >= 0 && number <= 1000) &&
                face.Head >= 0 && face.Head <= 1000 && face.HeadTexture >= 0 && face.HeadTexture <= 1000 &&
                face.HeadPalette >= 0 && face.HeadPalette <= 3 && face.Hair >= 0 && face.Hair <= 1000 &&
                face.HairTexture >= 0 && face.HairTexture <= 1000 && face.HairPalette >= 0 && face.HairPalette <= 3 &&
                face.HairColor >= 0 && face.HairColor <= 63 && face.Highlights >= 0 && face.Highlights <= 63 &&
                face.Eyes >= 0 && face.Eyes <= 31;
        }

        private static bool ValidUniform(UniformDefinition uniform)
        {
            if (uniform == null || (uniform.Role != "doctor" && uniform.Role != "surgeon" && uniform.Role != "nurse") || uniform.Outfit == null)
                return false;
            Outfit clothing = uniform.Outfit;
            return Sized(clothing.Pieces, 12) && Sized(clothing.Textures, 12) && Sized(clothing.Palettes, 12) &&
                Sized(clothing.Props, 13) && Sized(clothing.PropTextures, 13) &&
                clothing.Pieces.Concat(clothing.Textures).Concat(clothing.Palettes).Concat(clothing.Props).Concat(clothing.PropTextures)
                    .All(number => number >= -1 && number <= 1000);
        }

        private static void BindUniforms(Data value)
        {
            foreach (Member member in value.Staff)
                member.Uniform = value.Uniforms.First(uniform => uniform.Role == member.Role && uniform.Female == member.Female).Outfit;
        }

        private static bool Sized(int[] values, int size) => values != null && values.Length == size;

        private bool Commit(Data next)
        {
            if (!Available || !Valid(next)) return false;
            string temporary = path + ".tmp";
            string backup = path + ".bak";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                string serialized = json.Serialize(next);
                if (Encoding.UTF8.GetByteCount(serialized) > MaximumBytes) throw new InvalidDataException("Cadastro excede o limite de tamanho.");
                File.WriteAllText(temporary, serialized, new UTF8Encoding(false));
                if (File.Exists(path))
                {
                    if (!Valid(ReadFile(temporary))) throw new InvalidDataException("Arquivo temporário não passou na validação.");
                    if (File.Exists(backup) && !Valid(ReadFile(backup)))
                    {
                        string preservedBackup = backup + ".invalid-" + DateTime.UtcNow.ToString("yyyyMMddHHmmssfff");
                        int suffix = 0;
                        while (File.Exists(preservedBackup))
                            preservedBackup = backup + ".invalid-" + DateTime.UtcNow.ToString("yyyyMMddHHmmssfff") + "-" + (++suffix);
                        File.Move(backup, preservedBackup);
                        log("Backup inválido preservado em " + preservedBackup + "; o arquivo original não foi apagado.");
                    }
                    File.Replace(temporary, path, backup);
                }
                else File.Move(temporary, path);
                return true;
            }
            catch (Exception error) when (StorageError(error))
            {
                Disable("Falha ao salvar cadastro persistente: " + error.Message);
                return false;
            }
        }

        private Data ReadFile(string file)
        {
            var info = new FileInfo(file);
            if (info.Length <= 0 || info.Length > MaximumBytes) return null;
            try { return json.Deserialize<Data>(File.ReadAllText(file, Encoding.UTF8)); }
            catch (Exception error) when (error is InvalidOperationException || error is ArgumentException || error is FormatException)
            {
                return null;
            }
        }

        private void Disable(string message)
        {
            Available = false;
            Failure = message;
            log(message);
        }

        private static bool StorageError(Exception error) => error is IOException || error is InvalidDataException ||
            error is UnauthorizedAccessException || error is ArgumentException || error is InvalidOperationException ||
            error is FormatException;

        private static void RandomizeFace(Appearance face, Random random)
        {
            int[] parents = DoctorAppearance.ParentIds();
            for (int slot = 0; slot < 3; slot++)
            {
                int parent = parents[random.Next(parents.Length)];
                face.Shape[slot] = parent;
                face.Skin[slot] = parents[random.Next(parents.Length)];
                face.Mix[slot] = random.Next(30, 71);
            }
            for (int index = 0; index < face.Features.Length; index++) face.Features[index] = random.Next(-35, 36);
            face.Head = 0;
            face.HeadTexture = 0;
            face.HeadPalette = 0;
            face.Hair = random.Next(1, 21);
            face.HairTexture = 0;
            face.HairColor = random.Next(30);
            face.Highlights = random.Next(30);
            face.Eyes = random.Next(32);
            for (int index = 0; index < face.Overlays.Length; index++) face.Overlays[index] = -1;
            for (int index = 0; index < face.Opacity.Length; index++) face.Opacity[index] = 100;
            face.Tattoos.Clear();
        }

        // One-time repair for rosters generated when every hairstyle was zero.
        // Keep deliberate nonzero choices and never reroll on subsequent loads.
        internal static bool UpgradeHair(Data data)
        {
            if (data.HairRevision >= 1) return false;
            int index = 0;
            foreach (Member member in data.Staff)
            {
                if (member.Face.Hair == 0)
                {
                    member.Face.Hair = 1 + index % 20;
                    member.Face.HairTexture = 0;
                    member.Face.HairPalette = 0;
                }
                index++;
            }
            data.HairRevision = 1;
            return true;
        }
    }
}
