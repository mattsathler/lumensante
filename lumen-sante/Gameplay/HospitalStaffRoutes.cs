using System;
using System.Collections.Generic;
using System.Linq;
using Rage;
using lumen_sante.Interface;
using Point = lumen_sante.Gameplay.HospitalPath.Point;

namespace lumen_sante.Gameplay
{
    internal sealed class HospitalStaffRoutes
    {
        private HospitalLayout configuredLayout;
        internal void Configure(HospitalLayout layout)
        {
            configuredLayout = layout;
            UpperFloor.Configure(layout);


        }
        internal static IReadOnlyDictionary<string, Point> DefaultPoints => new Dictionary<string, Point>
        {
            { "staff.Reception", default_Reception },
            { "staff.ReceptionistOne", default_ReceptionistOne },
            { "staff.ReceptionistTwo", default_ReceptionistTwo },
            { "staff.PatientSpawn", default_PatientSpawn },
            { "staff.HospitalDoor", default_HospitalDoor },
            { "staff.HospitalDoorInside", default_HospitalDoorInside },
            { "staff.GroundFloorElevator", default_GroundFloorElevator },
            { "staff.StairwayOne", default_StairwayOne },
            { "staff.StairBottom", default_StairBottom },
            { "staff.Junction", default_Junction },
            { "staff.DiagnosticOneHallTurn", default_DiagnosticOneHallTurn },
            { "staff.ReceptionFront", default_ReceptionFront },
            { "staff.PatientArrivalIdle", default_PatientArrivalIdle },
            { "staff.WardAFront", default_WardAFront },
            { "staff.DoctorAReception", default_DoctorAReception },
            { "staff.DoctorAFront", default_DoctorAFront },
            { "staff.DoctorACenter", default_DoctorACenter },
            { "staff.DoctorAIdle", default_DoctorAIdle },
            { "staff.DoctorASeatApproach", default_DoctorASeatApproach },
            { "staff.WardACorridor", default_WardACorridor },
            { "staff.WardBCorridorDoor", default_WardBCorridorDoor },
            { "staff.WardCCorridorDoor", default_WardCCorridorDoor },
            { "staff.RecoveryCorridorDoor", default_RecoveryCorridorDoor },
            { "staff.RecoveryCenter", default_RecoveryCenter },
            { "staff.RecoveryAnchor", default_RecoveryAnchor },
            { "staff.WardDCorridorDoor", default_WardDCorridorDoor },
            { "staff.DiagnosticOne", default_DiagnosticOne },
            { "staff.DiagnosticTwo", default_DiagnosticTwo },
            { "staff.General", default_General },
            { "staff.SodaMachineOne", default_SodaMachineOne },
            { "staff.SodaMachineTwo", default_SodaMachineTwo },
            { "staff.StaffIdleOne", default_StaffIdleOne },
            { "staff.StaffIdleTwo", default_StaffIdleTwo },
            { "staff.StaffIdleFour", default_StaffIdleFour },
            { "staff.StaffIdleFive", default_StaffIdleFive },
            { "staff.StaffIdleSix", default_StaffIdleSix },
            { "staff.StaffIdleSeven", default_StaffIdleSeven },
            { "staff.StaffIdleEight", default_StaffIdleEight },
            { "staff.StaffIdleNine", default_StaffIdleNine },
            { "staff.StaffIdleTen", default_StaffIdleTen },
            { "staff.StaffIdleEleven", default_StaffIdleEleven },
            { "staff.StaffIdleTwelve", default_StaffIdleTwelve },
            { "staff.StaffIdleThirteen", default_StaffIdleThirteen },
            { "staff.StaffLean", default_StaffLean },
            { "staff.GeneralIdleOne", default_GeneralIdleOne },
            { "staff.GeneralIdleTwo", default_GeneralIdleTwo },
            { "staff.PatientSeatOne", default_PatientSeatOne },
            { "staff.PatientSeatTwo", default_PatientSeatTwo },
            { "staff.PatientSeatThree", default_PatientSeatThree },
            { "staff.PatientSeatSeven", default_PatientSeatSeven },
            { "staff.PatientSeatEight", default_PatientSeatEight },
            { "staff.PatientSeatNine", default_PatientSeatNine },
            { "staff.PatientSeatTen", default_PatientSeatTen },
            { "staff.PatientIdle", default_PatientIdle }
        };

        private static readonly (string Dictionary, string Clip, int Duration, bool Loop)[] StandingIdles =
        {
            ("amb@world_human_hang_out_street@male_a@base", "base", 6000, true),
            ("amb@world_human_hang_out_street@female_arms_crossed@base", "base", 6000, true),
            ("amb@world_human_stand_impatient@male@no_sign@base", "base", 6000, true),
            ("amb@world_human_hang_out_street@female_hold_arm@idle_a", "idle_a", 6000, true)
        };
        private static readonly (string Dictionary, string Clip, int Duration, bool Loop) Lean =
            ("amb@world_human_leaning@male@wall@back@hands_together@base", "base", 6000, true);
        private static readonly (string Dictionary, string Clip, int Duration, bool Loop)[] LeanAndStandingIdles =
            new[] { Lean }.Concat(StandingIdles).ToArray();

        private static readonly Point default_Reception = new Point("Recepção", new Vector3(348.340f, -1401.184f, 32.505f), 225.1f);
        internal Point Reception => HospitalLayoutBindings.Resolve(configuredLayout, "staff.Reception", default_Reception);
        private static readonly Point default_ReceptionistOne = new Point("Recepcionista I", new Vector3(356.373f, -1398.750f, 32.005f), 54.6f);
        internal Point ReceptionistOne => HospitalLayoutBindings.Resolve(configuredLayout, "staff.ReceptionistOne", default_ReceptionistOne);
        private static readonly Point default_ReceptionistTwo = new Point("Recepcionista II", new Vector3(355.015f, -1400.685f, 32.055f), 27.3f);
        internal Point ReceptionistTwo => HospitalLayoutBindings.Resolve(configuredLayout, "staff.ReceptionistTwo", default_ReceptionistTwo);
        private static readonly Point default_PatientSpawn = new Point("Entrada externa do hospital",
            new Vector3(339.228f, -1394.681f, 32.511f), 230f);
        internal Point PatientSpawn => configuredLayout?.Layout == "configured-v1" &&
            !configuredLayout.Points.ContainsKey("staff.PatientSpawn") ? Reception :
            HospitalLayoutBindings.Resolve(configuredLayout, "staff.PatientSpawn", default_PatientSpawn);
        private static readonly Point default_HospitalDoor = new Point("Porta do hospital",
            new Vector3(343.482f, -1398.633f, 32.511f), 223.6f, isDoor: true);
        internal Point HospitalDoor => configuredLayout?.Layout == "configured-v1" &&
            !configuredLayout.Points.ContainsKey("staff.HospitalDoor") ? PatientSpawn :
            HospitalLayoutBindings.Resolve(configuredLayout, "staff.HospitalDoor", default_HospitalDoor);
        private static readonly Point default_HospitalDoorInside = new Point("Passagem após a porta do hospital",
            new Vector3(347.935f, -1402.048f, 32.505f), 284.6f, isDoor: true);
        private Point HospitalDoorInside => configuredLayout?.Layout == "configured-v1" &&
            !configuredLayout.Points.ContainsKey("staff.HospitalDoorInside") ? HospitalDoor :
            HospitalLayoutBindings.Resolve(configuredLayout, "staff.HospitalDoorInside", default_HospitalDoorInside);
        private static readonly Point default_GroundFloorElevator = new Point("Elevador térreo",
            new Vector3(343.415f, -1405.691f, 32.505f), 298.8f);
        private Point GroundFloorElevator => HospitalLayoutBindings.Resolve(configuredLayout, "staff.GroundFloorElevator", default_GroundFloorElevator);
        private static readonly Point default_StairwayOne = new Point("Escadaria I",
            new Vector3(339.118f, -1411.045f, 32.505f), 137.5f);
        private Point StairwayOne => HospitalLayoutBindings.Resolve(configuredLayout, "staff.StairwayOne", default_StairwayOne);
        private static readonly Point default_StairBottom = new Point("Pé da escada",
            new Vector3(339.947f, -1413.553f, 32.505f), 223.3f, passingDistance: 0.9f);
        private Point StairBottom => HospitalLayoutBindings.Resolve(configuredLayout, "staff.StairBottom", default_StairBottom);
        private static readonly Point default_Junction = new Point("Bifurcação", new Vector3(355.882f, -1407.206f, 32.505f), 49.7f);
        private Point Junction => HospitalLayoutBindings.Resolve(configuredLayout, "staff.Junction", default_Junction);
        private static readonly Point default_DiagnosticOneHallTurn = new Point("Curva de saída do Diagnóstico II",
            new Vector3(362.082f, -1412.659f, 32.505f), 137.4f, passingDistance: 1.1f);
        private Point DiagnosticOneHallTurn => HospitalLayoutBindings.Resolve(configuredLayout, "staff.DiagnosticOneHallTurn", default_DiagnosticOneHallTurn);
        private static readonly Point default_ReceptionFront = new Point("Frente da recepção", new Vector3(353.179f, -1396.523f, 32.505f), 287.6f);
        private Point ReceptionFront => HospitalLayoutBindings.Resolve(configuredLayout, "staff.ReceptionFront", default_ReceptionFront);
        private static readonly Point default_PatientArrivalIdle = new Point("Espera inicial de atendimento",
            new Vector3(355.009f, -1397.545f, 32.505f), 225.2f, animationOptions: StandingIdles);
        internal Point PatientArrivalIdle => configuredLayout?.Layout == "configured-v1" &&
            !configuredLayout.Points.ContainsKey("staff.PatientArrivalIdle") ? Reception :
            HospitalLayoutBindings.Resolve(configuredLayout, "staff.PatientArrivalIdle", default_PatientArrivalIdle);
        private static readonly Point default_WardAFront = new Point("Frente da Ward A", new Vector3(357.495f, -1390.882f, 32.505f), 294.1f);
        private Point WardAFront => HospitalLayoutBindings.Resolve(configuredLayout, "staff.WardAFront", default_WardAFront);
        private static readonly Point default_DoctorAReception = new Point("Recepção do Doctor A",
            new Vector3(359.291f, -1387.033f, 32.505f), 166.3f);
        private Point DoctorAReception => HospitalLayoutBindings.Resolve(configuredLayout, "staff.DoctorAReception", default_DoctorAReception);
        private static readonly Point default_DoctorAFront = new Point("Frente do Doctor A", new Vector3(362.391f, -1386.179f, 32.505f), 208.9f, isDoor: true);
        private Point DoctorAFront => HospitalLayoutBindings.Resolve(configuredLayout, "staff.DoctorAFront", default_DoctorAFront);
        private static readonly Point default_DoctorACenter = new Point("Centro do Doctor A", new Vector3(367.707f, -1390.513f, 32.505f), 303.2f);
        private Point DoctorACenter => HospitalLayoutBindings.Resolve(configuredLayout, "staff.DoctorACenter", default_DoctorACenter);
        private static readonly Point default_DoctorAIdle = new Point("Espera de funcionários do Doctor A",
            new Vector3(371.190f, -1390.163f, 32.505f), 223.7f, animationOptions: StandingIdles);
        private Point DoctorAIdle => HospitalLayoutBindings.Resolve(configuredLayout, "staff.DoctorAIdle", default_DoctorAIdle);
        private static readonly Point default_DoctorASeatApproach = new Point("Aproximação da cadeira do Doctor A",
            new Vector3(367.711f, -1387.168f, 32.505f), 140.3f,
            animation: (HospitalShift.PatientChairAnimation, HospitalShift.PatientChairClip, 6000, true),
            seatedAnchor: new Vector3(368.062f, -1386.745f, 31.955f));
        private Point DoctorASeatApproach => HospitalLayoutBindings.Resolve(configuredLayout, "staff.DoctorASeatApproach", default_DoctorASeatApproach);
        private static readonly Point default_WardACorridor = new Point("Corredor Ward A", new Vector3(364.697f, -1397.206f, 32.505f), 221.6f);
        private Point WardACorridor => HospitalLayoutBindings.Resolve(configuredLayout, "staff.WardACorridor", default_WardACorridor);
        private static readonly Point default_WardBCorridorDoor = new Point("Porta Corredor Ward B",
            new Vector3(373.346f, -1404.661f, 32.505f), 225.5f, isDoor: true);
        private Point WardBCorridorDoor => HospitalLayoutBindings.Resolve(configuredLayout, "staff.WardBCorridorDoor", default_WardBCorridorDoor);
        private static readonly Point default_WardCCorridorDoor = new Point("Porta Corredor Ward C",
            new Vector3(377.406f, -1410.111f, 32.505f), 227.1f, isDoor: true);
        private Point WardCCorridorDoor => HospitalLayoutBindings.Resolve(configuredLayout, "staff.WardCCorridorDoor", default_WardCCorridorDoor);
        private static readonly Point default_RecoveryCorridorDoor = new Point("Porta Corredor Recovery Room",
            new Vector3(373.990f, -1413.880f, 32.505f), 161.8f, isDoor: true);
        private Point RecoveryCorridorDoor => HospitalLayoutBindings.Resolve(configuredLayout, "staff.RecoveryCorridorDoor", default_RecoveryCorridorDoor);
        private static readonly Point default_RecoveryCenter = new Point("Centro da Recovery Room",
            new Vector3(367.337f, -1408.547f, 32.505f), 320.7f);
        private Point RecoveryCenter => HospitalLayoutBindings.Resolve(configuredLayout, "staff.RecoveryCenter", default_RecoveryCenter);
        private static readonly Point default_RecoveryAnchor = new Point("Anchor da Recovery Room",
            new Vector3(364.742f, -1408.753f, 32.505f), 50.8f, animationOptions: LeanAndStandingIdles);
        private Point RecoveryAnchor => HospitalLayoutBindings.Resolve(configuredLayout, "staff.RecoveryAnchor", default_RecoveryAnchor);
        private static readonly Point default_WardDCorridorDoor = new Point("Porta Corredor Ward D",
            new Vector3(370.618f, -1417.772f, 32.505f), 118.9f, isDoor: true);
        private Point WardDCorridorDoor => HospitalLayoutBindings.Resolve(configuredLayout, "staff.WardDCorridorDoor", default_WardDCorridorDoor);
        private static readonly Point default_DiagnosticOne = new Point("Corredor Diagnóstico II",
            new Vector3(364.000f, -1414.226f, 32.505f), 134.5f, passingDistance: 1.1f);
        private Point DiagnosticOne => HospitalLayoutBindings.Resolve(configuredLayout, "staff.DiagnosticOne", default_DiagnosticOne);
        private static readonly Point default_DiagnosticTwo = new Point("Corredor Diagnóstico III",
            new Vector3(368.086f, -1418.346f, 32.505f), 232.0f);
        private Point DiagnosticTwo => HospitalLayoutBindings.Resolve(configuredLayout, "staff.DiagnosticTwo", default_DiagnosticTwo);
        private Point[] DiagnosticCorridors => new Point[] { DiagnosticOne, DiagnosticTwo };
        private Point DiagnosticCorridor(int index) => configuredLayout?.Layout == "configured-v1"
            ? configuredLayout.DiagnosticRooms[index].Route.Last()
            : DiagnosticCorridors[index];
        private static readonly Point default_General = new Point("Acesso aos diagnósticos",
            new Vector3(349.914f, -1403.067f, 32.505f), 230.4f);
        private Point General => HospitalLayoutBindings.Resolve(configuredLayout, "staff.General", default_General);
        private static readonly Point default_SodaMachineOne = new Point("Máquina de Refrigerante I",
            new Vector3(342.256f, -1404.573f, 32.505f), 355.5f, animationOptions: StandingIdles);
        private Point SodaMachineOne => HospitalLayoutBindings.Resolve(configuredLayout, "staff.SodaMachineOne", default_SodaMachineOne);
        private static readonly Point default_SodaMachineTwo = new Point("Máquina de Refrigerante II",
            new Vector3(343.583f, -1402.846f, 32.505f), 135.5f, animationOptions: StandingIdles);
        private Point SodaMachineTwo => HospitalLayoutBindings.Resolve(configuredLayout, "staff.SodaMachineTwo", default_SodaMachineTwo);
        private static readonly Point default_StaffIdleOne = new Point("Espera de funcionários I",
            new Vector3(347.250f, -1404.635f, 32.505f), 45.7f, animationOptions: StandingIdles);
        private Point StaffIdleOne => HospitalLayoutBindings.Resolve(configuredLayout, "staff.StaffIdleOne", default_StaffIdleOne);
        private static readonly Point default_StaffIdleTwo = new Point("Espera de funcionários II",
            new Vector3(352.590f, -1400.428f, 32.505f), 224.1f, animationOptions: StandingIdles);
        private Point StaffIdleTwo => HospitalLayoutBindings.Resolve(configuredLayout, "staff.StaffIdleTwo", default_StaffIdleTwo);
        private static readonly Point default_StaffIdleFour = new Point("Espera de funcionários IV",
            new Vector3(360.041f, -1390.688f, 32.505f), 107.3f, animationOptions: StandingIdles);
        private Point StaffIdleFour => HospitalLayoutBindings.Resolve(configuredLayout, "staff.StaffIdleFour", default_StaffIdleFour);
        private static readonly Point default_StaffIdleFive = new Point("Espera de funcionários V",
            new Vector3(366.439f, -1406.289f, 32.505f), 319.0f, animationOptions: StandingIdles);
        private Point StaffIdleFive => HospitalLayoutBindings.Resolve(configuredLayout, "staff.StaffIdleFive", default_StaffIdleFive);
        private static readonly Point default_StaffIdleSix = new Point("Espera de funcionários VI",
            new Vector3(367.613f, -1410.069f, 32.505f), 135.5f, animationOptions: StandingIdles);
        private Point StaffIdleSix => HospitalLayoutBindings.Resolve(configuredLayout, "staff.StaffIdleSix", default_StaffIdleSix);
        private static readonly Point default_StaffIdleSeven = new Point("Espera de funcionários VII",
            new Vector3(371.630f, -1410.720f, 32.505f), 319.1f, animationOptions: StandingIdles);
        private Point StaffIdleSeven => HospitalLayoutBindings.Resolve(configuredLayout, "staff.StaffIdleSeven", default_StaffIdleSeven);
        private static readonly Point default_StaffIdleEight = new Point("Espera de funcionários VIII",
            new Vector3(377.298f, -1412.620f, 32.505f), 57.0f, animationOptions: StandingIdles);
        private Point StaffIdleEight => HospitalLayoutBindings.Resolve(configuredLayout, "staff.StaffIdleEight", default_StaffIdleEight);
        private static readonly Point default_StaffIdleNine = new Point("Espera de funcionários IX",
            new Vector3(373.814f, -1407.338f, 32.505f), 328.5f, animationOptions: StandingIdles);
        private Point StaffIdleNine => HospitalLayoutBindings.Resolve(configuredLayout, "staff.StaffIdleNine", default_StaffIdleNine);
        private static readonly Point default_StaffIdleTen = new Point("Espera de funcionários X",
            new Vector3(367.532f, -1401.951f, 32.505f), 234.2f, animationOptions: StandingIdles);
        private Point StaffIdleTen => HospitalLayoutBindings.Resolve(configuredLayout, "staff.StaffIdleTen", default_StaffIdleTen);
        private static readonly Point default_StaffIdleEleven = new Point("Espera de funcionários XI",
            new Vector3(361.974f, -1396.411f, 32.505f), 79.7f, animationOptions: StandingIdles);
        private Point StaffIdleEleven => HospitalLayoutBindings.Resolve(configuredLayout, "staff.StaffIdleEleven", default_StaffIdleEleven);
        private static readonly Point default_StaffIdleTwelve = new Point("Espera de funcionários XII",
            new Vector3(360.929f, -1395.867f, 32.505f), 168.0f, animationOptions: StandingIdles);
        private Point StaffIdleTwelve => HospitalLayoutBindings.Resolve(configuredLayout, "staff.StaffIdleTwelve", default_StaffIdleTwelve);
        private static readonly Point default_StaffIdleThirteen = new Point("Espera de funcionários XIII",
            new Vector3(356.473f, -1401.265f, 32.505f), 223.8f, animationOptions: StandingIdles);
        private Point StaffIdleThirteen => HospitalLayoutBindings.Resolve(configuredLayout, "staff.StaffIdleThirteen", default_StaffIdleThirteen);
        private static readonly Point default_StaffLean = new Point("Lean de funcionários",
            new Vector3(358.547f, -1399.434f, 32.505f), 227.7f, animationOptions: LeanAndStandingIdles);
        private Point StaffLean => HospitalLayoutBindings.Resolve(configuredLayout, "staff.StaffLean", default_StaffLean);
        private static readonly Point default_GeneralIdleOne = new Point("Espera geral I",
            new Vector3(354.987f, -1389.733f, 32.505f), 1.5f, animationOptions: StandingIdles);
        private Point GeneralIdleOne => HospitalLayoutBindings.Resolve(configuredLayout, "staff.GeneralIdleOne", default_GeneralIdleOne);
        private static readonly Point default_GeneralIdleTwo = new Point("Espera geral II",
            new Vector3(356.303f, -1388.043f, 32.505f), 88.2f, animationOptions: StandingIdles);
        private Point GeneralIdleTwo => HospitalLayoutBindings.Resolve(configuredLayout, "staff.GeneralIdleTwo", default_GeneralIdleTwo);
        private static readonly (string Dictionary, string Clip, int Duration, bool Loop)[] PatientSeatAnimations =
            WaitingRoom.SeatedPoses.Select(pose => (pose.Dictionary, pose.Clip, 6000, true)).ToArray();
        private static readonly Point default_PatientSeatOne = PatientSeat("Assento de pacientes I",
            new Vector3(359.802f, -1406.081f, 31.955f), 48.3f);
        private Point PatientSeatOne => HospitalLayoutBindings.Resolve(configuredLayout, "staff.PatientSeatOne", default_PatientSeatOne);
        private static readonly Point default_PatientSeatTwo = PatientSeat("Assento de pacientes II",
            new Vector3(363.613f, -1401.591f, 31.955f), 46.6f);
        private Point PatientSeatTwo => HospitalLayoutBindings.Resolve(configuredLayout, "staff.PatientSeatTwo", default_PatientSeatTwo);
        private static readonly Point default_PatientSeatThree = PatientSeat("Assento de pacientes III",
            new Vector3(370.567f, -1421.237f, 31.955f), 56.3f);
        private Point PatientSeatThree => HospitalLayoutBindings.Resolve(configuredLayout, "staff.PatientSeatThree", default_PatientSeatThree);
        private static readonly Point default_PatientSeatSeven = PatientSeat("Assento de pacientes VII",
            new Vector3(361.650f, -1384.607f, 31.955f), 229.6f);
        private Point PatientSeatSeven => HospitalLayoutBindings.Resolve(configuredLayout, "staff.PatientSeatSeven", default_PatientSeatSeven);
        private static readonly Point default_PatientSeatEight = PatientSeat("Assento de pacientes VIII",
            new Vector3(365.636f, -1387.561f, 31.955f), 46.9f);
        private Point PatientSeatEight => HospitalLayoutBindings.Resolve(configuredLayout, "staff.PatientSeatEight", default_PatientSeatEight);
        private static readonly Point default_PatientSeatNine = PatientSeat("Assento de pacientes IX",
            new Vector3(361.935f, -1389.761f, 31.941f), 320.7f);
        private Point PatientSeatNine => HospitalLayoutBindings.Resolve(configuredLayout, "staff.PatientSeatNine", default_PatientSeatNine);
        private static readonly Point default_PatientSeatTen = PatientSeat("Assento de pacientes X",
            new Vector3(357.121f, -1383.918f, 31.955f), 231.0f);
        private Point PatientSeatTen => HospitalLayoutBindings.Resolve(configuredLayout, "staff.PatientSeatTen", default_PatientSeatTen);
        private static readonly Point default_PatientIdle = new Point("Espera em pé de pacientes",
            new Vector3(355.464f, -1396.974f, 32.505f), 227.6f, animationOptions: StandingIdles);
        private Point PatientIdle => HospitalLayoutBindings.Resolve(configuredLayout, "staff.PatientIdle", default_PatientIdle);

        private readonly HospitalPath path = new HospitalPath();
        private readonly (Point[] Patient, Point[] General) upstairsAnchors;
        internal HospitalPath Path => path;
        internal HospitalExamRoutes ExamRoutes { get; }
        internal HospitalUpperFloor UpperFloor { get; } = new HospitalUpperFloor();

        internal HospitalStaffRoutes(HospitalLayout layout)
        {
            Configure(layout);
            path.Routes = this;
            path.UseLayout(configuredLayout);
            if (configuredLayout?.Layout == "configured-v1")
            {
                ConnectConfiguredEntry(PatientSpawn);
                ConnectConfiguredEntry(HospitalDoor);
                ConnectConfiguredEntry(HospitalDoorInside);
                ConnectConfiguredEntry(Reception);
                path.ConnectLayoutAnchors(PatientSpawn, HospitalDoor);
                path.ConnectLayoutAnchors(HospitalDoor, HospitalDoorInside);
                path.ConnectLayoutAnchors(HospitalDoorInside, Reception);
                upstairsAnchors = (Patient: Array.Empty<Point>(), General: Array.Empty<Point>());
                ExamRoutes = new HospitalExamRoutes(configuredLayout, path, null, null);
                return;
            }
            ConnectBothWays(PatientSpawn, HospitalDoor);
            ConnectBothWays(HospitalDoor, HospitalDoorInside);
            ConnectBothWays(HospitalDoorInside, Reception);
            ConnectBothWays(ReceptionFront, PatientArrivalIdle);
            ConnectBothWays(DiagnosticOne, DiagnosticOneHallTurn);
            ConnectBothWays(DiagnosticOne, DiagnosticTwo);
            ConnectBothWays(DiagnosticOneHallTurn, Junction);
            ConnectBothWays(Junction, Reception);
            ConnectBothWays(Reception, GroundFloorElevator);
            ConnectBothWays(GroundFloorElevator, StairwayOne);
            ConnectBothWays(StairwayOne, StairBottom);
            upstairsAnchors = UpperFloor.Connect(path, StairBottom, PatientSeat, StandingIdles);
            ConnectBothWays(Reception, ReceptionFront);
            ConnectBothWays(ReceptionFront, PatientIdle);
            ConnectBothWays(ReceptionFront, WardAFront);
            ConnectBothWays(WardAFront, DoctorAReception);
            ConnectBothWays(DoctorAReception, DoctorAFront);
            ConnectBothWays(DoctorAFront, DoctorACenter);
            ConnectBothWays(DoctorACenter, DoctorASeatApproach);
            ConnectBothWays(DoctorACenter, DoctorAIdle);
            ConnectBothWays(WardAFront, WardACorridor);
            ConnectBothWays(WardACorridor, WardBCorridorDoor);
            ConnectBothWays(WardBCorridorDoor, WardCCorridorDoor);
            ConnectBothWays(WardCCorridorDoor, RecoveryCorridorDoor);
            ConnectBothWays(RecoveryCorridorDoor, RecoveryCenter);
            ConnectBothWays(RecoveryCenter, RecoveryAnchor);
            ConnectBothWays(RecoveryCorridorDoor, WardDCorridorDoor);
            ConnectBothWays(WardDCorridorDoor, DiagnosticTwo);
            ConnectBothWays(DiagnosticTwo, General);
            ConnectBothWays(General, Reception);
            ConnectBothWays(Reception, SodaMachineOne);
            ConnectBothWays(Reception, SodaMachineTwo);
            ConnectBothWays(Reception, StaffIdleOne);
            ConnectBothWays(Reception, StaffIdleTwo);
            ConnectBothWays(WardAFront, StaffIdleFour);
            ConnectBothWays(RecoveryCenter, StaffIdleFive);
            ConnectBothWays(RecoveryCenter, StaffIdleSix);
            ConnectBothWays(RecoveryCenter, StaffIdleSeven);
            ConnectBothWays(WardCCorridorDoor, StaffIdleEight);
            ConnectBothWays(WardBCorridorDoor, StaffIdleNine);
            ConnectBothWays(WardACorridor, StaffIdleTen);
            ConnectBothWays(WardACorridor, StaffIdleEleven);
            ConnectBothWays(WardACorridor, StaffIdleTwelve);
            ConnectBothWays(ReceptionFront, StaffIdleThirteen);
            ConnectBothWays(WardACorridor, StaffLean);
            ConnectBothWays(WardAFront, GeneralIdleOne);
            ConnectBothWays(WardAFront, GeneralIdleTwo);
            ConnectBothWays(Junction, PatientSeatOne);
            ConnectBothWays(WardACorridor, PatientSeatTwo);
            ConnectBothWays(DiagnosticTwo, PatientSeatThree);
            ConnectBothWays(DoctorAFront, PatientSeatSeven);
            ConnectBothWays(DoctorACenter, PatientSeatEight);
            ConnectBothWays(DoctorAReception, PatientSeatNine);
            ConnectBothWays(DoctorAReception, PatientSeatTen);
            ExamRoutes = new HospitalExamRoutes(configuredLayout, path, WardCCorridorDoor, WardBCorridorDoor);
        }

        private void ConnectConfiguredEntry(Point anchor)
        {
            Point waypoint = path.FindNearestWaypoint(anchor.Position);
            if (waypoint != null)
                path.ConnectLayoutAnchors(anchor, waypoint);
        }

        internal (Point Access, Point Chair) AddConsultationAccess(int index, Vector3 position, float heading,
            (Vector3 Position, float Heading) inside)
        {
            var door = new Point("Acesso da cadeira " + index, inside.Position, inside.Heading);
            double radians = heading * Math.PI / 180;
            var approach = new Vector3(position.X - (float)Math.Sin(radians) * 0.65f,
                position.Y + (float)Math.Cos(radians) * 0.65f, inside.Position.Z);
            var chair = new Point("Cadeira da consulta " + index, approach, heading, passingDistance: 1.8f);
            ConnectBothWays(DiagnosticCorridor(index), door);
            return (door, chair);
        }

        internal Point AddDoctorWorkAccess(int index, Vector3 position, float heading, Point door)
        {
            var computer = new Point("Acesso do computador " + index, position, heading, passingDistance: 1.2f);
            ConnectBothWays(door, computer);
            return computer;
        }

        internal Point AddWardBedAccess(string name, Vector3 approach, float heading)
        {
            var bed = new Point("Aproximação da " + name, approach, heading);
            if (configuredLayout?.Layout == "configured-v1")
            {
                Point access = path.FindNearestWaypoint(approach);
                if (access == null)
                    access = Reception;
                ConnectBothWays(access, bed);
            }
            else ConnectBothWays(RecoveryCenter, bed);
            return bed;
        }

        internal Point AddWaitingPlace(int index, Vector3 position, float heading, bool standing)
        {
            double radians = heading * Math.PI / 180;
            var approach = new Vector3(position.X - (float)Math.Sin(radians) * 0.65f,
                position.Y + (float)Math.Cos(radians) * 0.65f, Reception.Position.Z);
            var place = new Point((standing ? "Aproximação do ponto de espera em pé " : "Aproximação do assento de espera ") +
                (index + 1), approach, heading);
            Point access;
            if (configuredLayout?.Layout == "configured-v1")
            {
                access = path.FindNearestWaypoint(approach);
                if (access == null)
                    access = Reception;
            }
            else
            {
                access = (approach - Reception.Position).LengthSquared() < (approach - ReceptionFront.Position).LengthSquared()
                    ? Reception : ReceptionFront;
            }
            ConnectBothWays(access, place);
            return place;
        }

        internal Point AddDiagnosticTransferAccess(int roomIndex, string name, Vector3 table, Vector3 tableExit, float heading,
            (Vector3 Position, float Heading) inside)
        {
            var start = new Point("Maca da " + name, new Vector3(table.X, table.Y, tableExit.Z), heading);
            var exit = new Point("Aproximação da maca da " + name, tableExit, heading, passingDistance: 1f);
            var roomExit = new Point("Saída da " + name, inside.Position, inside.Heading, passingDistance: 1.1f);
            ConnectBothWays(start, exit);
            ConnectBothWays(exit, roomExit);
            ConnectBothWays(roomExit, DiagnosticCorridor(roomIndex));
            return start;
        }

        internal AmbientPopulation CreatePopulation(PopulationSettings settings, StaffRoster roster = null)
        {
            if (configuredLayout?.Layout == "configured-v1")
            {
                var resolved = new Dictionary<Point, Point>();
                Point[] Bind(IEnumerable<Point> anchors) => anchors.Select(anchor =>
                {
                    if (resolved.TryGetValue(anchor, out Point existing)) return existing;
                    Point access = path.FindNearestWaypoint(anchor.Position);
                    if (access == null) return null;
                    var animation = WaitingRoom.ReceptionStandingIdle;
                    var idle = new Point(anchor.Name, anchor.Position, anchor.Heading,
                        animation: (animation.Dictionary, animation.Clip, 12000, true));
                    ConnectBothWays(access, idle);
                    resolved.Add(anchor, idle);
                    return idle;
                }).Where(anchor => anchor != null).ToArray();
                Point[] professionals = Bind(configuredLayout.ProfessionalIdleAnchors);
                Point[] general = Bind(configuredLayout.GeneralIdleAnchors);
                Game.LogTrivial("[Lumen Santé] Idles " + configuredLayout.Id + ": " + professionals.Length +
                    " profissionais; " + general.Length + " gerais.");
                return new AmbientPopulation(path, settings, professionals, general, professionals, general, roster);
            }
            var publicAnchors = new[] { SodaMachineOne, SodaMachineTwo, GeneralIdleOne, GeneralIdleTwo }
                .Concat(upstairsAnchors.General).ToArray();
            var staffAnchors = new[] { DoctorASeatApproach, RecoveryAnchor,
                StaffIdleOne, StaffIdleTwo, StaffIdleFour, StaffIdleFive, StaffIdleSix, StaffIdleSeven,
                StaffIdleEight, StaffIdleNine, StaffIdleTen, StaffIdleEleven, StaffIdleTwelve, StaffIdleThirteen,
                StaffLean, DoctorAIdle, UpperFloor.OfficeTwoStaffSeat };
            Point[] staffDestinations = staffAnchors.Concat(publicAnchors).ToArray();
            Point[] patientAnchors = new[] { PatientSeatOne, PatientSeatTwo, PatientSeatThree,
                PatientSeatSeven, PatientSeatEight, PatientSeatNine,
                PatientSeatTen, PatientIdle }.Concat(upstairsAnchors.Patient).ToArray();
            Point[] patientDestinations = patientAnchors.Concat(publicAnchors).ToArray();

            var staffStarts = new[] { DoctorASeatApproach, UpperFloor.OfficeTwoStaffSeat,
                StaffIdleOne, StaffIdleTwo, StaffIdleFour, DoctorAIdle };
            var patientStarts = new[] { SodaMachineOne, SodaMachineTwo, GeneralIdleOne, GeneralIdleTwo,
                PatientSeatOne, PatientSeatTwo }.Concat(upstairsAnchors.Patient.Where((point, index) => index % 4 == 0));
            return new AmbientPopulation(path, settings, staffDestinations, patientDestinations,
                staffStarts.Concat(staffAnchors).Distinct().ToArray(),
                patientStarts.Concat(patientAnchors).Distinct().ToArray(), roster);
        }

        private static Point PatientSeat(string name, Vector3 position, float heading) =>
            Point.Seated(name, position, heading, PatientSeatAnimations);

        private void ConnectBothWays(Point first, Point second) => path.ConnectBothWays(first, second);
    }
}
