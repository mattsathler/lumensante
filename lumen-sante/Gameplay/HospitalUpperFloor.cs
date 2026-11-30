using System;
using System.Collections.Generic;
using System.Linq;
using Rage;
using Point = lumen_sante.Gameplay.HospitalPath.Point;

namespace lumen_sante.Gameplay
{
    internal sealed class HospitalUpperFloor
    {
        private HospitalLayout configuredLayout;
        internal void Configure(HospitalLayout layout) { configuredLayout = layout; }
        private static IReadOnlyDictionary<string, Point> BaseDefaultPoints => new Dictionary<string, Point>
        {
            { "upper.FirstLanding", default_FirstLanding },
            { "upper.LandingCorner", default_LandingCorner },
            { "upper.StairTop", default_StairTop },
            { "upper.CanteenReception", default_CanteenReception },
            { "upper.CanteenReceptionTwo", default_CanteenReceptionTwo },
            { "upper.WardA", default_WardA },
            { "upper.BoxesJunctionOne", default_BoxesJunctionOne },
            { "upper.RoomOneDoor", default_RoomOneDoor },
            { "upper.RoomTwoDoor", default_RoomTwoDoor },
            { "upper.RoomThreeDoor", default_RoomThreeDoor },
            { "upper.BoxesJunctionTwo", default_BoxesJunctionTwo },
            { "upper.WardB", default_WardB },
            { "upper.BoxesJunctionThree", default_BoxesJunctionThree },
            { "upper.RoomFourDoor", default_RoomFourDoor },
            { "upper.OfficeTwoDoor", default_OfficeTwoDoor },
            { "upper.OfficeTwoCenter", default_OfficeTwoCenter },
            { "upper.OfficeTwoStaffSeat", default_OfficeTwoStaffSeat },
            { "upper.BoxesJunctionFour", default_BoxesJunctionFour },
            { "upper.Canteen", default_Canteen }
        };

        private static readonly Point default_FirstLanding = new Point("Primeiro vão da escada",
            new Vector3(344.190f, -1417.175f, 34.609f), 217.9f, passingDistance: 0.9f);
        private Point FirstLanding => HospitalLayoutBindings.Resolve(configuredLayout, "upper.FirstLanding", default_FirstLanding);
        private static readonly Point default_LandingCorner = new Point("Primeiro vão, segunda esquina",
            new Vector3(346.422f, -1414.841f, 34.612f), 50.4f, passingDistance: 0.9f);
        private Point LandingCorner => HospitalLayoutBindings.Resolve(configuredLayout, "upper.LandingCorner", default_LandingCorner);
        private static readonly Point default_StairTop = new Point("Pé da escada no segundo andar",
            new Vector3(341.854f, -1410.731f, 36.517f), 47.9f, passingDistance: 0.9f);
        private Point StairTop => HospitalLayoutBindings.Resolve(configuredLayout, "upper.StairTop", default_StairTop);
        private static readonly Point default_CanteenReception = new Point("Recepção da cantina",
            new Vector3(345.098f, -1405.945f, 36.516f), 318.1f);
        private Point CanteenReception => HospitalLayoutBindings.Resolve(configuredLayout, "upper.CanteenReception", default_CanteenReception);
        private static readonly Point default_CanteenReceptionTwo = new Point("Recepção da cantina II",
            new Vector3(347.359f, -1403.481f, 36.516f), 320.3f);
        private Point CanteenReceptionTwo => HospitalLayoutBindings.Resolve(configuredLayout, "upper.CanteenReceptionTwo", default_CanteenReceptionTwo);
        private static readonly Point default_WardA = new Point("Ward A do segundo andar",
            new Vector3(349.263f, -1401.853f, 36.516f), 220.5f);
        private Point WardA => HospitalLayoutBindings.Resolve(configuredLayout, "upper.WardA", default_WardA);
        private static readonly Point default_BoxesJunctionOne = new Point("Bifurcação I dos boxes",
            new Vector3(356.296f, -1407.469f, 36.516f), 197.6f);
        private Point BoxesJunctionOne => HospitalLayoutBindings.Resolve(configuredLayout, "upper.BoxesJunctionOne", default_BoxesJunctionOne);
        private static readonly Point default_RoomOneDoor = new Point("Porta Room I",
            new Vector3(359.522f, -1410.102f, 36.516f), 206.0f, isDoor: true);
        private Point RoomOneDoor => HospitalLayoutBindings.Resolve(configuredLayout, "upper.RoomOneDoor", default_RoomOneDoor);
        private static readonly Point default_RoomTwoDoor = new Point("Porta Room II",
            new Vector3(363.528f, -1413.817f, 36.516f), 230.0f, isDoor: true);
        private Point RoomTwoDoor => HospitalLayoutBindings.Resolve(configuredLayout, "upper.RoomTwoDoor", default_RoomTwoDoor);
        private static readonly Point default_RoomThreeDoor = new Point("Porta Room III",
            new Vector3(367.994f, -1417.577f, 36.516f), 228.6f, isDoor: true);
        private Point RoomThreeDoor => HospitalLayoutBindings.Resolve(configuredLayout, "upper.RoomThreeDoor", default_RoomThreeDoor);
        private static readonly Point default_BoxesJunctionTwo = new Point("Bifurcação II dos boxes",
            new Vector3(369.908f, -1419.224f, 36.516f), 225.9f);
        private Point BoxesJunctionTwo => HospitalLayoutBindings.Resolve(configuredLayout, "upper.BoxesJunctionTwo", default_BoxesJunctionTwo);
        private static readonly Point default_WardB = new Point("Ward B do segundo andar",
            new Vector3(375.827f, -1411.906f, 36.516f), 310.0f);
        private Point WardB => HospitalLayoutBindings.Resolve(configuredLayout, "upper.WardB", default_WardB);
        private static readonly Point default_BoxesJunctionThree = new Point("Bifurcação III dos boxes",
            new Vector3(378.344f, -1408.410f, 36.516f), 321.6f);
        private Point BoxesJunctionThree => HospitalLayoutBindings.Resolve(configuredLayout, "upper.BoxesJunctionThree", default_BoxesJunctionThree);
        private static readonly Point default_RoomFourDoor = new Point("Porta Room IV",
            new Vector3(369.996f, -1402.104f, 36.516f), 37.8f, isDoor: true);
        private Point RoomFourDoor => HospitalLayoutBindings.Resolve(configuredLayout, "upper.RoomFourDoor", default_RoomFourDoor);
        private static readonly (Point Door, Point Center)[] default_InpatientAccess =
        {
            (default_RoomOneDoor, new Point("Centro Room I", new Vector3(355.652f, -1414.844f, 36.516f), 140.8f)),
            (default_RoomTwoDoor, new Point("Centro Room II", new Vector3(360.643f, -1418.881f, 36.516f), 145.8f)),
            (default_RoomThreeDoor, new Point("Centro Room III", new Vector3(365.263f, -1422.010f, 36.516f), 133.7f)),
            (default_RoomFourDoor, new Point("Centro Room IV", new Vector3(372.902f, -1397.994f, 36.516f), 317.6f))
        };
        private static readonly Point default_OfficeTwoDoor = new Point("Porta Office II",
            new Vector3(366.954f, -1398.940f, 36.516f), 71.3f, isDoor: true);
        private Point OfficeTwoDoor => HospitalLayoutBindings.Resolve(configuredLayout, "upper.OfficeTwoDoor", default_OfficeTwoDoor);
        private static readonly Point default_OfficeTwoCenter = new Point("Centro do Office II",
            new Vector3(365.015f, -1401.961f, 36.516f), 148.6f);
        private Point OfficeTwoCenter => HospitalLayoutBindings.Resolve(configuredLayout, "upper.OfficeTwoCenter", default_OfficeTwoCenter);
        private static readonly Point default_OfficeTwoStaffSeat = Point.Seated("Assento de funcionários do Office II",
            new Vector3(363.401f, -1404.274f, 36.016f), 322.6f,
            new[] { (HospitalShift.PatientChairAnimation, HospitalShift.PatientChairClip, 6000, true) });
        internal Point OfficeTwoStaffSeat => HospitalLayoutBindings.Resolve(configuredLayout, "upper.OfficeTwoStaffSeat", default_OfficeTwoStaffSeat);
        private static readonly Point default_BoxesJunctionFour = new Point("Bifurcação IV dos boxes",
            new Vector3(364.933f, -1397.326f, 36.516f), 11.0f);
        private Point BoxesJunctionFour => HospitalLayoutBindings.Resolve(configuredLayout, "upper.BoxesJunctionFour", default_BoxesJunctionFour);
        private static readonly Point default_Canteen = new Point("Cantina",
            new Vector3(358.081f, -1391.967f, 36.516f), 7.1f);
        private Point Canteen => HospitalLayoutBindings.Resolve(configuredLayout, "upper.Canteen", default_Canteen);

        private static readonly (Point Access, Vector3 Position, float Heading)[] default_PatientSeats =
        {
            (default_CanteenReception, new Vector3(344.407f, -1403.360f, 35.966f), 135.4f),
            (default_CanteenReception, new Vector3(343.907f, -1403.010f, 35.966f), 144.4f),
            (default_CanteenReception, new Vector3(343.357f, -1402.510f, 35.966f), 144.4f),
            (default_CanteenReception, new Vector3(342.957f, -1402.109f, 35.966f), 144.4f),
            (default_CanteenReception, new Vector3(342.557f, -1401.759f, 35.966f), 144.4f),
            (default_CanteenReceptionTwo, new Vector3(346.506f, -1401.659f, 35.966f), 144.4f),
            (default_CanteenReceptionTwo, new Vector3(346.106f, -1401.258f, 35.966f), 144.4f),
            (default_CanteenReceptionTwo, new Vector3(345.107f, -1400.458f, 35.966f), 144.4f),
            (default_CanteenReceptionTwo, new Vector3(344.707f, -1400.157f, 35.966f), 144.4f),
            (default_BoxesJunctionOne, new Vector3(355.715f, -1410.162f, 35.998f), 325.7f),
            (default_BoxesJunctionOne, new Vector3(356.115f, -1410.563f, 35.998f), 325.7f),
            (default_RoomThreeDoor, new Vector3(364.429f, -1417.399f, 35.966f), 330.2f),
            (default_RoomThreeDoor, new Vector3(364.829f, -1417.750f, 35.966f), 330.2f),
            (default_RoomThreeDoor, new Vector3(365.229f, -1418.100f, 35.966f), 330.2f),
            (default_BoxesJunctionTwo, new Vector3(368.905f, -1421.389f, 36.016f), 328.6f),
            (default_OfficeTwoCenter, new Vector3(364.687f, -1402.409f, 36.016f), 137.7f)
        };

        private static readonly (Point Access, Vector3 Position, float Heading)[] default_PatientIdles =
        {
            (default_WardA, new Vector3(348.431f, -1397.629f, 36.520f), 38.4f),
            (default_WardA, new Vector3(350.731f, -1397.100f, 36.520f), 230.3f),
            (default_Canteen, new Vector3(351.542f, -1393.180f, 36.520f), 1.3f),
            (default_Canteen, new Vector3(352.623f, -1392.136f, 36.520f), 64.3f),
            (default_CanteenReceptionTwo, new Vector3(347.809f, -1404.204f, 36.516f), 44.1f),
            (default_WardA, new Vector3(354.226f, -1398.080f, 36.516f), 43.4f)
        };

        private static readonly (Point Access, Vector3 Position, float Heading)[] default_GeneralIdles =
        {
            (default_Canteen, new Vector3(359.974f, -1390.333f, 36.516f), 139.1f),
            (default_BoxesJunctionFour, new Vector3(361.107f, -1396.867f, 36.516f), 319.0f)
        };

        private static IEnumerable<KeyValuePair<string, Point>> ExtraDefaults(string name, (Point Access, Vector3 Position, float Heading)[] values) =>
            values.Select((item, index) => new KeyValuePair<string, Point>("upper." + name + "." + index,
                new Point(name + " " + index, item.Position, item.Heading)));
        internal static IReadOnlyDictionary<string, Point> DefaultPoints => BaseDefaultPoints
            .Concat(default_InpatientAccess.Select((item, index) =>
                new KeyValuePair<string, Point>("upper.InpatientAccess." + index, item.Center)))
            .Concat(ExtraDefaults("PatientSeats", default_PatientSeats))
            .Concat(ExtraDefaults("PatientIdles", default_PatientIdles))
            .Concat(ExtraDefaults("GeneralIdles", default_GeneralIdles)).ToDictionary(item => item.Key, item => item.Value);
        private (Point Access, Vector3 Position, float Heading)[] ResolvePlaces(string name,
            (Point Access, Vector3 Position, float Heading)[] values) => values.Select((item, index) =>
            {
                Point place = HospitalLayoutBindings.Resolve(configuredLayout, "upper." + name + "." + index,
                    new Point(name + " " + index, item.Position, item.Heading));
                string accessKey = BaseDefaultPoints.First(pair => ReferenceEquals(pair.Value, item.Access)).Key;
                Point access = HospitalLayoutBindings.Resolve(configuredLayout, accessKey, item.Access);
                return (access, place.Position, place.Heading);
            }).ToArray();
        private (Point Access, Vector3 Position, float Heading)[] PatientSeats => ResolvePlaces("PatientSeats", default_PatientSeats);
        private (Point Access, Vector3 Position, float Heading)[] PatientIdles => ResolvePlaces("PatientIdles", default_PatientIdles);
        private (Point Access, Vector3 Position, float Heading)[] GeneralIdles => ResolvePlaces("GeneralIdles", default_GeneralIdles);
        internal (Point[] Patient, Point[] General) Connect(HospitalPath path, Point stairBottom,
            Func<string, Vector3, float, Point> createSeat,
            (string Dictionary, string Clip, int Duration, bool Loop)[] standingIdles)
        {
            var waypoints = new[] { stairBottom, FirstLanding, LandingCorner, StairTop, CanteenReception,
                CanteenReceptionTwo, WardA, BoxesJunctionOne, RoomOneDoor, RoomTwoDoor, RoomThreeDoor,
                BoxesJunctionTwo, WardB, BoxesJunctionThree, RoomFourDoor, OfficeTwoDoor, BoxesJunctionFour, Canteen };
            for (int index = 1; index < waypoints.Length; index++)
            {
                path.ConnectBothWays(waypoints[index - 1], waypoints[index]);
            }
            path.ConnectBothWays(OfficeTwoDoor, OfficeTwoCenter);
            path.ConnectBothWays(default_OfficeTwoCenter, OfficeTwoStaffSeat);

            Point CreateIdle(string name, Vector3 position, float heading) =>
                new Point(name, position, heading, animationOptions: standingIdles);

            Point[] seats = ConnectAnchors(path, PatientSeats, "Assento de pacientes do segundo andar", createSeat);
            Point[] patientIdles = ConnectAnchors(path, PatientIdles, "Espera de pacientes do segundo andar", CreateIdle);
            Point[] generalIdles = ConnectAnchors(path, GeneralIdles, "Espera geral do segundo andar", CreateIdle);
            return (seats.Concat(patientIdles).ToArray(), generalIdles);
        }

        private Point[] ConnectAnchors(HospitalPath path, (Point Access, Vector3 Position, float Heading)[] anchors,
            string label, Func<string, Vector3, float, Point> createAnchor)
        {
            var points = new Point[anchors.Length];
            for (int index = 0; index < anchors.Length; index++)
            {
                var anchor = anchors[index];
                points[index] = createAnchor(label + " " + (index + 1), anchor.Position, anchor.Heading);
                path.ConnectBothWays(anchor.Access, points[index]);
            }
            return points;
        }

        internal Point AddInpatientRoomAccess(HospitalPath path, int index)
        {
            if (configuredLayout?.Layout == "configured-v1")
                return configuredLayout.InpatientRooms[index].InteractionPoint;
            var room = default_InpatientAccess[index];
            string doorKey = BaseDefaultPoints.First(pair => ReferenceEquals(pair.Value, room.Door)).Key;
            Point door = HospitalLayoutBindings.Resolve(configuredLayout, doorKey, room.Door);
            Point center = HospitalLayoutBindings.Resolve(configuredLayout, "upper.InpatientAccess." + index, room.Center);
            path.ConnectBothWays(door, center);
            return center;
        }
    }
}
