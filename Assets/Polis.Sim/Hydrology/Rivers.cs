using System;
using Polis.Sim.Grids;

namespace Polis.Sim.Hydrology
{
    /// <summary>
    /// Where streams and rivers run and how wide they are. A stream runs wherever the water draining through a vertex
    /// reaches that of a small brook that flows all year; its width grows with the square root of its discharge, as
    /// measured on natural rivers (Leopold and Maddock, 1953). Works in physical units, at any scale.
    /// </summary>
    internal static class Rivers
    {
        /// <summary>The least discharge of a stream that flows all year, in cubic metres per second (1 litre per second).</summary>
        public const float MinStreamDischarge = 0.001f;

        // Width in metres per square root of discharge in cubic metres per second: about 5 m at 1 m^3/s, 50 m at 100 m^3/s.
        private const float WidthPerRootDischarge = 5f;

        /// <summary>The width in metres of the stream at every vertex, or 0 where none runs.</summary>
        /// <param name="discharge">Discharge at every vertex in cubic metres per second (see FlowAccumulation.Discharge).</param>
        public static FloatMap Width(FloatMap discharge)
        {
            var width = new FloatMap(discharge.Size);
            for (int i = 0; i < width.Data.Length; i++)
                width.Data[i] = WidthAt(discharge.Data[i]);
            return width;
        }

        /// <summary>The width in metres of a stream carrying the given discharge, or 0 if too little for a stream.</summary>
        public static float WidthAt(float discharge) =>
            discharge < MinStreamDischarge ? 0f : WidthPerRootDischarge * (float)Math.Sqrt(discharge);
    }
}
