using System;
using System.Collections.Generic;
using System.Linq;
using Rage;
using Rage.Native;

namespace lumen_sante.Gameplay
{
    internal static class PatientAppearance
    {
        private static readonly HashSet<Model> rejected = new HashSet<Model>();
        private static Model[] catalog;
        private static readonly Random profileRandom = new Random();
        private static readonly string[] CityModels =
        {
            "a_f_m_beach_01", "a_f_m_bevhills_01", "a_f_m_bevhills_02", "a_f_m_business_02",
            "a_f_m_downtown_01", "a_f_m_eastsa_01", "a_f_m_eastsa_02", "a_f_m_fatbla_01",
            "a_f_m_fatwhite_01", "a_f_m_ktown_01", "a_f_m_ktown_02", "a_f_m_skidrow_01",
            "a_f_o_genstreet_01", "a_f_o_soucent_01", "a_f_o_soucent_02",
            "a_f_y_beach_01", "a_f_y_bevhills_01", "a_f_y_bevhills_02", "a_f_y_bevhills_03",
            "a_f_y_business_01", "a_f_y_business_02", "a_f_y_business_03", "a_f_y_business_04",
            "a_f_y_eastsa_01", "a_f_y_eastsa_02", "a_f_y_eastsa_03", "a_f_y_fitness_01",
            "a_f_y_genhot_01", "a_f_y_hipster_01", "a_f_y_hipster_02", "a_f_y_hipster_03",
            "a_f_y_hipster_04", "a_f_y_runner_01", "a_f_y_soucent_01", "a_f_y_soucent_02",
            "a_f_y_soucent_03", "a_f_y_tourist_01", "a_f_y_vinewood_01", "a_f_y_vinewood_02",
            "a_m_m_beach_01", "a_m_m_bevhills_01", "a_m_m_bevhills_02", "a_m_m_business_01",
            "a_m_m_eastsa_01", "a_m_m_eastsa_02", "a_m_m_genfat_01", "a_m_m_genfat_02",
            "a_m_m_ktown_01", "a_m_m_malibu_01", "a_m_m_skidrow_01", "a_m_m_soucent_01",
            "a_m_m_soucent_02", "a_m_m_soucent_03", "a_m_m_soucent_04", "a_m_o_beach_01",
            "a_m_o_genstreet_01", "a_m_o_soucent_01", "a_m_o_soucent_02", "a_m_y_beach_01",
            "a_m_y_beach_02", "a_m_y_beach_03", "a_m_y_beachvesp_01", "a_m_y_beachvesp_02",
            "a_m_y_bevhills_01", "a_m_y_bevhills_02", "a_m_y_business_01", "a_m_y_business_02",
            "a_m_y_business_03", "a_m_y_downtown_01", "a_m_y_eastsa_01", "a_m_y_eastsa_02",
            "a_m_y_genstreet_01", "a_m_y_genstreet_02", "a_m_y_hipster_01", "a_m_y_hipster_02",
            "a_m_y_hipster_03", "a_m_y_ktown_01", "a_m_y_ktown_02", "a_m_y_runner_01",
            "a_m_y_soucent_01", "a_m_y_soucent_02", "a_m_y_soucent_03", "a_m_y_soucent_04",
            "a_m_y_stbla_01", "a_m_y_stbla_02", "a_m_y_stlat_01", "a_m_y_stwhi_01",
            "a_m_y_stwhi_02", "a_m_y_vinewood_01", "a_m_y_vinewood_02", "a_m_y_vinewood_03"
        };

        internal sealed class Snapshot
        {
            private readonly int[] drawables = new int[12];
            private readonly int[] textures = new int[12];
            private readonly int[] palettes = new int[12];
            private readonly int[] props = new int[8];
            private readonly int[] propTextures = new int[8];

            internal Snapshot(Ped patient)
            {
                for (int slot = 0; slot < drawables.Length; slot++)
                {
                    drawables[slot] = NativeFunction.Natives.GET_PED_DRAWABLE_VARIATION<int>(patient, slot);
                    textures[slot] = NativeFunction.Natives.GET_PED_TEXTURE_VARIATION<int>(patient, slot);
                    palettes[slot] = NativeFunction.Natives.GET_PED_PALETTE_VARIATION<int>(patient, slot);
                }
                for (int slot = 0; slot < props.Length; slot++)
                {
                    props[slot] = NativeFunction.Natives.GET_PED_PROP_INDEX<int>(patient, slot);
                    propTextures[slot] = NativeFunction.Natives.GET_PED_PROP_TEXTURE_INDEX<int>(patient, slot);
                }
            }

            internal Snapshot(int[] data)
            {
                Array.Copy(data, 0, drawables, 0, 12);
                Array.Copy(data, 12, textures, 0, 12);
                Array.Copy(data, 24, palettes, 0, 12);
                Array.Copy(data, 36, props, 0, 8);
                Array.Copy(data, 44, propTextures, 0, 8);
            }

            internal int[] Capture() => drawables.Concat(textures).Concat(palettes).Concat(props).Concat(propTextures).ToArray();

            internal void Apply(Ped patient)
            {
                for (int slot = 0; slot < drawables.Length; slot++)
                {
                    NativeFunction.Natives.SET_PED_COMPONENT_VARIATION(patient, slot, drawables[slot], textures[slot], palettes[slot]);
                }
                NativeFunction.Natives.CLEAR_ALL_PED_PROPS(patient);
                for (int slot = 0; slot < props.Length; slot++)
                {
                    if (props[slot] >= 0)
                    {
                        NativeFunction.Natives.SET_PED_PROP_INDEX(patient, slot, props[slot], propTextures[slot], true);
                    }
                }
            }
        }

        internal static int PickAge(Random random) => random.Next(18, 90);

        internal static int AgeForModel(Model model, Random random)
        {
            int minimum = AgeGroup(model) == 0 ? 18 : AgeGroup(model) == 1 ? 36 : 65;
            int maximum = AgeGroup(model) == 0 ? 35 : AgeGroup(model) == 1 ? 64 : 89;
            return random.Next(minimum, maximum + 1);
        }

        internal static int RepresentativeAgeForModel(Model model) =>
            AgeGroup(model) == 0 ? 27 : AgeGroup(model) == 1 ? 50 : 75;

        internal static Model ScheduledModel(bool female) => ScheduledModel(female, PickAge(profileRandom));

        internal static Model ScheduledModel(bool female, int age)
        {
            Model[] candidates = ModelsFor(female, age).Where(candidate => !rejected.Contains(candidate)).ToArray();
            if (candidates.Length == 0) candidates = ModelsFor(female, 50).Where(candidate => !rejected.Contains(candidate)).ToArray();
            // Rage.Model is a value type, so FirstOrDefault returns an invalid default
            // model when the catalog has no candidates instead of null.
            return candidates.Length > 0 ? candidates[0] : new Model(female ? "a_f_y_business_01" : "a_m_y_business_01");
        }

        internal static Model ScheduledModel(bool female, int age, Random random)
        {
            Model[] candidates = ModelsFor(female, age).Where(candidate => !rejected.Contains(candidate)).ToArray();
            if (candidates.Length == 0) return ScheduledModel(female, age);
            return candidates[random.Next(candidates.Length)];
        }

        internal static void RandomizeAppearance(Ped patient)
        {
            NativeFunction.Natives.SET_PED_RANDOM_COMPONENT_VARIATION(patient, false);
            NativeFunction.Natives.SET_PED_RANDOM_PROPS(patient);
        }

        internal static Ped Create(Random random, Vector3 position, float heading)
        {
            if (catalog == null)
            {
                catalog = CityModels.Select(name => new Model(name))
                    .Where(model => model.IsValid && model.IsPed).Distinct().ToArray();
                Game.LogTrivial("[Lumen Santé] Catálogo de pacientes: " + catalog.Length + " modelos.");
            }

            var present = new HashSet<Model>(World.GetAllPeds().Where(ped => ped.Exists()).Select(ped => ped.Model));
            bool female = random.Next(2) == 0;
            int age = PickAge(random);
            Model[] candidates = ModelsFor(female, age).Where(candidate => !rejected.Contains(candidate)).ToArray();
            if (candidates.Length == 0)
                candidates = catalog.Where(candidate => IsFemale(candidate) == female && !rejected.Contains(candidate)).ToArray();
            if (candidates.Length == 0) candidates = catalog.Where(candidate => !rejected.Contains(candidate)).ToArray();
            for (int attempt = 0; attempt < 8; attempt++)
            {
                Model[] available = candidates.Where(candidate => !present.Contains(candidate)).ToArray();
                if (available.Length == 0) available = candidates;
                if (available.Length == 0) break;
                Model model = available[random.Next(available.Length)];
                candidates = candidates.Where(candidate => candidate != model).ToArray();
                Ped patient = null;
                try
                {
                    patient = new Ped(model, position, heading);
                    if (!patient.Exists() || !patient.IsHuman)
                    {
                        rejected.Add(model);
                        if (patient.Exists()) patient.Delete();
                        continue;
                    }
                    NativeFunction.Natives.SET_PED_RANDOM_COMPONENT_VARIATION(patient, false);
                    NativeFunction.Natives.SET_PED_RANDOM_PROPS(patient);
                    return patient;
                }
                catch (InvalidOperationException error)
                {
                    if (patient != null && patient.Exists()) patient.Delete();
                    rejected.Add(model);
                    Game.LogTrivial("[Lumen Santé] Modelo de paciente indisponível: " + model.Name + ". " + error.Message);
                }
            }
            throw new InvalidOperationException("Não foi possível criar um paciente humano disponível.");
        }

        private static Model[] ModelsFor(bool female, int age)
        {
            if (catalog == null)
                catalog = CityModels.Select(name => new Model(name)).Where(model => model.IsValid && model.IsPed).Distinct().ToArray();
            int expectedGroup = age < 36 ? 0 : age < 65 ? 1 : 2;
            Model[] candidates = catalog.Where(model => IsFemale(model) == female && AgeGroup(model) == expectedGroup).ToArray();
            if (candidates.Length == 0) candidates = catalog.Where(model => IsFemale(model) == female).ToArray();
            return candidates.OrderBy(model => model.Hash).ToArray();
        }

        private static string CatalogName(Model model) =>
            CityModels.FirstOrDefault(name => new Model(name).Hash == model.Hash);

        internal static bool? FemaleForModel(Model model)
        {
            string name = CatalogName(model);
            return name == null ? (bool?)null : name.StartsWith("a_f_", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsFemale(Model model) => FemaleForModel(model) == true;

        // GTA pedestrian model names use y/m/o to distinguish younger, middle-aged and older appearances.
        private static int AgeGroup(Model model)
        {
            string[] parts = (CatalogName(model) ?? string.Empty).Split('_');
            if (parts.Length > 2)
            {
                if (parts[2] == "y") return 0;
                if (parts[2] == "o") return 2;
            }
            return 1;
        }
    }
}
