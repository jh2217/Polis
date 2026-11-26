using System.Collections.Generic;
using Polis.Sim.Grids;

namespace Polis.Sim.Hydrology
{
    /// <summary>
    /// How much land drains through each vertex: the vertex itself plus every vertex upstream of it, following the
    /// flow directions. Each vertex stands for one tile of land, so the result is in tiles; large values mark where
    /// streams and rivers run. Works on vertices, at any scale.
    ///
    /// Vertices are processed in topological order (every vertex after all those flowing into it), which takes linear
    /// time and no recursion however long the rivers are.
    /// </summary>
    internal static class FlowAccumulation
    {
        /// <summary>The upstream area of every vertex in tiles, at least 1.</summary>
        public static FloatMap UpstreamArea(FlowDirections flow)
        {
            var size = flow.VertexSize;
            var area = new FloatMap(flow.Size);
            var inflows = new int[area.Data.Length];

            for (int y = 0; y < size.Y; y++)
            for (int x = 0; x < size.X; x++)
            {
                area[x, y] = 1f;
                var next = flow.Downstream(x, y);
                if (next.HasValue) inflows[flow.Index(next.Value.x, next.Value.y)]++;
            }

            // Start from the vertices nothing flows into, and pass each vertex's area on once all its inflows are in.
            var ready = new Queue<(int x, int y)>();
            for (int y = 0; y < size.Y; y++)
            for (int x = 0; x < size.X; x++)
                if (inflows[flow.Index(x, y)] == 0) ready.Enqueue((x, y));

            while (ready.Count > 0)
            {
                var (x, y) = ready.Dequeue();
                var next = flow.Downstream(x, y);
                if (!next.HasValue) continue;
                var (nx, ny) = next.Value;
                area[nx, ny] += area[x, y];
                if (--inflows[flow.Index(nx, ny)] == 0) ready.Enqueue((nx, ny));
            }
            return area;
        }
    }
}
