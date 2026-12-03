using System;
using System.Collections.Generic;

namespace Polis.Sim.Grids
{
    /// <summary>Routes across the vertex grid: least-cost ones stepping to any of a vertex's eight neighbours, and straight lines along tile sides.</summary>
    internal static class GridPaths
    {
        private static readonly CompassDirection[] Directions = (CompassDirection[])Enum.GetValues(typeof(CompassDirection));

        /// <summary>
        /// The vertices along the straight line from start to end, both included, moving only along tile sides (to one
        /// of the four straight neighbours each step), so the chain is connected for water, which never crosses a
        /// diagonal. It stays within a tile of the straight line, and is the same chain whichever end it starts from.
        /// </summary>
        public static List<(int x, int y)> Line((int x, int y) start, (int x, int y) end)
        {
            // Walk from the lower end, so both directions give the same chain.
            bool reversed = (start.x, start.y).CompareTo((end.x, end.y)) > 0;
            var from = reversed ? end : start;
            var to = reversed ? start : end;
            int dx = Math.Abs(to.x - from.x), dy = Math.Abs(to.y - from.y);
            int stepX = Math.Sign(to.x - from.x), stepY = Math.Sign(to.y - from.y);

            var line = new List<(int x, int y)>(dx + dy + 1) { from };
            int x = from.x, y = from.y, doneX = 0, doneY = 0;
            while (doneX < dx || doneY < dy)
            {
                // Step along x while the line is not yet further along y than the chain, comparing (2 * done + 1) / (2 * total)
                // across the two axes: the middle of the next step on each, so the chain hugs the line.
                bool alongX = doneY == dy || (doneX < dx && (2L * doneX + 1) * dy <= (2L * doneY + 1) * dx);
                if (alongX)
                {
                    x += stepX;
                    doneX++;
                }
                else
                {
                    y += stepY;
                    doneY++;
                }
                line.Add((x, y));
            }
            if (reversed) line.Reverse();
            return line;
        }

        /// <summary>
        /// The cheapest chain of vertices from start to end, each a step to one of the eight neighbours of the last
        /// (Dijkstra's algorithm). A step costs its length in tiles, 1 or about 1.41 for a diagonal, times costPerTile
        /// of it; null if no chain of allowed steps reaches end.
        /// </summary>
        /// <param name="vertexSize">The size of the vertex grid; start and end must lie in it.</param>
        /// <param name="costPerTile">
        /// The cost per tile travelled of the step from the first vertex to the second, at least 0; positive infinity
        /// where the step is not allowed.
        /// </param>
        public static List<(int x, int y)> Cheapest(MapSize vertexSize, (int x, int y) start, (int x, int y) end,
            Func<(int x, int y), (int x, int y), float> costPerTile)
        {
            if (!vertexSize.Contains(start.x, start.y)) throw new ArgumentOutOfRangeException(nameof(start), start, "Not a vertex of the grid.");
            if (!vertexSize.Contains(end.x, end.y)) throw new ArgumentOutOfRangeException(nameof(end), end, "Not a vertex of the grid.");

            var cost = new float[vertexSize.Count];
            var from = new int[vertexSize.Count];
            for (int i = 0; i < cost.Length; i++)
            {
                cost[i] = float.MaxValue;
                from[i] = -1;
            }
            var open = new SortedSet<(float cost, int index)>();
            int startIndex = vertexSize.Index(start.x, start.y);
            int endIndex = vertexSize.Index(end.x, end.y);
            cost[startIndex] = 0f;
            open.Add((0f, startIndex));

            while (open.Count > 0)
            {
                var (here, i) = open.Min;
                open.Remove(open.Min);
                if (i == endIndex) break;
                if (here > cost[i]) continue;
                var v = (x: i % vertexSize.X, y: i / vertexSize.X);
                foreach (var direction in Directions)
                {
                    var (dx, dy) = direction.Step();
                    var next = (x: v.x + dx, y: v.y + dy);
                    if (!vertexSize.Contains(next.x, next.y)) continue;
                    float perTile = costPerTile(v, next);
                    if (float.IsPositiveInfinity(perTile)) continue;
                    int n = vertexSize.Index(next.x, next.y);
                    float step = direction.StepLength() * perTile;
                    if (here + step >= cost[n]) continue;
                    if (cost[n] < float.MaxValue) open.Remove((cost[n], n));
                    cost[n] = here + step;
                    from[n] = i;
                    open.Add((cost[n], n));
                }
            }

            if (endIndex != startIndex && from[endIndex] == -1) return null;
            var route = new List<(int x, int y)>();
            for (int i = endIndex; i != -1; i = from[i]) route.Add((i % vertexSize.X, i / vertexSize.X));
            route.Reverse();
            return route;
        }
    }
}
