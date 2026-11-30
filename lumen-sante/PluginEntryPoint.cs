using System.Threading;
using System.Linq;
using System;
using Rage;
using Rage.Native;
using Rage.Attributes;
using lumen_sante.Gameplay;

[assembly: Plugin("Lumen Santé", Description = "Plantões médicos em hospitais configuráveis.")]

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
            Game.LogTrivial("[Lumen Sant\u00e9] Plugin carregado. Hospitais independentes inicializados.");
            Game.LogTrivial("[Lumen Santé] Carregamento inicial do jogo detectado: " + startedDuringLoading + ".");
            Game.LogTrivial("[Lumen Santé] Pasta da instalação: " + PluginPaths.InstallationDirectory);
            string dataRoot = System.IO.Path.Combine(PluginPaths.InstallationDirectory, "LumenSante");
            HospitalCatalog hospitals = HospitalCatalog.Load(dataRoot, message => Game.LogTrivial("[Lumen Santé] Hospitais: " + message));
            Game.LogTrivial("[Lumen Sant\u00e9] Inicie o plant\u00e3o na recep\u00e7\u00e3o do hospital desejado.");
            foreach (HospitalCatalog.Definition definition in hospitals.Items)
                Game.LogTrivial("[Lumen Santé] Unidade " + definition.Id + ": " +
                    (definition.Enabled ? "habilitada" : "desabilitada — " + definition.DisabledReason));
            GameClock.Initialize();
            // Multiple Hospital is on hold pending navmesh authoring/validation.
            // Keep existing definitions and saved cases, but run Central only.
            Game.LogTrivial("[Lumen Santé] Multiple Hospital em standby: somente Central Los Santos será inicializado.");
            foreach (var definition in hospitals.Items.Where(item => item.Enabled && item.Id == "central-los-santos"))
            {
                string reason;
                if (!hospitals.CanStart(definition.Id, out reason)) continue;
                var hospital = definition;
                GameFiber.StartNew(() => {
                    try { RunHospital(hospital, dataRoot, startedDuringLoading && hospital.Id == "central-los-santos"); }
                    catch (Exception error) { Game.LogTrivial("[Lumen Santé] Falha na unidade " + hospital.Id + ": " + error); }
                    finally { HospitalDuty.Remove(hospital.Id); }
                });
            }
            while (true) GameFiber.Yield();
        }
        private static void RunHospital(HospitalCatalog.Definition activeHospital, string dataRoot, bool startedDuringLoading)
        {
                string activeHospitalId = activeHospital.Id;
                if (activeHospital.Layout == "configured-v1" && !activeHospital.Points.ContainsKey("staff.Reception")) return;
                HospitalLayout hospitalLayout;
                try { hospitalLayout = HospitalLayout.From(activeHospital); }
                catch (Exception error)
                {
                    Game.LogTrivial("[Lumen Santé] Layout do hospital inválido: " + error.Message);
                    Game.DisplayNotification("Lumen Santé: layout do hospital indisponível; consulte o log do plugin.");
                    return;
                }
                var shift = new HospitalShift();
                shift.Configure(hospitalLayout);
                bool configuredHospital = hospitalLayout.Layout == "configured-v1";
                HospitalPath.Point receptionAnchor = configuredHospital && hospitalLayout.Points.ContainsKey("staff.Reception")
                    ? hospitalLayout.GetPoint("staff.Reception") : hospitalLayout.GetPoint("reception");
                HospitalPath.Point dutyAnchor = configuredHospital && hospitalLayout.Points.ContainsKey("clinical.duty")
                    ? hospitalLayout.GetPoint("clinical.duty") : receptionAnchor;
                Vector3 dutyPosition = dutyAnchor.Position;
                HospitalDuty.Register(activeHospital.Id, dutyPosition);
                Vector3 receptionPosition = receptionAnchor.Position;
                Vector3 patientSpawnPosition = configuredHospital && hospitalLayout.Points.ContainsKey("staff.PatientSpawn")
                    ? hospitalLayout.GetPoint("staff.PatientSpawn").Position :
                    configuredHospital ? receptionPosition : hospitalLayout.GetPoint("patientSpawn").Position;
                HospitalPath.Point receptionistOne = configuredHospital && hospitalLayout.Points.ContainsKey("staff.ReceptionistOne")
                    ? hospitalLayout.GetPoint("staff.ReceptionistOne") : receptionAnchor;
                HospitalPath.Point receptionistTwo = configuredHospital && hospitalLayout.Points.ContainsKey("staff.ReceptionistTwo")
                    ? hospitalLayout.GetPoint("staff.ReceptionistTwo") : null;
                Game.LogTrivial("[Lumen Santé] Unidade ativa: " + activeHospital.Name + " (" + activeHospital.Id + ").");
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
                var routes = new HospitalStaffRoutes(hospitalLayout);


                var staffRoster = new StaffRoster(System.IO.Path.Combine(dataRoot, "Hospitals", activeHospital.Id),
                    message => Game.LogTrivial("[Lumen Santé] " + message),
                    activeHospital.Id == "central-los-santos" ? System.IO.Path.Combine(dataRoot, "staff.json") : null);
                staffRoster.Ensure(new Random());
                AmbientPopulation population = routes.CreatePopulation(PopulationSettings.Load(),
                    staffRoster.Available ? staffRoster : null);
                var waitingRoom = new WaitingRoom(routes, hospitalLayout);
                var calibration = new SeatCalibration(new[] { receptionist, secondReceptionist }
                    .Concat(population.Actors).Concat(waitingRoom.Occupants));
                int hospitalInterior = 0;
                long sceneReadySince = -1;
                var sceneClock = System.Diagnostics.Stopwatch.StartNew();
                bool hospitalInteriorPinned = false;
                bool hospitalInteriorWasDisabled = false;
                bool hospitalInteriorWasCapped = false;
                bool hospitalPopulationCreated = false;
                bool IsHospitalAlreadyLoaded()
                {
                    try
                    {
                        Ped player = Game.LocalPlayer.Character;
                        if (player == null || !player.Exists() || !player.IsAlive) return false;
                        var reception = receptionPosition;
                        hospitalInterior = NativeFunction.Natives.GET_INTERIOR_AT_COORDS<int>(reception.X, reception.Y, reception.Z);
                        return hospitalInterior != 0 &&
                            NativeFunction.Natives.GET_INTERIOR_FROM_ENTITY<int>(player) == hospitalInterior &&
                            NativeFunction.Natives.IS_INTERIOR_READY<bool>(hospitalInterior) &&
                            NativeFunction.Natives.HAS_COLLISION_LOADED_AROUND_ENTITY<bool>(player);
                    }
                    catch (Exception error)
                    {
                        Game.LogTrivial("[Lumen Santé] Não foi possível verificar o interior no startup: " + error.Message);
                        return false;
                    }
                }
                void CreateHospitalPopulation()
                {
                    if (hospitalPopulationCreated) return;
                    receptionist.Create(receptionistOne.Position, receptionistOne.Heading);
                    if (receptionistTwo != null) secondReceptionist.Create(receptionistTwo.Position, receptionistTwo.Heading);
                    // Each population uses only the destinations resolved for this hospital.
                    population.Populate();
                    waitingRoom.Populate();
                    hospitalPopulationCreated = true;
                    Game.LogTrivial("[Lumen Santé] População do hospital criada com interior e colisão carregados.");
                }
                bool IsHospitalSceneReady(Ped player)
                {
                    if (player == null || !player.Exists() || !player.IsAlive) return false;
                    // MLO entrance/reception anchors may sit outside the interior volume.
                    // Use local collision readiness instead of requiring identical interior IDs.
                    if (configuredHospital)
                        return (player.Position - receptionPosition).LengthSquared() <= 80f * 80f &&
                            NativeFunction.Natives.HAS_COLLISION_LOADED_AROUND_ENTITY<bool>(player);
                    if (hospitalInterior == 0)
                    {
                        var reception = receptionPosition;
                        hospitalInterior = NativeFunction.Natives.GET_INTERIOR_AT_COORDS<int>(reception.X, reception.Y, reception.Z);
                        if (hospitalInterior == 0) return false;
                    }

                    bool ready = NativeFunction.Natives.GET_INTERIOR_FROM_ENTITY<int>(player) == hospitalInterior &&
                        NativeFunction.Natives.IS_INTERIOR_READY<bool>(hospitalInterior) &&
                        NativeFunction.Natives.HAS_COLLISION_LOADED_AROUND_ENTITY<bool>(player);
                    if (!ready)
                    {
                        sceneReadySince = -1;
                        return false;
                    }
                    if (sceneReadySince < 0) sceneReadySince = sceneClock.ElapsedMilliseconds;
                    return sceneClock.ElapsedMilliseconds - sceneReadySince >= 1000;
                }
                bool hospitalInteriorReadyAtStartup = IsHospitalAlreadyLoaded();
                if (!hospitalInteriorReadyAtStartup)
                {
                    Game.LogTrivial("[Lumen Santé] Pré-carregamento não confirmou o interior; população e rotas aguardam o carregamento do cenário.");
                }
                // Initialize physical actors only after local collision is stable.
                // Hospital data/clinical runtimes are already initialized independently.
                try
                {
                    shift.Run(
                        routes,
                        waitingRoom,
                        population,
                        startedDuringLoading,
                        () => HospitalDuty.IsInteractive(activeHospital.Id) && (Interlocked.Exchange(ref shiftToggleRequests, 0) & 1) != 0,
                        () => HospitalDuty.IsInteractive(activeHospital.Id) && Interlocked.Exchange(ref residenceRequested, 0) != 0,
                        IsHospitalSceneReady,
                        (player, available, sceneReady) =>
                        {
                            if (sceneReady) CreateHospitalPopulation();
                            if (HospitalDuty.IsInteractive(activeHospital.Id) && Interlocked.Exchange(ref npcCleanupRequested, 0) != 0 && ClearNearbyNpcs(player) > 0)
                            {
                                population.ScheduleArrival();
                                waitingRoom.ScheduleArrival();
                            }
                            calibration.Update(player, available && sceneReady && HospitalDuty.IsInteractive(activeHospital.Id),
                                HospitalDuty.IsInteractive(activeHospital.Id) && Interlocked.Exchange(ref seatCalibrationRequested, 0) != 0);
                            if (HospitalDuty.IsInteractive(activeHospital.Id)) HospitalCalibration.Update(player, calibration.IsActive);
                            bool nearHospital = available && player != null && player.Exists() &&
                                (player.Position - dutyPosition).LengthSquared() <= 250f * 250f &&
                                NativeFunction.Natives.HAS_COLLISION_LOADED_AROUND_ENTITY<bool>(player);
                            if (hospitalPopulationCreated)
                                population.Update((sceneReady || !nearHospital) && !calibration.IsActive,
                                    sceneReady && !calibration.IsActive);
                        }, activeHospital.Id, activeHospital.Name);
                }
                finally
                {
                    HospitalCalibration.CloseEditor();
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
                        if (hospitalInteriorPinned)
                        {
                            Ped player = Game.LocalPlayer.Character;
                            bool playerInside = player != null && player.Exists() &&
                                NativeFunction.Natives.GET_INTERIOR_FROM_ENTITY<int>(player) == hospitalInterior;
                            if (!playerInside && hospitalInteriorWasDisabled)
                                NativeFunction.Natives.DISABLE_INTERIOR(hospitalInterior, true);
                            if (!playerInside && hospitalInteriorWasCapped)
                                NativeFunction.Natives.CAP_INTERIOR(hospitalInterior, true);
                            NativeFunction.Natives.UNPIN_INTERIOR(hospitalInterior);
                            hospitalInteriorPinned = false;
                        }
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
