using System;
using System.Collections.Generic;
using System.Linq;
using Polis.Sim.Grids;

namespace Polis.Sim.Hydrology
{
    /// <summary>
    /// Fills every depression in a height grid up to the level at which it overflows, so that from every vertex
    /// water can reach the edge of the map, or another outlet such as a major river, without ever going uphill. A
    /// filled depression is where a lake would stand; the terrain itself is not changed.
    ///
    /// Uses Priority-Flood (Barnes, Lehman and Mulla, 2014): flood inward from the outlets, always continuing from
    /// the lowest vertex reached so far. A vertex reached from a higher one lies in a depression and is raised to that
    /// level. Heights are whole height steps, so the queue is a bucket per height and the fill takes linear time.
    /// Water moves between the four neighbours east, north, west and south, as in the water simulation, so a gap
    /// between two diagonal neighbours does not let a depression drain. Works on vertices and height steps, at any scale.
    /// </summary>
    internal static class PitFilling
    {
        private static readonly CardinalDirection[] Neighbors = CardinalDirections.All.ToArray();

        /// <summary>A new map with every depression in heights filled to its overflow level; elsewhere the heights are unchanged.</summary>
        /// <param name="outlets">
        /// Vertices besides the map's edge where water leaves, such as a major river's, which carries it off the map;
        /// ground draining to one is not a depression. None if null.
        /// </param>
        /// <param name="closedEdge">
        /// Vertices on the map's edge where water does not leave, because more water stands beyond them (where a
        /// river comes in); every edge vertex is an outlet if null.
        /// </param>
        public static HeightMap Filled(HeightMap heights, IEnumerable<(int x, int y)> outlets = null,
            IEnumerable<(int x, int y)> closedEdge = null)
        {
            var filled = new HeightMap(heights.Size);
            if (heights.Data.Length == 0) return filled;

            var size = heights.VertexSize;
            int lowest = heights.Data.Min();
            var buckets = new Queue<int>[heights.Data.Max() - lowest + 1];
            var reached = new bool[heights.Data.Length];

            void Reach(int x, int y, int level)
            {
                int i = heights.Index(x, y);
                reached[i] = true;
                filled.Data[i] = level;
                (buckets[level - lowest] ??= new Queue<int>()).Enqueue(i);
            }

            // Water leaves the map at its edge, so every edge vertex drains as it is, but for a closed one.
            var closed = new HashSet<(int x, int y)>(closedEdge ?? Enumerable.Empty<(int x, int y)>());
            for (int y = 0; y < size.Y; y++)
            for (int x = 0; x < size.X; x++)
                if (size.OnEdge(x, y) && !closed.Contains((x, y)))
                    Reach(x, y, heights[x, y]);
            if (outlets != null)
                foreach (var (x, y) in outlets)
                    if (!reached[heights.Index(x, y)])
                        Reach(x, y, heights[x, y]);

            // Levels only rise as the flood spreads, so the buckets are emptied in order, lowest first.
            for (int bucket = 0; bucket < buckets.Length; bucket++)
            {
                var queue = buckets[bucket];
                if (queue == null) continue;
                int level = bucket + lowest;
                while (queue.Count > 0)
                {
                    int i = queue.Dequeue();
                    int x = i % size.X;
                    int y = i / size.X;
                    foreach (var direction in Neighbors)
                    {
                        var (dx, dy) = direction.Step();
                        int nx = x + dx;
                        int ny = y + dy;
                        if (!heights.InBounds(nx, ny) || reached[heights.Index(nx, ny)]) continue;
                        Reach(nx, ny, Math.Max(heights[nx, ny], level));
                    }
                }
            }
            return filled;
        }
    }
}
