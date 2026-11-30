using System;
using System.Collections.Generic;
using System.Linq;
using Rage;

namespace lumen_sante.Gameplay
{
    internal sealed partial class HospitalPath
    {
        internal HospitalStaffRoutes Routes { get; set; }
        internal sealed class Point
        {
            internal Point(string name, Vector3 position, float heading, bool isDoor = false,
                (string Dictionary, string Clip, int Duration, bool Loop)? animation = null, bool isCurve = false,
                Vector3? seatedAnchor = null,
                (string Dictionary, string Clip, int Duration, bool Loop)[] animationOptions = null, float? passingDistance = null)
            {
                Name = name;
                Position = position;
                Heading = heading;
                PassingDistance = passingDistance ?? (isDoor ? 1.3f : (float?)null);
                Animations = animationOptions ?? (animation.HasValue
                    ? new[] { animation.Value }
                    : Array.Empty<(string, string, int, bool)>());
                IsCurve = isCurve;
                SeatedAnchor = seatedAnchor;
            }

            internal string Name { get; }
            internal Vector3 Position { get; }
            internal float Heading { get; }
            internal float? PassingDistance { get; }
            internal (string Dictionary, string Clip, int Duration, bool Loop)[] Animations { get; private set; }
            internal void UseDefaultAnimations(Point template)
            {
                if (Animations.Length == 0 && template != null) Animations = template.Animations;
            }
            internal bool IsAnchor => Animations.Length > 0;
            internal bool IsCurve { get; }
            internal Vector3? SeatedAnchor { get; }

            internal static Point Seated(string name, Vector3 position, float heading,
                (string Dictionary, string Clip, int Duration, bool Loop)[] animations)
            {
                double radians = heading * Math.PI / 180;
                var approach = new Vector3(position.X - (float)Math.Sin(radians) * 0.55f,
                    position.Y + (float)Math.Cos(radians) * 0.55f, position.Z + 0.55f);
                return new Point(name, approach, heading, seatedAnchor: position, animationOptions: animations);
            }
        }

        private readonly Dictionary<Point, List<Point>> links = new Dictionary<Point, List<Point>>();
        private readonly HashSet<Point> occupiedAnchors = new HashSet<Point>();
        private HashSet<Point> configuredNodes;
        private bool installingConfiguredEdges;

        internal void UseLayout(HospitalLayout layout)
        {
            if (layout == null || layout.Routes.Count == 0) return;
            configuredNodes = new HashSet<Point>(layout.Points.Values);
            installingConfiguredEdges = true;
            try
            {
                foreach (var edge in layout.Edges) ConnectBothWays(edge.From, edge.To);
            }
            finally { installingConfiguredEdges = false; }
            PrepareAutomaticConnections(layout);
        }

        internal bool TryReserveAnchor(Point point) => occupiedAnchors.Add(point);

        internal bool IsAnchorReserved(Point point) => occupiedAnchors.Contains(point);

        internal void ReleaseAnchor(Point point) => occupiedAnchors.Remove(point);

        internal Point FindNearestWaypoint(Vector3 position, params Point[] excluded) =>
            (configuredWaypoints != null ? (IEnumerable<Point>)configuredWaypoints : links.Keys)
            .Where(point => !point.IsAnchor && !point.SeatedAnchor.HasValue && !excluded.Contains(point))
            .OrderBy(point => (point.Position - position).LengthSquared())
            .FirstOrDefault();

        internal Point FindExit(Point point) =>
            links.TryGetValue(point, out List<Point> destinations)
                ? destinations.Find(destination => !destination.IsAnchor)
                : null;

        // Attach a live position to the calibrated network without inserting a
        // temporary graph node. Guided route geometry remains authoritative.
        internal Point[] FindRouteFromPosition(Vector3 position, Point destination, out Point origin)
        {
            origin = new Point("Posição atual", position, 0f);
            Point access = FindNearestWaypoint(position);
            if (access == null) return null;
            Point[] route = FindRoute(access, destination);
            return route == null ? null : new[] { access }.Concat(route).ToArray();
        }

        internal static Point[] RoundCorners(Point origin, IReadOnlyList<Point> route)
        {
            var result = new List<Point>();
            for (int index = 0; index < route.Count; index++)
            {
                Point corner = route[index];
                Point previous = index == 0 ? origin : route[index - 1];
                if (index == route.Count - 1 || corner.PassingDistance.HasValue || corner.IsAnchor ||
                    !AddCornerCurve(result, previous, corner, route[index + 1]))
                {
                    result.Add(corner);
                }
            }
            return result.ToArray();
        }

        private static bool AddCornerCurve(List<Point> result, Point from, Point corner, Point to)
        {
            Vector3 incoming = corner.Position - from.Position;
            Vector3 outgoing = to.Position - corner.Position;
            float incomingLength = (float)Math.Sqrt(incoming.LengthSquared());
            float outgoingLength = (float)Math.Sqrt(outgoing.LengthSquared());
            float inset = Math.Min(0.9f, Math.Min(incomingLength, outgoingLength) * 0.22f);
            if (inset < 0.55f || Math.Abs(incoming.Z) > 0.25f || Math.Abs(outgoing.Z) > 0.25f)
            {
                return false;
            }

            float dot = (incoming.X * outgoing.X + incoming.Y * outgoing.Y + incoming.Z * outgoing.Z) /
                (incomingLength * outgoingLength);
            if (dot > 0.94f || dot < -0.8f)
            {
                return false;
            }

            Vector3 entry = corner.Position - incoming * (inset / incomingLength);
            Vector3 exit = corner.Position + outgoing * (inset / outgoingLength);
            for (int sample = 0; sample < 3; sample++)
            {
                float t = sample / 2f;
                float u = 1f - t;
                Vector3 position = entry * (u * u) + corner.Position * (2f * u * t) + exit * (t * t);
                Vector3 direction = (corner.Position - entry) * u + (exit - corner.Position) * t;
                float heading = (float)(Math.Atan2(-direction.X, direction.Y) * 180 / Math.PI + 360) % 360;
                result.Add(new Point(corner.Name, position, heading, isCurve: true));
            }
            return true;
        }

        internal void Connect(Point from, Point to)
        {
            // Custom topology replaces template links between configured points.
            // Local approaches created for chairs/exam tables remain attachable.
            if (!installingConfiguredEdges && configuredNodes != null &&
                configuredNodes.Contains(from) && configuredNodes.Contains(to)) return;
            if (!links.TryGetValue(from, out List<Point> destinations))
            {
                destinations = new List<Point>();
                links.Add(from, destinations);
            }

            if (!destinations.Contains(to)) destinations.Add(to);
        }

        internal void ConnectBothWays(Point first, Point second)
        {
            Connect(first, second);
            Connect(second, first);
        }

        internal void ConnectLayoutAnchors(Point first, Point second)
        {
            bool wasInstallingConfiguredEdges = installingConfiguredEdges;
            installingConfiguredEdges = true;
            try { ConnectBothWays(first, second); }
            finally { installingConfiguredEdges = wasInstallingConfiguredEdges; }
        }

        internal Point[] FindRoute(Point origin, Point destination)
        {
            var distance = new Dictionary<Point, float> { [origin] = 0f };
            var previous = new Dictionary<Point, Point>();
            var pending = new HashSet<Point> { origin };
            while (pending.Count > 0)
            {
                Point point = pending.OrderBy(candidate => distance[candidate]).First();
                pending.Remove(point);
                if (point == destination)
                {
                    var route = new List<Point>();
                    while (point != origin)
                    {
                        route.Add(point);
                        point = previous[point];
                    }
                    route.Reverse();
                    return route.ToArray();
                }

                if (!links.TryGetValue(point, out List<Point> destinations))
                {
                    continue;
                }

                foreach (Point next in destinations)
                {
                    float cost = distance[point] + (float)Math.Sqrt((next.Position - point.Position).LengthSquared());
                    if (!distance.TryGetValue(next, out float existingCost) || cost < existingCost)
                    {
                        distance[next] = cost;
                        previous[next] = point;
                        pending.Add(next);
                    }
                }
            }

            return null;
        }
    }

    internal static class HospitalLayoutBindings
    {
        internal static HospitalPath.Point Resolve(HospitalLayout layout, string key, HospitalPath.Point legacy)
        {
            if (layout == null) return legacy;
            HospitalPath.Point configured;
            if (!layout.Points.TryGetValue(key, out configured))
            {
                if (layout.Id == "central-los-santos") return legacy;
                throw new InvalidOperationException("Hospital " + layout.Id + " sem ponto calibrado: " + key);
            }
            if (legacy.SeatedAnchor.HasValue && !configured.SeatedAnchor.HasValue)
                throw new InvalidOperationException("Ponto de assento sem âncora calibrada: " + key);
            configured.UseDefaultAnimations(legacy);
            return configured;
        }
    }
}
