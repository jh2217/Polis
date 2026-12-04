using System;
using Polis.Sim.Grids;

namespace Polis.Sim.Hydrology
{
    /// <summary>
    /// A major river crossing the map, fed by a catchment far larger than the map: it enters at one edge and leaves at
    /// another, and the land on the map adds its own streams to it. Validated brings every value into its valid range.
    /// </summary>
    [Serializable]
    public struct MajorRiverSettings
    {
        /// <summary>
        /// The river's discharge where it enters the map, in cubic metres per second; 0 for no major river. About 10 is a
        /// small river, 100 a large one; a larger river is wider and has a wider valley floor. The river always crosses
        /// the whole map, so one far wider than the map is not supported: past a few hundred on a map about a kilometre
        /// across, its valley floor covers most of the map.
        /// </summary>
        public float Inflow;
        /// <summary>The edge the river enters the map by.</summary>
        public CardinalDirection EntrySide;
        /// <summary>The edge the river leaves the map by; never the same as EntrySide.</summary>
        public CardinalDirection ExitSide;

        /// <summary>A small river, 20 m³/s, entering from the west and leaving to the east.</summary>
        public static MajorRiverSettings Default => new MajorRiverSettings
        {
            Inflow = 20f,
            EntrySide = CardinalDirection.West,
            ExitSide = CardinalDirection.East,
        };

        /// <summary>A copy with every value brought into its valid range: an exit on the entry's edge moves across the map.</summary>
        public MajorRiverSettings Validated()
        {
            var s = this;
            s.Inflow = Math.Max(0f, s.Inflow);
            if (s.ExitSide == s.EntrySide) s.ExitSide = s.EntrySide.Opposite();
            return s;
        }
    }
}
