using System;
using System.Collections.Generic;
using System.Linq;
using Polis.Sim.Grids;

namespace Polis.Sim.Hydrology
{
    /// <summary>
    /// D4 flow routing: water at each vertex flows to the lowest of its four neighbours (east, north, west, south), the
    /// same four the water simulation exchanges with. On flats, where no neighbour is lower, water takes the shortest
    /// way across the flat to its edge, where the ground drops away. Water leaves the map only at edge vertices with no
    /// lower neighbour; an edge vertex on a slope down into the map sends its water inward. Where several directions are
    /// equally good, the choice varies from vertex to vertex, so that water favours no direction across the map.
    ///
    /// Takes heights with every depression filled (see PitFilling), so that every flat has a way out. Works on vertices
    /// and height steps, at any scale.
    /// </summary>
    internal static class FlowDirectionGenerator
    {
        private static readonly CompassDirection[] Directions =
            ((CompassDirection[])Enum.GetValues(typeof(CompassDirection))).Where(d => d.IsCardinal()).ToArray();

        /// <exception cref="ArgumentException">A depression in filledHeights has not been filled.</exception>
        public static FlowDirections Generate(HeightMap filledHeights)
        {
            var heights = filledHeights;
            var size = heights.VertexSize;
            var flow = new FlowDirections(heights.Size);
            var ties = new List<CompassDirection>(Directions.Length);

            // Steps from each vertex across its flat to a vertex where water can move on: one with a lower neighbour,
            // or on the edge, where it can leave the map. -1 until reached.
            var stepsOffFlat = new int[heights.Data.Length];
            for (int i = 0; i < stepsOffFlat.Length; i++) stepsOffFlat[i] = -1;
            var reached = new Queue<(int x, int y)>();

            for (int y = 0; y < size.Y; y++)
            for (int x = 0; x < size.X; x++)
            {
                ties.Clear();
                int steepestDrop = 0;
                foreach (var direction in Directions)
                {
                    var (dx, dy) = direction.Step();
                    if (!heights.InBounds(x + dx, y + dy)) continue;
                    int drop = heights[x, y] - heights[x + dx, y + dy];
                    if (drop <= 0 || drop < steepestDrop) continue;
                    if (drop > steepestDrop) ties.Clear();
                    steepestDrop = drop;
                    ties.Add(direction);
                }
                if (ties.Count > 0) flow[x, y] = Pick(ties, x, y);
                else if (!(x == 0 || y == 0 || x == size.X - 1 || y == size.Y - 1)) continue;
                stepsOffFlat[heights.Index(x, y)] = 0;
                reached.Enqueue((x, y));
            }

            // Spread across each flat from where water can move on, one step at a time.
            while (reached.Count > 0)
            {
                var (x, y) = reached.Dequeue();
                int steps = stepsOffFlat[heights.Index(x, y)];
                foreach (var direction in Directions)
                {
                    var (dx, dy) = direction.Step();
                    int nx = x + dx;
                    int ny = y + dy;
                    if (!heights.InBounds(nx, ny) || stepsOffFlat[heights.Index(nx, ny)] >= 0 || heights[nx, ny] != heights[x, y]) continue;
                    stepsOffFlat[heights.Index(nx, ny)] = steps + 1;
                    reached.Enqueue((nx, ny));
                }
            }

            // Each flat vertex flows to a neighbour on the flat one step closer to its way off.
            for (int y = 0; y < size.Y; y++)
            for (int x = 0; x < size.X; x++)
            {
                int steps = stepsOffFlat[heights.Index(x, y)];
                if (steps < 0)
                    throw new ArgumentException(
                        $"Vertex ({x}, {y}) lies in a depression with no way out; fill the heights with PitFilling first.",
                        nameof(filledHeights));
                if (steps == 0) continue;
                ties.Clear();
                foreach (var direction in Directions)
                {
                    var (dx, dy) = direction.Step();
                    int nx = x + dx;
                    int ny = y + dy;
                    if (heights.InBounds(nx, ny) && heights[nx, ny] == heights[x, y] && stepsOffFlat[heights.Index(nx, ny)] == steps - 1)
                        ties.Add(direction);
                }
                flow[x, y] = Pick(ties, x, y);
            }
            return flow;
        }

        // One of several equally good directions, chosen by a hash of the vertex's position: taking always the first
        // would send water east wherever it could go east or north, and rivers would lean that way across the map.
        private static CompassDirection Pick(List<CompassDirection> ties, int x, int y)
        {
            if (ties.Count == 1) return ties[0];
            uint hash = unchecked((uint)x * 0x8DA6B343u ^ (uint)y * 0xD8163841u);
            hash ^= hash >> 16;
            hash = unchecked(hash * 0x7FEB352Du);
            hash ^= hash >> 15;
            hash = unchecked(hash * 0x846CA68Bu);
            hash ^= hash >> 16;
            return ties[(int)(hash % (uint)ties.Count)];
        }
    }
}
