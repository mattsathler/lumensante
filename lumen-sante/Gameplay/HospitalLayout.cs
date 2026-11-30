using System;
using System.Collections.Generic;
using System.Linq;
using Rage;
using lumen_sante.Clinical;

namespace lumen_sante.Gameplay
{
    /// <summary>Resolved, immutable physical layout for one configured hospital.</summary>
    internal sealed class HospitalLayout
    {
        internal struct Edge
        {
            internal HospitalPath.Point From { get; }
            internal HospitalPath.Point To { get; }
            internal Edge(HospitalPath.Point from, HospitalPath.Point to) { From = from; To = to; }
        }

        internal sealed class DiagnosticRoom
        {
            internal string Id { get; set; }
            internal string Name { get; set; }
            internal HospitalPath.Point DoctorSeat { get; set; }
            internal float DoctorHeading { get; set; }
            internal HospitalPath.Point DoctorInteraction { get; set; }
            internal HospitalPath.Point PatientSeat { get; set; }
            internal float PatientHeading { get; set; }
            internal HospitalPath.Point Table { get; set; }
            internal float TableHeading { get; set; }
            internal HospitalPath.Point TableExit { get; set; }
            internal HospitalPath.Point[] Route { get; set; }
        }

        internal sealed class InpatientRoom
        {
            internal string Id { get; set; }
            internal string Name { get; set; }
            internal HospitalPath.Point Bed { get; set; }
            internal float Heading { get; set; }
            internal HospitalPath.Point InteractionPoint { get; set; }
            internal InpatientUnit Unit { get; set; }
        }

        private readonly Dictionary<string, HospitalPath.Point> points;
        private readonly Dictionary<string, HospitalPath.Point[]> routes;

        internal string Id { get; }
        internal string Name { get; }
        internal string Layout { get; }
        internal int Version { get; }
        internal int LayoutRevision { get; }
        internal IReadOnlyDictionary<string, HospitalPath.Point> Points => points;
        internal IReadOnlyDictionary<string, HospitalPath.Point[]> Routes => routes;
        internal IReadOnlyList<DiagnosticRoom> DiagnosticRooms { get; }
        internal IReadOnlyList<InpatientRoom> InpatientRooms { get; }
        internal IReadOnlyList<HospitalPath.Point> LaboratoryAnchors { get; }
        internal IReadOnlyList<HospitalPath.Point> ProfessionalIdleAnchors { get; }
        internal IReadOnlyList<HospitalPath.Point> GeneralIdleAnchors { get; }
        internal IEnumerable<Edge> Edges => routes.Values.SelectMany(route =>
            route.Zip(route.Skip(1), (from, to) => new Edge(from, to)));

        private HospitalLayout(HospitalCatalog.Definition definition,
            Dictionary<string, HospitalPath.Point> resolvedPoints,
            Dictionary<string, HospitalPath.Point[]> resolvedRoutes,
            IReadOnlyList<DiagnosticRoom> diagnosticRooms,
            IReadOnlyList<InpatientRoom> inpatientRooms,
            IReadOnlyList<HospitalPath.Point> laboratoryAnchors)
        {
            Id = definition.Id;
            Name = definition.Name;
            Layout = definition.Layout;
            Version = definition.Version;
            LayoutRevision = definition.LayoutRevision;
            points = resolvedPoints;
            routes = resolvedRoutes;
            DiagnosticRooms = diagnosticRooms;
            InpatientRooms = inpatientRooms;
            LaboratoryAnchors = laboratoryAnchors;
            HospitalPath.Point[] IdleAnchors(bool professional) => definition.AnchorGroups
                .Where(group => group.Kind == "idle" && (professional ? group.AllowProfessionals : group.AllowGeneral))
                .Where(group => group.Anchors.TryGetValue("idle", out string key) && resolvedPoints.ContainsKey(key))
                .Select(group => resolvedPoints[group.Anchors["idle"]]).ToArray();
            ProfessionalIdleAnchors = IdleAnchors(true);
            GeneralIdleAnchors = IdleAnchors(false);
        }

        internal HospitalPath.Point GetPoint(string id)
        {
            HospitalPath.Point point;
            if (!points.TryGetValue(id, out point)) throw new KeyNotFoundException("Ponto não cadastrado no hospital " + Id + ": " + id);
            return point;
        }

        internal static HospitalLayout From(HospitalCatalog.Definition definition)
        {
            string error;
            if (!HospitalCatalog.Valid(definition, out error)) throw new ArgumentException("Layout inválido: " + error);
            var resolved = definition.Points.ToDictionary(pair => pair.Key, pair =>
            {
                HospitalCatalog.PointDefinition value = pair.Value;
                var anchor = value.SeatedAnchorX.HasValue
                    ? new Vector3(value.SeatedAnchorX.Value, value.SeatedAnchorY.Value, value.SeatedAnchorZ.Value)
                    : (Vector3?)null;
                return new HospitalPath.Point(value.Name ?? pair.Key,
                    new Vector3(value.X, value.Y, value.Z), value.Heading, value.IsDoor,
                    isCurve: value.IsCurve, seatedAnchor: anchor, passingDistance: value.PassingDistance);
            }, StringComparer.Ordinal);
            var resolvedRoutes = definition.Routes.ToDictionary(pair => pair.Key,
                pair => pair.Value.Select(id => resolved[id]).ToArray(), StringComparer.Ordinal);
            var diagnosticRooms = definition.DiagnosticRooms.Select(room => new DiagnosticRoom
            {
                Id = room.Id, Name = room.Name, DoctorSeat = resolved[room.DoctorSeat], DoctorHeading = room.DoctorHeading,
                DoctorInteraction = resolved[room.DoctorInteraction], PatientSeat = resolved[room.PatientSeat],
                PatientHeading = room.PatientHeading, Table = resolved[room.Table], TableHeading = room.TableHeading,
                TableExit = resolved[room.TableExit], Route = resolvedRoutes[room.Route]
            }).ToList();
            var inpatientRooms = definition.InpatientRooms.Select(room => new InpatientRoom
            {
                Id = room.Id, Name = room.Name, Bed = resolved[room.Bed], Heading = room.Heading,
                InteractionPoint = resolved[room.InteractionPoint], Unit = room.Unit == "ward" ? InpatientUnit.Ward : InpatientUnit.Room
            }).ToList();
            HospitalPath.Point[] pathNodes = resolvedRoutes.Values.SelectMany(route => route).Distinct().ToArray();
            HospitalPath.Point NearestWaypoint(HospitalPath.Point target)
            {
                return pathNodes.Where(point => !point.IsAnchor && !point.SeatedAnchor.HasValue)
                    .OrderBy(point => (point.Position - target.Position).LengthSquared()).FirstOrDefault();
            }
            if (definition.Layout == "configured-v1" && definition.DiagnosticRooms.Count == 0)
            {
                foreach (HospitalCatalog.AnchorGroupDefinition group in definition.AnchorGroups.Where(item => item.Kind == "diagnostic"))
                {
                    if (group.Anchors == null || !group.Anchors.TryGetValue("medicalComputer", out string computerKey) ||
                        !group.Anchors.TryGetValue("patientChair", out string chairKey) ||
                        !group.Anchors.TryGetValue("bed", out string bedKey) ||
                        !resolved.TryGetValue(computerKey, out HospitalPath.Point computer) ||
                        !resolved.TryGetValue(chairKey, out HospitalPath.Point patientChair) ||
                        !resolved.TryGetValue(bedKey, out HospitalPath.Point bed)) continue;
                    HospitalPath.Point roomAccess = NearestWaypoint(patientChair);
                    HospitalPath.Point tableExit = NearestWaypoint(bed);
                    if (roomAccess == null || tableExit == null) continue;
                    diagnosticRooms.Add(new DiagnosticRoom
                    {
                        Id = group.Id,
                        Name = group.Name,
                        DoctorSeat = computer,
                        DoctorHeading = computer.Heading,
                        DoctorInteraction = computer,
                        PatientSeat = patientChair,
                        PatientHeading = patientChair.Heading,
                        Table = bed,
                        TableHeading = bed.Heading,
                        TableExit = tableExit,
                        Route = new[] { roomAccess }
                    });
                }
            }
            if (definition.Layout == "configured-v1" && definition.InpatientRooms.Count == 0)
            {
                foreach (HospitalCatalog.AnchorGroupDefinition group in definition.AnchorGroups
                    .Where(item => item.Kind == "ward" || item.Kind == "room"))
                {
                    if (group.Anchors == null || !group.Anchors.TryGetValue("bed", out string bedKey) ||
                        !resolved.TryGetValue(bedKey, out HospitalPath.Point bed)) continue;
                    HospitalPath.Point interaction = NearestWaypoint(bed);
                    if (interaction == null) continue;
                    inpatientRooms.Add(new InpatientRoom
                    {
                        Id = group.Id,
                        Name = group.Name,
                        Bed = bed,
                        Heading = bed.Heading,
                        InteractionPoint = interaction,
                        Unit = group.Kind == "ward" ? InpatientUnit.Ward : InpatientUnit.Room
                    });
                }
            }
            var laboratoryAnchors = definition.AnchorGroups
                .Where(group => group.Kind == "laboratory")
                .Select(group => resolved[group.Anchors["analysisTable"]])
                .ToArray();
            return new HospitalLayout(definition, resolved, resolvedRoutes, diagnosticRooms.ToArray(), inpatientRooms.ToArray(), laboratoryAnchors);
        }
    }
}
