using System;
using System.Collections.Generic;
using System.Linq;
using Rage;
namespace lumen_sante.Gameplay
{
    internal sealed partial class HospitalPath
    {
        private HashSet<Point> configuredWaypoints;
        // Calibration guarantees access to the nearest recorded waypoint.
        // Join components only; preserve explicit bends and stair sequences.
        private void PrepareAutomaticConnections(HospitalLayout layout)
        {
            if (layout.Layout != "configured-v1") return;
            configuredWaypoints = new HashSet<Point>(layout.Routes.Values.SelectMany(route => route));
            Point[] nodes = configuredWaypoints.ToArray();
            var parents = nodes.ToDictionary(point => point, point => point);
            Point Component(Point point)
            {
                Point root = point;
                while (parents[root] != root) root = parents[root];
                while (parents[point] != point)
                {
                    Point next = parents[point]; parents[point] = root; point = next;
                }
                return root;
            }
            foreach (var edge in layout.Edges) parents[Component(edge.From)] = Component(edge.To);
            int count = nodes.Select(Component).Distinct().Count(), initialCount = count;
            // Boruvka keeps the nearest outgoing bridge per component without
            // allocating a quadratic list of candidate edges.
            while (count > 1)
            {
                var closest = new Dictionary<Point, (Point From, Point To, float Distance)>();
                void Consider(Point component, Point from, Point to, float distance)
                {
                    if (!closest.TryGetValue(component, out var previous) || distance < previous.Distance)
                        closest[component] = (from, to, distance);
                }
                for (int first = 0; first < nodes.Length; first++)
                    for (int second = first + 1; second < nodes.Length; second++)
                    {
                        Point a = Component(nodes[first]), b = Component(nodes[second]);
                        if (a == b) continue;
                        float distance = (nodes[first].Position - nodes[second].Position).LengthSquared();
                        Consider(a, nodes[first], nodes[second], distance);
                        Consider(b, nodes[first], nodes[second], distance);
                    }
                foreach (var bridge in closest.Values.OrderBy(item => item.Distance))
                {
                    Point a = Component(bridge.From), b = Component(bridge.To);
                    if (a == b) continue;
                    ConnectLayoutAnchors(bridge.From, bridge.To);
                    parents[a] = b; count--;
                    Game.LogTrivial("[Lumen Santé] Pathing " + layout.Id + ": ligação por proximidade " +
                        bridge.From.Name + " <-> " + bridge.To.Name + " (" + Math.Sqrt(bridge.Distance).ToString("F2") + " m).");
                }
            }
            Game.LogTrivial("[Lumen Santé] Pathing " + layout.Id + ": " + nodes.Length +
                " waypoints; " + initialCount + " componentes originais; " + count + " redes finais.");
        }
    }
}
