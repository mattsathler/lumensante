using System.Threading;
using System.Linq;
using System;
using Rage;
using Rage.Native;
using Rage.Attributes;
using lumen_sante.Gameplay;

[assembly: Plugin("Lumen Santé", Description = "Plantões médicos no Central Los Santos Medical Center.")]

namespace lumen_sante
{
    public static class PluginEntryPoint
    {
        private static int shiftToggleRequests;
        private static int seatCalibrationRequested;
        private static int npcCleanupRequested;
        private static int residenceRequested;
        private const float NpcCleanupRadius = 300f;

        [ConsoleCommand(Name = "LumenSanteCasa", Description = "Testa a entrada e saída da residência do médico.")]
        public static void Command_LumenSanteCasa()
        {
            Interlocked.Exchange(ref residenceRequested, 1);
        }

        public static void Command_LumenSantePlantao()
        {
            Interlocked.Increment(ref shiftToggleRequests);
        }

        [ConsoleCommand(Name = "LumenSanteAssento", Description = "Abre ou fecha a calibração de um NPC sentado.")]
        public static void Command_LumenSanteAssento()
        {
            Interlocked.Exchange(ref seatCalibrationRequested, 1);
        }

        [ConsoleCommand(Name = "LumenSanteLimparNPCs", Description = "Remove todos os NPCs em um raio de 300 metros do jogador.")]
        public static void Command_LumenSanteLimparNPCs()
        {
            Interlocked.Exchange(ref npcCleanupRequested, 1);
        }

        public static void Main()
        {
            // Only a load observed during the game loading screen qualifies for home startup.
            // A manual load/reload during play must not move the player.
            bool startedDuringLoading = Game.IsLoading;
            while (Game.IsLoading) GameFiber.Yield();
            Game.AddConsoleCommands();
            Game.LogTrivial("[Lumen Sant\u00e9] Plugin carregado. Central Los Santos Medical Center.");
            Game.LogTrivial("[Lumen Santé] Carregamento inicial do jogo detectado: " + startedDuringLoading + ".");
            Game.LogTrivial("[Lumen Santé] Pasta da instalação: " + PluginPaths.InstallationDirectory);
            string dataRoot = System.IO.Path.Combine(PluginPaths.InstallationDirectory, "LumenSante");
            GameClock.Initialize();
            RunHospital(dataRoot, startedDuringLoading);
        }

        private static void RunHospital(string dataRoot, bool startedDuringLoading)
        {
            var shift = new HospitalShift();
            Vector3 dutyPosition = new Vector3(354.0f, -1397.0f, 32.0f);
            Vector3 receptionPosition = HospitalStaffRoutes.Reception.Position;
            Game.LogTrivial("[Lumen Santé] Catálogo carregado: " + Clinical.DiseaseCatalog.Count + " doenças.");
            foreach (string message in Clinical.DiseaseCatalog.LoadDiagnostics)
                Game.LogTrivial("[Lumen Santé] Doenças: " + message);
            if (Clinical.DiseaseCatalog.Count == 0)
            {
                Game.DisplayNotification("Lumen Santé: adicione doenças válidas à pasta LumenSante/Diseases e recarregue o plugin.");
                return;
            }
            var staffNames = new Random();
            var receptionist = new HospitalReceptionist(HospitalShift.PatientChairAnimation, HospitalShift.PatientChairClip,
                employeeName: PatientNames.Pick(staffNames, true));
            var secondReceptionist = new HospitalReceptionist(HospitalShift.PatientChairAnimation, HospitalShift.PatientChairClip,
                employeeName: PatientNames.Pick(staffNames, true));
            var routes = new HospitalStaffRoutes();


            var staffRoster = new StaffRoster(dataRoot, message => Game.LogTrivial("[Lumen Santé] " + message));
            staffRoster.Ensure(new Random());
            AmbientPopulation population = routes.CreatePopulation(PopulationSettings.Load(),
                staffRoster.Available ? staffRoster : null);
            var waitingRoom = new WaitingRoom(routes);
            var calibration = new SeatCalibration(new[] { receptionist, secondReceptionist }
                .Concat(population.Actors).Concat(waitingRoom.Occupants));
            var sceneReadiness = new HospitalSceneReadiness();
            var sceneClock = System.Diagnostics.Stopwatch.StartNew();
            bool hospitalPopulationCreated = false;
            void CreateHospitalPopulation()
            {
                if (hospitalPopulationCreated) return;
                receptionist.Create(new Vector3(356.373f, -1398.750f, 32.005f), 54.6f);
                secondReceptionist.Create(new Vector3(355.015f, -1400.685f, 32.055f), 27.3f);
                // Central population uses the fixed hospital graph.
                population.Populate();
                waitingRoom.Populate();
                hospitalPopulationCreated = true;
                Game.LogTrivial("[Lumen Santé] População do hospital criada com interior e colisão carregados.");
            }
            bool IsHospitalSceneReady(Ped player)
            {
                bool available = player != null && player.Exists() && player.IsAlive;
                float distanceSquared = available ? (player.Position - receptionPosition).LengthSquared() : float.MaxValue;
                bool nearHospital = available && distanceSquared <= HospitalSceneReadiness.Radius * HospitalSceneReadiness.Radius;
                bool collisionLoaded = nearHospital && NativeFunction.Natives.HAS_COLLISION_LOADED_AROUND_ENTITY<bool>(player);
                return sceneReadiness.Observe(available, available ? unchecked((int)player.Handle.Value) : 0,
                    distanceSquared, collisionLoaded, sceneClock.ElapsedMilliseconds);
            }
            Game.LogTrivial("[Lumen Santé] População aguarda proximidade do Central e colisão local estável; ID de interior não é obrigatório.");
            // Initialize physical actors only after local collision is stable.
            // Clinical data can advance while the player is away.
            try
            {
                shift.Run(
                    routes,
                    waitingRoom,
                    population,
                    startedDuringLoading,
                    () => (Interlocked.Exchange(ref shiftToggleRequests, 0) & 1) != 0,
                    () => Interlocked.Exchange(ref residenceRequested, 0) != 0,
                    IsHospitalSceneReady,
                    (player, available, sceneReady) =>
                    {
                        if (sceneReady) CreateHospitalPopulation();
                        if (Interlocked.Exchange(ref npcCleanupRequested, 0) != 0 && ClearNearbyNpcs(player) > 0)
                        {
                            population.ScheduleArrival();
                            waitingRoom.ScheduleArrival();
                        }
                        calibration.Update(player, available && sceneReady,
                            Interlocked.Exchange(ref seatCalibrationRequested, 0) != 0);
                        bool nearHospital = available && player != null && player.Exists() &&
                            (player.Position - dutyPosition).LengthSquared() <= 250f * 250f &&
                            NativeFunction.Natives.HAS_COLLISION_LOADED_AROUND_ENTITY<bool>(player);
                        if (hospitalPopulationCreated)
                            population.Update((sceneReady || !nearHospital) && !calibration.IsActive,
                                sceneReady && !calibration.IsActive);
                    }, () => new[]
                    {
                        new HospitalNow.Observation { Id = "npc-session:reception-1", Name = receptionist.Name,
                            Role = "reception", Alive = receptionist.IsAlive, Present = receptionist.IsAlive,
                            Description = "Na recepção", Place = "Recepção" },
                        new HospitalNow.Observation { Id = "npc-session:reception-2", Name = secondReceptionist.Name,
                            Role = "reception", Alive = secondReceptionist.IsAlive, Present = secondReceptionist.IsAlive,
                            Description = "Na recepção", Place = "Recepção" }
                    });
            }
            finally
            {
                try
                {
                    calibration.Close();
                }
                finally
                {
                    receptionist.Clear();
                    secondReceptionist.Clear();
                    waitingRoom.Clear();
                    population.Clear();
                }
            }
        }

        private static int ClearNearbyNpcs(Ped player)
        {
            if (player == null || !player.Exists())
            {
                Game.DisplayNotification("Personagem indisponível para a limpeza de NPCs.");
                return 0;
            }

            Vector3 center = player.Position;
            int removed = 0;
            int failures = 0;
            foreach (Ped ped in World.GetAllPeds())
            {
                if (ped == null || ped == player || !ped.Exists() ||
                    (ped.Position - center).LengthSquared() > NpcCleanupRadius * NpcCleanupRadius)
                {
                    continue;
                }

                try
                {
                    ped.Delete();
                    removed++;
                }
                catch (Exception error)
                {
                    failures++;
                    Game.LogTrivial("[Lumen Santé] Falha ao remover NPC: " + error.Message);
                }
            }

            string result = $"Limpeza em {NpcCleanupRadius:0} m: {removed} NPCs removidos.";
            if (failures > 0)
            {
                result += $" Falhas: {failures}.";
            }
            Game.DisplayNotification(result);
            Game.LogTrivial("[Lumen Santé] " + result);
            return removed;
        }
    }
}
