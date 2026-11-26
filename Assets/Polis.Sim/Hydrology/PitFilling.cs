using System;
using System.Collections.Generic;
using System.Linq;
using Polis.Sim.Grids;

namespace Polis.Sim.Hydrology
{
    /// <summary>
    /// Fills every depression in a height grid up to the level at which it overflows, so that from every vertex
    /// water can reach the edge of the map, where it leaves, without ever going uphill. A filled depression is where
    /// a lake would stand; the terrain itself is not changed.
    ///
    /// Uses Priority-Flood (Barnes, Lehman and Mulla, 2014): flood inward from the map's edge, always continuing from
    /// the lowest vertex reached so far. A vertex reached from a higher one lies in a depression and is raised to that
    /// level. Heights are whole height steps, so the queue is a bucket per height and the fill takes linear time.
    /// Water moves between the four neighbours east, north, west and south, as in the water simulation, so a gap
    /// between two diagonal neighbours does not let a depression drain. Works on vertices and height steps, at any scale.
    /// </summary>
    internal static class PitFilling
    {
        private static readonly (int dx, int dy)[] Neighbors =
            ((CompassDirection[])Enum.GetValues(typeof(CompassDirection))).Where(d => d.IsCardinal()).Select(d => d.Step()).ToArray();

        /// <summary>A new map with every depression in heights filled to its overflow level; elsewhere the heights are unchanged.</summary>
        public static HeightMap Filled(HeightMap heights)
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

            // Water leaves the map at its edge, so every edge vertex drains as it is.
            for (int y = 0; y < size.Y; y++)
            for (int x = 0; x < size.X; x++)
                if (x == 0 || y == 0 || x == size.X - 1 || y == size.Y - 1)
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
                    foreach (var (dx, dy) in Neighbors)
                    {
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
