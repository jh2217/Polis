using Polis.Sim.Grids;

namespace Polis.Sim.Hydrology
{
    /// <summary>
    /// Adds up what drains through each vertex: its own share plus everything upstream of it, following the flow
    /// directions. Used for discharge, the water a stream carries, which marks where streams and rivers run: each
    /// vertex's own share is its land's runoff, plus a major river's inflow where it enters the map.
    ///
    /// Vertices are processed in drainage order (DrainageOrder: every vertex after all those flowing into it).
    /// </summary>
    internal static class FlowAccumulation
    {
        private const float SecondsPerYear = 365.25f * 24f * 60f * 60f;
        private const float MetersPerMillimeter = 0.001f;

        /// <summary>
        /// The water each vertex's own land sends downstream, in cubic metres per second: its runoff over one tile of
        /// land. Accumulated turns it into the discharge through every vertex.
        /// </summary>
        /// <param name="runoff">Runoff at every vertex in mm per year (see Runoff).</param>
        public static FloatMap LocalDischarge(FloatMap runoff, GridScale scale)
        {
            float tileArea = scale.MetersPerTile * scale.MetersPerTile;
            var local = new FloatMap(runoff.Size);
            for (int i = 0; i < local.Data.Length; i++)
                local.Data[i] = runoff.Data[i] * MetersPerMillimeter * tileArea / SecondsPerYear;
            return local;
        }

        /// <summary>Every vertex's own value plus the values of all the vertices upstream of it.</summary>
        public static FloatMap Accumulated(FlowDirections flow, FloatMap own)
        {
            var total = own.Copy();
            var downstream = flow.DownstreamIndices();

            // Each vertex's total is complete once every vertex upstream of it has passed its own on.
            foreach (int i in DrainageOrder.Of(downstream))
                if (downstream[i] >= 0) total.Data[downstream[i]] += total.Data[i];
            return total;
        }
    }
}
