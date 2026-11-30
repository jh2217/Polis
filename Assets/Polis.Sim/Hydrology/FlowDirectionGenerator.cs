using System;
using System.Collections.Generic;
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
    /// A major river's water follows the river's own course from vertex to vertex, whatever the ground beside it, and
    /// level ground beside the river, such as its flat channel, drains into it.
    ///
    /// Water never leaves the map from a closed edge vertex.
    ///
    /// Takes heights with every depression filled (see PitFilling, given the river's vertices as outlets and the same
    /// closed edge), so that every flat has a way out. Works on vertices and height steps, at any scale.
    /// </summary>
    internal static class FlowDirectionGenerator
    {
        // Fixed, so a vertex breaks its ties the same way on every map: which vertices have ties depends on the ground.
        private const ulong TieBreakSeed = 0x8DA6B343D8163841UL;
        private static readonly Noise TieBreak = new Noise(TieBreakSeed);

        /// <param name="river">
        /// A major river's vertices from entry to exit, each a straight step from the last; water at each flows to the
        /// next, and leaves the map at the last. None if null.
        /// </param>
        /// <param name="closedEdge">Vertices on the map's edge where water does not leave the map; none if null.</param>
        /// <exception cref="ArgumentException">A depression in filledHeights has not been filled, or the river takes a step that is not to a neighbour.</exception>
        public static FlowDirections Generate(HeightMap filledHeights, IReadOnlyList<(int x, int y)> river = null,
            IEnumerable<(int x, int y)> closedEdge = null)
        {
            var heights = filledHeights;
            var size = heights.VertexSize;
            var flow = new FlowDirections(heights.Size);
            var ties = new List<CardinalDirection>(CardinalDirections.All.Length);
            var closed = new HashSet<(int x, int y)>(closedEdge ?? new (int x, int y)[0]);

            // Steps from each vertex across its flat to a vertex where water can move on: one with a lower neighbour,
            // on the river, or on the edge, where it can leave the map. -1 until reached.
            var stepsOffFlat = new int[heights.Data.Length];
            for (int i = 0; i < stepsOffFlat.Length; i++) stepsOffFlat[i] = -1;
            var reached = new Queue<(int x, int y)>();

            if (river != null)
                for (int k = 0; k < river.Count; k++)
                {
                    var (x, y) = river[k];
                    flow[x, y] = k + 1 < river.Count ? DirectionOfStep(river[k], river[k + 1]) : (CardinalDirection?)null;
                    stepsOffFlat[heights.Index(x, y)] = 0;
                    reached.Enqueue((x, y));
                }

            for (int y = 0; y < size.Y; y++)
            for (int x = 0; x < size.X; x++)
            {
                if (stepsOffFlat[heights.Index(x, y)] == 0) continue;
                ties.Clear();
                int steepestDrop = 0;
                foreach (var direction in CardinalDirections.All)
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
                else if (!size.OnEdge(x, y) || closed.Contains((x, y))) continue;
                stepsOffFlat[heights.Index(x, y)] = 0;
                reached.Enqueue((x, y));
            }

            // Spread across each flat from where water can move on, one step at a time.
            while (reached.Count > 0)
            {
                var (x, y) = reached.Dequeue();
                int steps = stepsOffFlat[heights.Index(x, y)];
                foreach (var direction in CardinalDirections.All)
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
                foreach (var direction in CardinalDirections.All)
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

        private static CardinalDirection DirectionOfStep((int x, int y) from, (int x, int y) to)
        {
            try
            {
                return CardinalDirections.OfStep(to.x - from.x, to.y - from.y);
            }
            catch (ArgumentException e)
            {
                throw new ArgumentException($"The river steps from {from} to {to}, which is not a neighbour.", "river", e);
            }
        }

        // One of several equally good directions, chosen by noise at the vertex: taking always the first would send water
        // the same way wherever it had a choice, and rivers would lean that way across the map.
        private static CardinalDirection Pick(List<CardinalDirection> ties, int x, int y)
        {
            if (ties.Count == 1) return ties[0];
            return ties[Math.Min((int)(TieBreak.AtPoint(x, y) * ties.Count), ties.Count - 1)];
        }
    }
}
