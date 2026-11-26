using System.Collections.Generic;
using Polis.Sim.Grids;

namespace Polis.Sim.Hydrology
{
    /// <summary>
    /// Adds up what drains through each vertex: its own share plus everything upstream of it, following the flow
    /// directions. Used for discharge, the water a stream carries, which marks where streams and rivers run.
    ///
    /// Vertices are processed in topological order (every vertex after all those flowing into it), which takes linear
    /// time and no recursion however long the rivers are.
    /// </summary>
    internal static class FlowAccumulation
    {
        private const float SecondsPerYear = 365.25f * 24f * 60f * 60f;
        private const float MetersPerMillimeter = 0.001f;

        /// <summary>
        /// The water flowing through every vertex, in cubic metres per second, from the runoff of all the land that
        /// drains through it. Each vertex stands for one cell of land.
        /// </summary>
        /// <param name="runoff">Runoff at every vertex in mm per year (see Runoff), with the same vertex layout as flow.</param>
        public static FloatMap Discharge(FlowDirections flow, FloatMap runoff, GridScale scale)
        {
            float cellArea = scale.MetersPerCell * scale.MetersPerCell;
            var local = new FloatMap(runoff.Size);
            for (int i = 0; i < local.Data.Length; i++)
                local.Data[i] = runoff.Data[i] * MetersPerMillimeter * cellArea / SecondsPerYear;
            return Accumulated(flow, local);
        }

        /// <summary>Every vertex's own value plus the values of all the vertices upstream of it.</summary>
        public static FloatMap Accumulated(FlowDirections flow, FloatMap own)
        {
            var size = flow.VertexSize;
            var total = new FloatMap(flow.Size);
            var inflows = new int[total.Data.Length];

            for (int y = 0; y < size.Y; y++)
            for (int x = 0; x < size.X; x++)
            {
                total[x, y] = own[x, y];
                var next = flow.Downstream(x, y);
                if (next.HasValue) inflows[flow.Index(next.Value.x, next.Value.y)]++;
            }

            // Start from the vertices nothing flows into, and pass each vertex's total on once all its inflows are in.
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
                total[nx, ny] += total[x, y];
                if (--inflows[flow.Index(nx, ny)] == 0) ready.Enqueue((nx, ny));
            }
            return total;
        }
    }
}
