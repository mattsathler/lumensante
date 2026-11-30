using System;
using System.Linq;
using System.Collections.Generic;
using Rage;
using lumen_sante.Clinical;
using lumen_sante.Interface;
using Point = lumen_sante.Gameplay.HospitalPath.Point;

namespace lumen_sante.Gameplay
{
    internal sealed class HospitalExamRoutes
    {
        private HospitalLayout configuredLayout;
        internal void Configure(HospitalLayout layout) { configuredLayout = layout; }
        private static IReadOnlyDictionary<string, Point> BaseDefaultPoints => new Dictionary<string, Point>
        {
            { "exam.ExamDoor", default_ExamDoor },
            { "exam.ExamHall", default_ExamHall },
            { "exam.MriCenter", default_MriCenter },
            { "exam.MriStaffRoom", default_MriStaffRoom },
            { "exam.XRayCenter", default_XRayCenter },
            { "exam.XRayStaffRoom", default_XRayStaffRoom },
            { "exam.LabHall", default_LabHall },
            { "exam.LabDoor", default_LabDoor }
        };

        internal sealed class Station
        {
            internal Station(Point access, Vector3 position, float heading, string dictionary, string clip, bool elevated)
            {
                Position = position;
                Heading = heading;
                Dictionary = dictionary;
                Clip = clip;
                Elevated = elevated;
                Vector3 atFloor = new Vector3(position.X, position.Y, access.Position.Z);
                Vector3 towardAccess = access.Position - atFloor;
                float distance = (float)Math.Sqrt(towardAccess.LengthSquared());
                Vector3 approach = elevated && distance > 0f
                    ? atFloor + towardAccess * Math.Min(1f, 0.65f / distance) : position;
                Approach = new Point("Posto de exame a partir de " + access.Name, approach, heading, passingDistance: 1f);
            }

            internal Point Approach { get; }
            internal Vector3 Position { get; }
            internal float Heading { get; }
            internal string Dictionary { get; }
            internal string Clip { get; }
            internal bool Elevated { get; }
        }

        private static readonly Point default_ExamDoor = new Point("Porta da sala de exames",
            new Vector3(378.919f, -1410.975f, 32.505f), 222.9f, isDoor: true);
        private Point ExamDoor => HospitalLayoutBindings.Resolve(configuredLayout, "exam.ExamDoor", default_ExamDoor);
        private static readonly Point default_ExamHall = new Point("Acesso às salas de exames",
            new Vector3(383.387f, -1415.238f, 32.505f), 236.1f, passingDistance: 1.3f);
        private Point ExamHall => HospitalLayoutBindings.Resolve(configuredLayout, "exam.ExamHall", default_ExamHall);
        private static readonly Point default_MriCenter = new Point("Centro da sala de MRI",
            new Vector3(379.003f, -1419.033f, 32.505f), 321.3f);
        private Point MriCenter => HospitalLayoutBindings.Resolve(configuredLayout, "exam.MriCenter", default_MriCenter);
        private static readonly Point default_MriStaffRoom = new Point("Sala do funcionário da MRI",
            new Vector3(381.519f, -1420.748f, 32.505f), 236.1f, passingDistance: 1.3f);
        private Point MriStaffRoom => HospitalLayoutBindings.Resolve(configuredLayout, "exam.MriStaffRoom", default_MriStaffRoom);
        private static readonly Point default_XRayCenter = new Point("Centro da sala de Raio X",
            new Vector3(386.976f, -1410.059f, 32.505f), 139.4f);
        private Point XRayCenter => HospitalLayoutBindings.Resolve(configuredLayout, "exam.XRayCenter", default_XRayCenter);
        private static readonly Point default_XRayStaffRoom = new Point("Sala do funcionário do Raio X",
            new Vector3(388.768f, -1412.180f, 32.505f), 29.7f, passingDistance: 1.3f);
        private Point XRayStaffRoom => HospitalLayoutBindings.Resolve(configuredLayout, "exam.XRayStaffRoom", default_XRayStaffRoom);
        private static readonly Point default_LabHall = new Point("Ward B, corredor do laboratório",
            new Vector3(379.354f, -1397.002f, 32.505f), 313.8f);
        private Point LabHall => HospitalLayoutBindings.Resolve(configuredLayout, "exam.LabHall", default_LabHall);
        private static readonly Point default_LabDoor = new Point("Porta do laboratório",
            new Vector3(387.686f, -1404.324f, 32.506f), 213.1f, isDoor: true);
        private Point LabDoor => HospitalLayoutBindings.Resolve(configuredLayout, "exam.LabDoor", default_LabDoor);

        private static IReadOnlyDictionary<string, Point> StationDefaults => new Dictionary<string, Point>
        {
            { "exam.station.mriStaff", new Point("mriStaff", new Vector3(382.263f, -1419.044f, 32.105f), 33.2f) },
            { "exam.station.mriPatient", new Point("mriPatient", new Vector3(378.795f, -1416.209f, 33.349f), 228.7f) },
            { "exam.station.xRayStaff", new Point("xRayStaff", new Vector3(387.343f, -1413.120f, 32.155f), 36.4f) },
            { "exam.station.xRayPatient", new Point("xRayPatient", new Vector3(383.950f, -1410.430f, 33.127f), 229.8f) },
            { "exam.station.laboratory", new Point("laboratory", new Vector3(386.635f, -1407.183f, 32.505f), 233.8f) }
        };
        internal static IReadOnlyDictionary<string, Point> DefaultPoints => BaseDefaultPoints.Concat(StationDefaults).ToDictionary(item => item.Key, item => item.Value);
        private Point StationPoint(string name) => HospitalLayoutBindings.Resolve(configuredLayout,
            "exam.station." + name, StationDefaults["exam.station." + name]);
        private readonly Station mriStaff;
        private readonly Station mriPatient;
        private readonly Station xRayStaff;
        private readonly Station xRayPatient;
        private readonly Station laboratory;

        internal HospitalExamRoutes(HospitalLayout layout, HospitalPath path, Point examAccess, Point labAccess)
        {
            Configure(layout);
            if (configuredLayout?.Layout == "configured-v1")
            {
                // Configurable hospitals use only stations that have been calibrated for their layout.
                // Until MRI and X-ray bindings are added to the runtime, those stations remain unavailable.
                mriStaff = mriPatient = xRayStaff = xRayPatient = null;
                HospitalPath.Point table = configuredLayout.LaboratoryAnchors.FirstOrDefault();
                HospitalPath.Point access = table == null ? null : path.FindNearestWaypoint(table.Position);
                if (table != null && access != null)
                {
                    laboratory = new Station(access, table.Position, table.Heading,
                        "missfbi5ig_20b", "do_experiment_idle_scientist", elevated: false);
                    path.ConnectBothWays(access, laboratory.Approach);
                }
            }
            else
            {
                mriStaff = Computer(MriStaffRoom, StationPoint("mriStaff").Position, StationPoint("mriStaff").Heading);
                mriPatient = Table(MriCenter, StationPoint("mriPatient").Position, StationPoint("mriPatient").Heading);
                xRayStaff = Computer(XRayStaffRoom, StationPoint("xRayStaff").Position, StationPoint("xRayStaff").Heading);
                xRayPatient = Table(XRayCenter, StationPoint("xRayPatient").Position, StationPoint("xRayPatient").Heading);
                path.ConnectBothWays(examAccess, ExamDoor);
                path.ConnectBothWays(ExamDoor, ExamHall);
                path.ConnectBothWays(ExamHall, MriCenter);
                path.ConnectBothWays(MriCenter, MriStaffRoom);
                path.ConnectBothWays(MriCenter, mriPatient.Approach);
                path.ConnectBothWays(MriStaffRoom, mriStaff.Approach);
                path.ConnectBothWays(ExamHall, XRayCenter);
                path.ConnectBothWays(XRayCenter, XRayStaffRoom);
                path.ConnectBothWays(XRayCenter, xRayPatient.Approach);
                path.ConnectBothWays(XRayStaffRoom, xRayStaff.Approach);
                laboratory = new Station(LabDoor, StationPoint("laboratory").Position,
                    StationPoint("laboratory").Heading, "missfbi5ig_20b", "do_experiment_idle_scientist", elevated: false);
                path.ConnectBothWays(labAccess, LabHall);
                path.ConnectBothWays(LabHall, LabDoor);
                path.ConnectBothWays(LabDoor, laboratory.Approach);
            }
        }

        internal (Station Staff, Station Patient) For(ExamKind kind)
        {
            switch (kind)
            {
                case ExamKind.Mri: return (mriStaff, mriPatient);
                case ExamKind.XRay: return (xRayStaff, xRayPatient);
                case ExamKind.Laboratory: return (laboratory, null);
                default: return (null, null);
            }
        }

        private static Station Computer(Point access, Vector3 position, float heading) =>
            new Station(access, position, heading, HospitalComputer.ComputerAnimation, HospitalComputer.ComputerClip, elevated: true);

        private static Station Table(Point access, Vector3 position, float heading) =>
            new Station(access, position, heading, BedAnimations.Lounger.Dictionary, BedAnimations.Lounger.Clip, elevated: true);
    }
}
