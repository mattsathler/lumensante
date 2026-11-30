using System;
using System.Diagnostics;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using Rage;
using Rage.Attributes;
using RAGENativeUI;
using RAGENativeUI.Elements;
using System.Windows.Forms;
using lumen_sante.Interface;

namespace lumen_sante.Gameplay
{
    // Console commands run on a game fiber and only edit definitions, never patient data.
    public static class HospitalCalibration
    {
        private static string Root => Path.Combine(PluginPaths.InstallationDirectory, "LumenSante");
        private static readonly Regex SafeId = new Regex("^[a-z0-9][a-z0-9-]{0,63}$");
        private static readonly Regex SafeKey = new Regex("^[A-Za-z0-9][A-Za-z0-9_.-]{0,95}$");
        private static JavaScriptSerializer Serializer => new JavaScriptSerializer { MaxJsonLength = 1024 * 1024 };
        private static string pendingEditorRequest;
        private static string editorHospitalId;
        private static string editorKey;
        private static string editorName;
        private static bool editorSeatAnchor;
        private static Vector3 editorPosition;
        private static float editorHeading;
        private static bool saveKeyWasDown;
        private static bool cancelKeyWasDown;
        private static long nextEditorAdjustment;
        private static HospitalReceptionist anchorPreview;
        private static int anchorPreviewAnimationIndex;
        private static bool previewAnimationKeyWasDown;
        private static string routeCaptureHospitalId;
        private static string routeCaptureName;
        private static readonly List<HospitalCatalog.PointDefinition> routeCapturePoints = new List<HospitalCatalog.PointDefinition>();
        private static readonly List<Blip> pathingBlips = new List<Blip>();
        private static bool routeAddKeyWasDown;
        private static bool routeFinishKeyWasDown;
        private static bool routeCancelKeyWasDown;
        private static MenuPool editorPool;
        private static UIMenu editorMenu;
        private static Dictionary<string, UIMenuItem> editorItems;
        private static Dictionary<string, string> editorLabels;
        private static readonly Stopwatch editorClock = Stopwatch.StartNew();
        private static readonly (string Name, string Dictionary, string Clip)[] AnchorPreviewAnimations =
            SeatCalibration.PreviewAnimations.Concat(new[] { WaitingRoom.ReceptionStandingIdle }).ToArray();
        private sealed class AnchorGroupMenuSpec
        {
            internal readonly string Kind;
            internal readonly string Title;
            internal readonly string[] RoleLabels;
            internal AnchorGroupMenuSpec(string kind, string title, params string[] roleLabels)
            { Kind = kind; Title = title; RoleLabels = roleLabels; }
        }
        private static readonly AnchorGroupMenuSpec[] AnchorGroupMenus =
        {
            new AnchorGroupMenuSpec("hospital-entry", "Entrada do hospital", "Lado externo da porta", "Lado interno da porta"),
            new AnchorGroupMenuSpec("idle", "Pontos de idle", "Posição de idle"),
            new AnchorGroupMenuSpec("waiting", "Espera da recepção", "Assento de espera"),
            new AnchorGroupMenuSpec("reception-standing", "Recepção de Pé", "Ponto de espera em pé"),
            new AnchorGroupMenuSpec("diagnostic", "Salas de Diagnóstico", "Computador médico", "Cadeira do paciente", "Maca"),
            new AnchorGroupMenuSpec("mri", "Salas de MRI", "Maca", "Cadeira staff"),
            new AnchorGroupMenuSpec("xray", "Salas de Raio X", "Maca", "Cadeira staff"),
            new AnchorGroupMenuSpec("laboratory", "Laboratórios", "Mesa de análise"),
            new AnchorGroupMenuSpec("ward", "Enfermaria", "Cama"),
            new AnchorGroupMenuSpec("room", "Quartos", "Cama")
        };

        [ConsoleCommand(Name = "LumenHospitalCriar", Description = "Cria um hospital pelo nome entre aspas e posiciona a Recepção. Uso: LumenHospitalCriar \"St. Fiacre\"")]
        public static void Create(string name) => Run(() =>
        {
            if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 100)
                throw new ArgumentException("Informe um nome de hospital com até 100 caracteres.");
            name = name.Trim();
            string id = HospitalCatalog.IdFromName(name);
            string path = DefinitionPath(id);
            Ped player = Player();
            HospitalCatalog.Definition definition;
            bool exists = File.Exists(path);
            if (exists)
            {
                definition = Read(id);
                if (definition.Enabled || definition.Points.Count != 0 || definition.Routes.Count != 0 ||
                    definition.DiagnosticRooms.Count != 0 || definition.InpatientRooms.Count != 0 || definition.AnchorGroups.Count != 0)
                    throw new InvalidOperationException("Já existe uma configuração para " + id + "; nenhum dado foi substituído.");
                definition.Name = name;
                definition.Layout = "configured-v1";
                definition.DisabledReason = "Calibração e validação no jogo pendentes.";
            }
            else
            {
                definition = new HospitalCatalog.Definition { Id = id, Name = name, Layout = "configured-v1", Enabled = true,
                    DisabledReason = "Calibração e validação no jogo pendentes." };
            }
            HospitalCatalog.PointDefinition reception = PointAt("Recepção", player);
            definition.Points["staff.Reception"] = reception;
            // The first creation pass needs only enough data to bring up the unit marker
            // and one receptionist. Other gameplay anchors remain optional while calibrating.
            definition.Points["clinical.duty"] = CopyPoint("Ponto do plantão", reception);
            definition.Points["staff.ReceptionistOne"] = CopyPoint("Recepcionista", reception);
            definition.Points["staff.PatientSpawn"] = CopyPoint("Entrada externa", reception);
            definition.Enabled = true;
            definition.DisabledReason = null;
            Save(definition, exists);
            QueueEditor(id, "staff.Reception", false);
        });

        [ConsoleCommand(Name = "LumenHospitalEditar", Description = "Abre o menu RageNativeUI de anchors. Uso: LumenHospitalEditar hospital")]
        public static void Edit(string id) => Run(() => { Read(id); QueueEditor(id, null, false); });

        public static void RecordPoint(string id, string key) => Run(() =>
        {
            CheckKey(key);
            Read(id);
            QueueEditor(id, key, false);
        });

        private static void RequestAnchor(string id, string key) => Run(() =>
        {
            CheckKey(key);
            Read(id);
            QueueEditor(id, key, false);
        });

        public static void RecordComputer(string id, string key) => RequestAnchor(id, key);

        public static void RecordRoomAnchor(string id, string key) => RequestAnchor(id, key);

        public static void RecordWardAnchor(string id, string key) => RequestAnchor(id, key);

        public static void RecordBedAnchor(string id, string key) => RequestAnchor(id, key);

        public static void RecordExamAnchor(string id, string key) => RequestAnchor(id, key);

        public static void RecordSeat(string id, string key) => Run(() =>
        {
            CheckKey(key);
            var definition = Read(id);
            if (!definition.Points.ContainsKey(key)) throw new InvalidOperationException("Grave primeiro o ponto de aproximação.");
            QueueEditor(id, key, true);
        });

        [ConsoleCommand(Name = "LumenHospitalPathing", Description = "Inicia pathing no hospital mais próximo. NumPad 5 adiciona ponto, NumPad 0 salva, NumPad Decimal cancela. Uso: LumenHospitalPathing")]
        public static void StartRouteCapture() => Run(() =>
        {
            Ped player = Player();
            HospitalCatalog catalog = HospitalCatalog.Load(Root,
                message => Game.LogTrivial("[HospitalCalibration] Hospitais: " + message));
            var nearest = catalog.Items
                .Select(definition => new { Definition = definition, Point = HospitalReferencePoint(definition) })
                .Where(item => item.Point != null)
                .OrderBy(item => (new Vector3(item.Point.X, item.Point.Y, item.Point.Z) - player.Position).LengthSquared())
                .FirstOrDefault();
            if (nearest == null)
                throw new InvalidOperationException("Nenhum hospital possui recepção ou ponto do plantão cadastrado para calcular a distância.");
            if (editorPool != null) throw new InvalidOperationException("Feche o editor de anchors antes de gravar uma rota.");
            if (routeCaptureHospitalId != null) throw new InvalidOperationException("Já existe uma gravação de rota ativa.");
            routeCaptureHospitalId = nearest.Definition.Id;
            routeCaptureName = NextPathingName(nearest.Definition);
            routeCapturePoints.Clear();
            try
            {
                var shown = new HashSet<string>(StringComparer.Ordinal);
                foreach (var route in nearest.Definition.Routes)
                    foreach (string key in route.Value)
                        if (shown.Add(key) && nearest.Definition.Points.TryGetValue(key, out var point))
                            AddPathingBlip(point, route.Key + " · " + point.Name, false);
            }
            catch { CancelRouteCapture(false); throw; }
            routeAddKeyWasDown = routeFinishKeyWasDown = routeCancelKeyWasDown = false;
            float distance = (float)Math.Sqrt((new Vector3(nearest.Point.X, nearest.Point.Y, nearest.Point.Z) - player.Position).LengthSquared());
            Game.LogTrivial(string.Format(CultureInfo.InvariantCulture,
                "[HospitalCalibration] Captura de pathing iniciada no hospital mais próximo: {0} ({1:F1} m). Identificador interno: {2}",
                nearest.Definition.Id, distance, routeCaptureName));
            Game.DisplayNotification("Pathing iniciado em " + nearest.Definition.Name + ". Caminhe pelo trajeto e pressione NumPad 5 para marcar pontos.");
        });

        [ConsoleCommand(Name = "LumenHospitalRota", Description = "Alias de LumenHospitalPathing; seleciona o hospital mais próximo automaticamente.")]
        public static void StartRouteCaptureAlias() => StartRouteCapture();

        [ConsoleCommand(Name = "LumenHospitalRotaPontos", Description = "Grava rota bidirecional usando chaves já cadastradas. Uso: LumenHospitalRotaPontos hospital nome ponto1,ponto2,ponto3")]
        public static void RecordRoute(string id, string name, string points) => Run(() =>
        {
            CheckKey(name);
            var definition = Read(id);
            string[] keys = points.Split(',').Select(value => value.Trim()).ToArray();
            if (keys.Length < 2 || keys.Any(key => !definition.Points.ContainsKey(key)))
                throw new InvalidOperationException("A rota precisa de dois ou mais pontos já cadastrados.");
            definition.Routes[name] = keys;
            Save(definition, true);
        });

        public static void RecordConsultation(string id, string roomId, string name, string doctorSeat,
            string doctorInteraction, string patientSeat, string table, string tableExit, string route) => Run(() =>
        {
            CheckKey(roomId);
            var definition = Read(id);
            string[] points = { doctorSeat, doctorInteraction, patientSeat, table, tableExit };
            if (points.Any(key => !definition.Points.ContainsKey(key)) || !definition.Routes.ContainsKey(route))
                throw new InvalidOperationException("Cadastre os pontos e a rota antes do consultório.");
            if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Informe o nome do consultório.");
            var room = new HospitalCatalog.DiagnosticRoomDefinition
            {
                Id = roomId, Name = name, DoctorSeat = doctorSeat, DoctorHeading = definition.Points[doctorSeat].Heading,
                DoctorInteraction = doctorInteraction, PatientSeat = patientSeat, PatientHeading = definition.Points[patientSeat].Heading,
                Table = table, TableHeading = definition.Points[table].Heading, TableExit = tableExit, Route = route
            };
            int index = definition.DiagnosticRooms.FindIndex(item => item.Id == roomId);
            if (index >= 0) definition.DiagnosticRooms[index] = room;
            else definition.DiagnosticRooms.Add(room);
            Save(definition, true);
        });

        public static void RecordBed(string id, string roomId, string name, string bed, string interaction, string unit) => Run(() =>
        {
            CheckKey(roomId);
            var definition = Read(id);
            if (!definition.Points.ContainsKey(bed) || !definition.Points.ContainsKey(interaction))
                throw new InvalidOperationException("Cadastre os pontos da cama e da interação antes do leito.");
            if ((unit != "ward" && unit != "room") || string.IsNullOrWhiteSpace(name))
                throw new ArgumentException("Informe um nome e tipo ward (enfermaria) ou room (quarto).");
            var room = new HospitalCatalog.InpatientRoomDefinition
            {
                Id = roomId, Name = name, Bed = bed, Heading = definition.Points[bed].Heading,
                InteractionPoint = interaction, Unit = unit
            };
            int index = definition.InpatientRooms.FindIndex(item => item.Id == roomId);
            if (index >= 0) definition.InpatientRooms[index] = room;
            else definition.InpatientRooms.Add(room);
            Save(definition, true);
        });

        public static void RecordWardBed(string id, string roomId, string name, string bed, string interaction) =>
            RecordBed(id, roomId, name, bed, interaction, "ward");

        public static void RecordRoomBed(string id, string roomId, string name, string bed, string interaction) =>
            RecordBed(id, roomId, name, bed, interaction, "room");

        public static void RecordClinicalRoom(string id, string roomId, string name, string doctorSeat,
            string doctorInteraction, string patientSeat, string table, string tableExit, string route) =>
            RecordConsultation(id, roomId, name, doctorSeat, doctorInteraction, patientSeat, table, tableExit, route);

        [ConsoleCommand(Name = "LumenHospitalHabilitar", Description = "Habilita uma definição estruturalmente completa para o próximo carregamento. Uso: hospital")]
        public static void Enable(string id) => Run(() =>
        {
            var definition = Read(id);
            if (definition.Layout != "central-legacy-v1") definition.Layout = "configured-v1";
            definition.Enabled = true;
            definition.DisabledReason = null;
            Save(definition, true, false);
        });

        [ConsoleCommand(Name = "LumenHospitalDesabilitar", Description = "Desabilita uma unidade para o próximo carregamento sem apagar dados. Uso: hospital")]
        public static void Disable(string id) => Run(() =>
        {
            var definition = Read(id);
            definition.Enabled = false;
            definition.DisabledReason = "Desabilitado pela configuração do usuário.";
            Save(definition, true, false);
        });

        [ConsoleCommand(Name = "LumenHospitalValidar", Description = "Valida definição e informa disponibilidade. Uso: LumenHospitalValidar hospital")]
        public static void Validate(string id) => Run(() =>
        {
            var definition = Read(id);
            var candidate = Serializer.Deserialize<HospitalCatalog.Definition>(Serializer.Serialize(definition));
            candidate.Enabled = true;
            if (candidate.Layout != "central-legacy-v1") candidate.Layout = "configured-v1";
            string schemaError;
            if (!HospitalCatalog.Valid(candidate, out schemaError))
            {
                Game.LogTrivial("[HospitalCalibration] Calibração incompleta: " + schemaError);
                Game.DisplayNotification("Calibração incompleta: " + schemaError);
                return;
            }
            int completeGroups = definition.AnchorGroups.Count(group => group.Anchors.Values.All(definition.Points.ContainsKey));
            Game.LogTrivial("[HospitalCalibration] " + definition.Name + ": configuração parcial válida; " +
                completeGroups + " ambientes com todos os anchors medidos. Pathing não é exigido.");
            Game.DisplayNotification("Configuração válida. Módulos incompletos permanecem indisponíveis.");
        });

        [ConsoleCommand(Name = "LumenHospitalPontos", Description = "Lista no log as chaves de calibração pendentes. Uso: LumenHospitalPontos hospital")]
        public static void ListPoints(string id) => Run(() =>
        {
            var definition = Read(id);
            foreach (AnchorGroupMenuSpec spec in AnchorGroupMenus)
            {
                HospitalCatalog.AnchorGroupDefinition[] groups = definition.AnchorGroups.Where(group => group.Kind == spec.Kind).ToArray();
                if (groups.Length == 0)
                {
                    Game.LogTrivial("[HospitalCalibration] PENDENTE " + spec.Title + " (adicione uma sala/leito pelo menu).");
                    continue;
                }
                foreach (HospitalCatalog.AnchorGroupDefinition group in groups)
                {
                    string[] roles = HospitalCatalog.ExpectedAnchorRoles(spec.Kind);
                    for (int index = 0; index < roles.Length; index++)
                    {
                        string key = group.Anchors[roles[index]];
                        Game.LogTrivial("[HospitalCalibration] " + (definition.Points.ContainsKey(key) ? "OK " : "PENDENTE ") +
                            group.Name + " · " + spec.RoleLabels[index]);
                    }
                }
            }
            Game.DisplayNotification("Status dos anchors físicos registrado no RagePluginHook.log; pathing não faz parte da calibração.");
        });

        internal static void Update(Ped player, bool blocked)
        {
            if (routeCaptureHospitalId != null && (player == null || !player.Exists() || !player.IsAlive))
                CancelRouteCapture(false);
            if (blocked) return;
            string request = Interlocked.Exchange(ref pendingEditorRequest, null);
            if (!string.IsNullOrWhiteSpace(request))
            {
                string[] parts = request.Split('\n');
                OpenEditor(parts[0], parts.Length > 1 && parts[1].Length > 0 ? parts[1] : null,
                    parts.Length > 2 && parts[2] == "seat");
            }
            if (routeCaptureHospitalId != null && player != null && player.Exists() && player.IsAlive)
                UpdateRouteCapture(player);
            if (editorPool == null) return;
            if (player == null || !player.Exists() || !player.IsAlive)
            {
                CloseEditor();
                return;
            }
            editorPool.ProcessMenus();
            if (editorKey == null) return;
            UpdateAnchor(player);
        }

        internal static void CloseEditor()
        {
            CancelRouteCapture(false);
            if (editorMenu != null) editorMenu.Visible = false;
            editorKey = null;
            editorHospitalId = null;
            editorSeatAnchor = false;
            ClearAnchorPreview();
            editorPool = null;
            editorMenu = null;
            editorItems = null;
            editorLabels = null;
            saveKeyWasDown = false;
            cancelKeyWasDown = false;
            previewAnimationKeyWasDown = false;
            nextEditorAdjustment = 0;
        }

        private static void UpdateRouteCapture(Ped player)
        {
            Game.DisplayHelp("Pathing: NumPad 5 adiciona ponto · NumPad 0 salva · NumPad Decimal cancela", 1);
            bool addDown = Game.IsKeyDown(Keys.NumPad5);
            bool addPressed = addDown && !routeAddKeyWasDown;
            routeAddKeyWasDown = addDown;
            bool finishDown = Game.IsKeyDown(Keys.NumPad0);
            bool finishPressed = finishDown && !routeFinishKeyWasDown;
            routeFinishKeyWasDown = finishDown;
            bool cancelDown = Game.IsKeyDown(Keys.Decimal);
            bool cancelPressed = cancelDown && !routeCancelKeyWasDown;
            routeCancelKeyWasDown = cancelDown;

            if (cancelPressed)
            {
                CancelRouteCapture(true);
                return;
            }
            if (addPressed)
            {
                if (routeCapturePoints.Count >= 256)
                {
                    Game.DisplayNotification("Limite de 256 pontos atingido; salve a rota antes de continuar.");
                    return;
                }
                HospitalCatalog.PointDefinition point = PointAt("Rota " + routeCaptureName + " " + (routeCapturePoints.Count + 1), player);
                routeCapturePoints.Add(point);
                AddPathingBlip(point, "Novo waypoint " + routeCapturePoints.Count, true);
                Game.LogTrivial(string.Format(CultureInfo.InvariantCulture,
                    "[HospitalCalibration] Waypoint {0} registrado em {1}: X={2:F3}, Y={3:F3}, Z={4:F3}, H={5:F1}",
                    routeCapturePoints.Count, routeCaptureName, point.X, point.Y, point.Z, point.Heading));
                Game.DisplaySubtitle("Waypoint " + routeCapturePoints.Count + " registrado", 2500);
                return;
            }
            if (finishPressed) SaveCapturedRoute();
        }

        private static void SaveCapturedRoute()
        {
            try
            {
                if (routeCapturePoints.Count < 2)
                    throw new InvalidOperationException("Registre pelo menos dois pontos com NumPad 5 antes de salvar.");
                HospitalCatalog.Definition definition = Read(routeCaptureHospitalId);
                string routeName = routeCaptureName;
                var newKeys = new List<string>(routeCapturePoints.Count);
                for (int index = 0; index < routeCapturePoints.Count; index++)
                {
                    HospitalCatalog.PointDefinition captured = routeCapturePoints[index];
                    Vector3 capturedPosition = new Vector3(captured.X, captured.Y, captured.Z);
                    var nearestNode = definition.Points
                        .Where(pair => pair.Key.StartsWith("route.pathing-", StringComparison.Ordinal))
                        .Select(pair => new
                        {
                            pair.Key,
                            DistanceSquared = (new Vector3(pair.Value.X, pair.Value.Y, pair.Value.Z) - capturedPosition).LengthSquared()
                        })
                        .Where(item => item.DistanceSquared <= 0.75f * 0.75f)
                        .OrderBy(item => item.DistanceSquared)
                        .FirstOrDefault();
                    string key;
                    if (nearestNode != null)
                    {
                        key = nearestNode.Key;
                    }
                    else
                    {
                        key = "route." + routeName + ".wp" + (index + 1).ToString("D3", CultureInfo.InvariantCulture);
                        definition.Points[key] = captured;
                    }
                    if (newKeys.Count == 0 || newKeys[newKeys.Count - 1] != key) newKeys.Add(key);
                }
                if (newKeys.Count < 2)
                    throw new InvalidOperationException("Os pontos registrados coincidem com um único nó da rede; afaste os pontos e grave novamente.");
                definition.Routes[routeName] = newKeys.ToArray();
                Save(definition, true);
                Game.LogTrivial("[HospitalCalibration] Pathing salvo: " + definition.Id + "/" + routeName + " (" + newKeys.Count + " waypoints, " + routeCapturePoints.Count + " capturados).");
                Game.DisplayNotification("Pathing salvo em " + definition.Name + " com " + newKeys.Count + " nós. Recarregue o plugin para aplicar.");
                CancelRouteCapture(false);
            }
            catch (Exception error)
            {
                Game.LogTrivial("[HospitalCalibration] Falha ao salvar pathing: " + error);
                Game.DisplayNotification("Pathing não salvo: " + error.Message);
            }
        }

        private static void CancelRouteCapture(bool notify)
        {
            foreach (Blip blip in pathingBlips)
                try { if (blip.Exists()) blip.Delete(); }
                catch (Exception error) { Game.LogTrivial("[HospitalCalibration] Falha ao limpar blip de pathing: " + error.Message); }
            pathingBlips.Clear();
            if (routeCaptureHospitalId == null) return;
            routeCaptureHospitalId = null;
            routeCaptureName = null;
            routeCapturePoints.Clear();
            routeAddKeyWasDown = routeFinishKeyWasDown = routeCancelKeyWasDown = false;
            if (notify) Game.DisplayNotification("Gravação do pathing cancelada.");
        }

        private static void AddPathingBlip(HospitalCatalog.PointDefinition point, string name, bool captured)
        {
            var blip = new Blip(new Vector3(point.X, point.Y, point.Z));
            pathingBlips.Add(blip);
            blip.Sprite = (BlipSprite)1;
            blip.Name = name;
            Rage.Native.NativeFunction.Natives.SET_BLIP_COLOUR(blip, captured ? 5 : 3);
            Rage.Native.NativeFunction.Natives.SET_BLIP_SCALE(blip, 0.55f);
        }

        private static HospitalCatalog.PointDefinition HospitalReferencePoint(HospitalCatalog.Definition definition)
        {
            if (definition.Points.TryGetValue("staff.Reception", out HospitalCatalog.PointDefinition reception)) return reception;
            if (definition.Points.TryGetValue("reception", out reception)) return reception;
            if (definition.Points.TryGetValue("clinical.duty", out reception)) return reception;
            if (definition.Points.TryGetValue("duty", out reception)) return reception;
            return null;
        }

        private static string NextPathingName(HospitalCatalog.Definition definition)
        {
            for (int index = 1; index < 100000; index++)
            {
                string candidate = "pathing-" + index.ToString("D4", CultureInfo.InvariantCulture);
                if (!definition.Routes.ContainsKey(candidate)) return candidate;
            }
            throw new InvalidOperationException("Não há mais identificadores de pathing disponíveis.");
        }

        private static void OpenEditor(string id, string selectedKey, bool seatAnchor)
        {
            try
            {
                HospitalCatalog.Definition definition = Read(id);
                CloseEditor();
                editorHospitalId = id;
                editorPool = new MenuPool();
                editorMenu = new UIMenu("Anchors do hospital", definition.Name);
                editorPool.Add(editorMenu);
                editorItems = new Dictionary<string, UIMenuItem>(StringComparer.Ordinal);
                editorLabels = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (AnchorGroupMenuSpec spec in AnchorGroupMenus)
                {
                    UIMenu categoryMenu = MenuPalette.SubMenu(editorPool, editorMenu, spec.Title);
                    foreach (HospitalCatalog.AnchorGroupDefinition group in definition.AnchorGroups
                        .Where(item => item.Kind == spec.Kind).OrderBy(item => item.Name, StringComparer.CurrentCulture))
                    {
                        UIMenu groupMenu = MenuPalette.SubMenu(editorPool, categoryMenu, group.Name);
                        if (spec.Kind == "idle")
                        {
                            var professionals = MenuPalette.Apply(new UIMenuCheckboxItem("Profissionais", group.AllowProfessionals));
                            var general = MenuPalette.Apply(new UIMenuCheckboxItem("Uso geral", group.AllowGeneral));
                            groupMenu.AddItem(professionals);
                            groupMenu.AddItem(general);
                            professionals.CheckboxEvent += (item, value) => SaveIdleUsage(id, group.Id, value, general.Checked);
                            general.CheckboxEvent += (item, value) => SaveIdleUsage(id, group.Id, professionals.Checked, value);
                        }
                        string[] roles = HospitalCatalog.ExpectedAnchorRoles(spec.Kind);
                        for (int index = 0; index < roles.Length; index++)
                        {
                            string role = roles[index];
                            string key = group.Anchors[role];
                            bool recorded = definition.Points.ContainsKey(key);
                            string label = (recorded ? "✓  " : "○  ") + spec.RoleLabels[index];
                            UIMenuItem item = MenuPalette.Item(label);
                            editorItems[key] = item;
                            editorLabels[key] = spec.RoleLabels[index];
                            groupMenu.AddItem(item);
                            item.Activated += (sender, selected) => BeginAnchorEdit(id, key, Game.LocalPlayer.Character);
                        }
                    }
                    bool singleGroupAlreadyExists = spec.Kind == "hospital-entry" &&
                        definition.AnchorGroups.Any(item => item.Kind == spec.Kind);
                    UIMenuItem addGroup = MenuPalette.Item(singleGroupAlreadyExists ? "Porta cadastrada" : "Adicionar novo");
                    addGroup.Enabled = !singleGroupAlreadyExists;
                    if (spec.Kind != "idle") categoryMenu.AddItem(addGroup);
                    if (spec.Kind == "idle")
                    {
                        var creation = MenuPalette.SubMenu(editorPool, categoryMenu, "Criar ponto de idle");
                        var professionals = MenuPalette.Apply(new UIMenuCheckboxItem("Profissionais", true));
                        var general = MenuPalette.Apply(new UIMenuCheckboxItem("Uso geral", false));
                        creation.AddItem(professionals);
                        creation.AddItem(general);
                        var create = MenuPalette.Item("Criar e configurar");
                        creation.AddItem(create);
                        create.Activated += (sender, selected) => AddAnchorGroup(id, spec, professionals.Checked, general.Checked);
                    }
                    else if (!singleGroupAlreadyExists)
                        addGroup.Activated += (sender, selected) => AddAnchorGroup(id, spec);
                }
                if (selectedKey != null)
                {
                    if (!SafeKey.IsMatch(selectedKey)) throw new ArgumentException("Chave de anchor inválida.");
                    BeginAnchorEdit(id, selectedKey, Game.LocalPlayer.Character, seatAnchor);
                }
                UIMenu thisMenu = editorMenu;
                editorMenu.OnMenuClose += sender => { if (ReferenceEquals(editorMenu, thisMenu)) CloseEditor(); };
                editorMenu.Visible = true;
                Game.DisplayNotification("Editor aberto. Escolha uma sala e use 'Adicionar novo' para criar ambientes.");
            }
            catch (Exception error)
            {
                CloseEditor();
                Game.LogTrivial("[HospitalCalibration] Não foi possível abrir o menu de anchors: " + error);
                Game.DisplayNotification("Editor não aberto: " + error.Message);
            }
        }

        private static void AddAnchorGroup(string hospitalId, AnchorGroupMenuSpec spec, bool professionals = false, bool general = false)
        {
            try
            {
                HospitalCatalog.Definition definition = Read(hospitalId);
                var groups = definition.AnchorGroups.Where(group => group.Kind == spec.Kind).ToArray();
                if (spec.Kind == "hospital-entry" && groups.Length != 0)
                {
                    Game.DisplayNotification("A porta do hospital já foi adicionada; edite os dois lados no menu.");
                    OpenEditor(hospitalId, null, false);
                    return;
                }
                int number = 1;
                var usedIds = new HashSet<string>(definition.AnchorGroups.Select(group => group.Id), StringComparer.Ordinal);
                string groupId;
                do { groupId = spec.Kind + "-" + number++; } while (usedIds.Contains(groupId));
                string[] roles = HospitalCatalog.ExpectedAnchorRoles(spec.Kind);
                var newGroup = new HospitalCatalog.AnchorGroupDefinition
                {
                    Id = groupId,
                    Kind = spec.Kind,
                    AllowProfessionals = professionals,
                    AllowGeneral = general,
                    Anchors = new Dictionary<string, string>(StringComparer.Ordinal)
                };
                // Preserve translated category wording and number each new entry for display.
                if (spec.Kind == "hospital-entry")
                {
                    newGroup.Id = "hospital-entry";
                    newGroup.Name = "Porta do hospital";
                    newGroup.Anchors.Add("outside", "staff.HospitalDoor");
                    newGroup.Anchors.Add("inside", "staff.HospitalDoorInside");
                }
                else if (spec.Kind == "waiting" || spec.Kind == "reception-standing")
                {
                    string prefix = spec.Kind == "waiting" ? "waiting.seat." : "waiting.standing.";
                    string role = spec.Kind == "waiting" ? "seat" : "idle";
                    int seatIndex = 0;
                    while (definition.Points.ContainsKey(prefix + seatIndex.ToString(CultureInfo.InvariantCulture))) seatIndex++;
                    newGroup.Name = spec.Kind == "waiting"
                        ? "Assento de espera " + (seatIndex + 1).ToString(CultureInfo.InvariantCulture)
                        : "Recepção de Pé " + (seatIndex + 1).ToString(CultureInfo.InvariantCulture);
                    newGroup.Anchors.Add(role, prefix + seatIndex.ToString(CultureInfo.InvariantCulture));
                }
                else newGroup.Name = spec.Kind == "idle" ? "Ponto de idle " : spec.Kind == "diagnostic" ? "Sala de Diagnóstico " :
                    spec.Kind == "mri" ? "Sala de MRI " : spec.Kind == "xray" ? "Sala de Raio X " :
                    spec.Kind == "laboratory" ? "Laboratório " : spec.Kind == "ward" ? "Leito de enfermaria " : "Quarto ";
                if (spec.Kind != "hospital-entry" && spec.Kind != "waiting" && spec.Kind != "reception-standing")
                {
                    newGroup.Name += (groups.Length + 1).ToString(CultureInfo.InvariantCulture);
                    foreach (string role in roles) newGroup.Anchors.Add(role, "anchors." + spec.Kind + "." + groupId + "." + role);
                }
                definition.AnchorGroups.Add(newGroup);
                Save(definition, true);
                Game.DisplayNotification(newGroup.Name + " adicionado. Selecione-o no menu para cadastrar os anchors.");
                OpenEditor(hospitalId, spec.Kind == "idle" ? newGroup.Anchors["idle"] : null, false);
            }
            catch (Exception error)
            {
                Game.LogTrivial("[HospitalCalibration] Não foi possível adicionar ambiente: " + error);
                Game.DisplayNotification("Ambiente não adicionado: " + error.Message);
            }
        }

        private static void SaveIdleUsage(string hospitalId, string groupId, bool professionals, bool general)
        {
            Run(() =>
            {
                var definition = Read(hospitalId);
                var group = definition.AnchorGroups.First(item => item.Id == groupId && item.Kind == "idle");
                group.AllowProfessionals = professionals;
                group.AllowGeneral = general;
                Save(definition, true);
            });
        }

        private static void BeginAnchorEdit(string id, string key, Ped playerForAnchor, bool seatAnchor = false)
        {
            if (playerForAnchor == null || !playerForAnchor.Exists() || !playerForAnchor.IsAlive)
            {
                Game.DisplayNotification("Personagem indisponível para mover o anchor.");
                return;
            }
            try
            {
                HospitalCatalog.Definition definition = Read(id);
                editorHospitalId = id;
                editorKey = key;
                editorSeatAnchor = seatAnchor;
                definition.Points.TryGetValue(key, out HospitalCatalog.PointDefinition point);
                editorName = editorLabels != null && editorLabels.TryGetValue(key, out string friendlyName) ? friendlyName :
                    point != null && !string.IsNullOrWhiteSpace(point.Name) ? point.Name : key;
                if (seatAnchor && point != null && point.SeatedAnchorX.HasValue && point.SeatedAnchorY.HasValue && point.SeatedAnchorZ.HasValue)
                {
                    editorPosition = new Vector3(point.SeatedAnchorX.Value, point.SeatedAnchorY.Value, point.SeatedAnchorZ.Value);
                    editorHeading = point.Heading;
                }
                else if (point != null)
                {
                    editorPosition = new Vector3(point.X, point.Y, point.Z);
                    editorHeading = point.Heading;
                }
                else
                {
                    editorPosition = playerForAnchor.Position;
                    editorHeading = (playerForAnchor.Heading % 360f + 360f) % 360f;
                }
                SetAnchorPreviewPose(PreviewAnimationFor(key, definition), editorPosition, editorHeading);
                saveKeyWasDown = Game.IsKeyDown(Keys.NumPad5);
                cancelKeyWasDown = Game.IsKeyDown(Keys.NumPad0);
                previewAnimationKeyWasDown = Game.IsKeyDown(Keys.Add) || Game.IsKeyDown(Keys.Subtract);
                nextEditorAdjustment = 0;
                ShowAnchorPreviewSubtitle();
            }
            catch (Exception error)
            {
                Game.DisplayNotification("Anchor não carregado: " + error.Message);
            }
        }

        private static void UpdateAnchor(Ped player)
        {
            Game.DisplayHelp("NumPad 6/4: X · 8/2: Y · 9/3: Z · 7/1: direção · Shift: ajuste fino · +/-: pose · 5: salvar · 0: voltar", 1);

            bool animationKeyDown = Game.IsKeyDown(Keys.Add) || Game.IsKeyDown(Keys.Subtract);
            bool animationPressed = animationKeyDown && !previewAnimationKeyWasDown;
            previewAnimationKeyWasDown = animationKeyDown;
            if (animationPressed)
            {
                ChangeAnchorPreviewPose(Game.IsKeyDown(Keys.Add) ? 1 : -1);
                return;
            }

            bool saveDown = Game.IsKeyDown(Keys.NumPad5);
            bool savePressed = saveDown && !saveKeyWasDown;
            saveKeyWasDown = saveDown;
            bool cancelDown = Game.IsKeyDown(Keys.NumPad0);
            bool cancelPressed = cancelDown && !cancelKeyWasDown;
            cancelKeyWasDown = cancelDown;
            if (savePressed)
            {
                SaveEditorAnchor();
                return;
            }
            if (cancelPressed)
            {
                editorKey = null;
                ClearAnchorPreview();
                Game.DisplaySubtitle("Edição do anchor cancelada.", 3000);
                return;
            }

            long now = editorClock.ElapsedMilliseconds;
            if (now < nextEditorAdjustment) return;
            float step = Game.IsKeyDown(Keys.ShiftKey) ? 0.01f : 0.05f;
            Vector3 offset = new Vector3(Axis(Keys.NumPad6, Keys.NumPad4) * step,
                Axis(Keys.NumPad8, Keys.NumPad2) * step, Axis(Keys.NumPad9, Keys.NumPad3) * step);
            int rotation = Axis(Keys.NumPad7, Keys.NumPad1);
            if (offset.LengthSquared() == 0f && rotation == 0) return;
            nextEditorAdjustment = now + 100;
            editorPosition += offset;
            editorHeading = (editorHeading + rotation + 360f) % 360f;
            try { anchorPreview?.PlaceAt(editorPosition, editorHeading); }
            catch (Exception error)
            {
                Game.LogTrivial("[HospitalCalibration] Falha ao reposicionar NPC de preview: " + error.Message);
                Game.DisplayNotification("O preview do NPC foi perdido; cancele e selecione o anchor novamente.");
                ClearAnchorPreview();
            }
            Game.DisplaySubtitle(EditorTargetName() + "  |  " + FormatEditorPosition(), 1500);
        }

        private static void SaveEditorAnchor()
        {
            try
            {
                HospitalCatalog.Definition definition = Read(editorHospitalId);
                if (!definition.Points.TryGetValue(editorKey, out HospitalCatalog.PointDefinition point))
                    point = new HospitalCatalog.PointDefinition();
                if (editorSeatAnchor)
                {
                    if (!definition.Points.ContainsKey(editorKey))
                        throw new InvalidOperationException("Grave primeiro o ponto de aproximação.");
                    point.SeatedAnchorX = editorPosition.X; point.SeatedAnchorY = editorPosition.Y; point.SeatedAnchorZ = editorPosition.Z;
                }
                else
                {
                    point.Name = editorName;
                    point.X = editorPosition.X; point.Y = editorPosition.Y; point.Z = editorPosition.Z;
                    point.Heading = editorHeading;
                    if (editorKey == "staff.HospitalDoor" || editorKey == "staff.HospitalDoorInside")
                        point.IsDoor = true;
                    definition.Points[editorKey] = point;
                }
                Save(definition, true);
                ClearAnchorPreview();
                if (editorItems != null && editorItems.TryGetValue(editorKey, out UIMenuItem item))
                    item.Text = "✓  " + (editorLabels != null && editorLabels.TryGetValue(editorKey, out string label) ? label : editorName);
                Game.LogTrivial("[HospitalCalibration] Anchor salvo: " + editorHospitalId + "/" + editorKey + " " + FormatEditorPosition());
                Game.DisplaySubtitle("Salvo: " + EditorTargetName() + "  |  " + FormatEditorPosition(), 5000);
                saveKeyWasDown = true;
            }
            catch (Exception error)
            {
                Game.LogTrivial("[HospitalCalibration] Falha ao salvar anchor: " + error);
                Game.DisplayNotification("Anchor não salvo; a configuração anterior foi preservada: " + error.Message);
            }
        }

        private static int PreviewAnimationFor(string key, HospitalCatalog.Definition definition)
        {
            HospitalCatalog.AnchorGroupDefinition group = definition.AnchorGroups.FirstOrDefault(item =>
                item.Anchors.Values.Contains(key, StringComparer.Ordinal));
            string role = group?.Anchors.FirstOrDefault(item => item.Value == key).Key;
            var poses = AnchorPreviewAnimations;
            string dictionary = role == "medicalComputer" ? HospitalComputer.ComputerAnimation :
                role == "analysisTable" ? "missfbi5ig_20b" :
                role == "idle" ? WaitingRoom.ReceptionStandingIdle.Dictionary :
                role == "bed" ? BedAnimations.Lounger.Dictionary : HospitalShift.PatientChairAnimation;
            string clip = role == "medicalComputer" ? HospitalComputer.ComputerClip :
                role == "analysisTable" ? "do_experiment_idle_scientist" :
                role == "idle" ? WaitingRoom.ReceptionStandingIdle.Clip :
                role == "bed" ? BedAnimations.Lounger.Clip : HospitalShift.PatientChairClip;
            int index = Array.FindIndex(poses, pose => pose.Dictionary == dictionary && pose.Clip == clip);
            return index >= 0 ? index : 0;
        }

        private static void SetAnchorPreviewPose(int animationIndex, Vector3 position, float heading)
        {
            var poses = AnchorPreviewAnimations;
            anchorPreviewAnimationIndex = (animationIndex % poses.Length + poses.Length) % poses.Length;
            var pose = poses[anchorPreviewAnimationIndex];
            try
            {
                if (anchorPreview == null || !anchorPreview.Exists)
                {
                    anchorPreview?.Clear();
                    anchorPreview = new HospitalReceptionist(pose.Dictionary, pose.Clip);
                    anchorPreview.CreateAt(position, heading);
                }
                else if (anchorPreview.AnimationDictionary != pose.Dictionary || anchorPreview.AnimationClip != pose.Clip)
                {
                    anchorPreview.ChangeAnimation(pose.Dictionary, pose.Clip, position, heading);
                }
                else
                {
                    anchorPreview.PlaceAt(position, heading);
                }
                ShowAnchorPreviewSubtitle();
            }
            catch (Exception error)
            {
                ClearAnchorPreview();
                Game.LogTrivial("[HospitalCalibration] Falha ao criar NPC de preview: " + error);
                Game.DisplayNotification("Não foi possível criar o preview animado do anchor.");
            }
        }

        private static void ChangeAnchorPreviewPose(int direction) =>
            SetAnchorPreviewPose(anchorPreviewAnimationIndex + direction, editorPosition, editorHeading);

        private static void ShowAnchorPreviewSubtitle()
        {
            var pose = AnchorPreviewAnimations[anchorPreviewAnimationIndex];
            Game.DisplaySubtitle(EditorTargetName() + "  ·  " + pose.Name + "  |  " + FormatEditorPosition(), 5000);
        }

        private static void ClearAnchorPreview()
        {
            anchorPreview?.Clear();
            anchorPreview = null;
            anchorPreviewAnimationIndex = 0;
            previewAnimationKeyWasDown = false;
        }

        private static string FormatEditorPosition() => FormattableString.Invariant(
            $"X={editorPosition.X:F3}  Y={editorPosition.Y:F3}  Z={editorPosition.Z:F3}  H={editorHeading:F1}°");

        private static string EditorTargetName() => (editorSeatAnchor ? "Âncora sentada · " : "Anchor · ") +
            (!string.IsNullOrWhiteSpace(editorName) ? editorName : editorKey);

        private static void QueueEditor(string id, string key, bool seatAnchor) =>
            Interlocked.Exchange(ref pendingEditorRequest, id + "\n" + (key ?? "") + "\n" + (seatAnchor ? "seat" : "point"));

        private static HospitalCatalog.PointDefinition PointAt(string name, Ped player)
        {
            Vector3 position = player.Position;
            return new HospitalCatalog.PointDefinition { Name = name, X = position.X, Y = position.Y, Z = position.Z,
                Heading = (player.Heading % 360f + 360f) % 360f };
        }

        private static HospitalCatalog.PointDefinition CopyPoint(string name, HospitalCatalog.PointDefinition source) =>
            new HospitalCatalog.PointDefinition
            {
                Name = name,
                X = source.X,
                Y = source.Y,
                Z = source.Z,
                Heading = source.Heading
            };

        private static int Axis(Keys positive, Keys negative) =>
            (Game.IsKeyDown(positive) ? 1 : 0) - (Game.IsKeyDown(negative) ? 1 : 0);

        private static Ped Player()
        {
            Ped player = Game.LocalPlayer.Character;
            if (player == null || !player.Exists() || !player.IsAlive) throw new InvalidOperationException("Jogador indisponível.");
            return player;
        }

        private static string DefinitionPath(string id)
        {
            if (id == null || !SafeId.IsMatch(id)) throw new ArgumentException("ID de hospital inválido.");
            return Path.Combine(Root, "Hospitals", "Definitions", id + ".json");
        }

        private static void CheckKey(string key)
        {
            if (key == null || !SafeKey.IsMatch(key)) throw new ArgumentException("Chave de ponto ou rota inválida.");
        }

        private static HospitalCatalog.Definition Read(string id)
        {
            string path = DefinitionPath(id);
            var info = new FileInfo(path);
            if (!info.Exists || info.Length > 1024 * 1024) throw new InvalidDataException("Definição ausente ou muito grande.");
            var definition = Serializer.Deserialize<HospitalCatalog.Definition>(File.ReadAllText(path, Encoding.UTF8));
            string error;
            if (!HospitalCatalog.Valid(definition, out error) || definition.Id != id)
                throw new InvalidDataException("Definição inválida: " + error);
            return definition;
        }

        private static void Save(HospitalCatalog.Definition definition, bool replace, bool layoutChanged = true)
        {
            if (replace && layoutChanged) definition.LayoutRevision = checked(definition.LayoutRevision + 1);
            string error;
            if (!HospitalCatalog.Valid(definition, out error)) throw new InvalidDataException(error);
            string path = DefinitionPath(definition.Id);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temporary, Serializer.Serialize(definition), new UTF8Encoding(false));
                if (replace) File.Replace(temporary, path, path + ".bak");
                else File.Move(temporary, path);
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
            Game.LogTrivial("[HospitalCalibration] Configuração salva: " + path);
            Game.DisplayNotification("Configuração salva. Recarregue o plugin para aplicar ao mapa; valide antes de habilitar.");
        }

        private static void Run(Action action)
        {
            GameFiber.StartNew(() =>
            {
                try { action(); }
                catch (Exception error)
                {
                    Game.LogTrivial("[HospitalCalibration] " + error);
                    Game.DisplayNotification("Calibração não foi salva: " + error.Message);
                }
            });
        }
    }
}
