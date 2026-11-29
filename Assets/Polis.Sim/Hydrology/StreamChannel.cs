using System;
using Polis.Sim.Grids;

namespace Polis.Sim.Hydrology
{
    /// <summary>
    /// Where streams and rivers run, and how wide and deep they are for the water they carry. A stream runs wherever
    /// the water draining through a vertex reaches that of a small brook that flows all year. On natural rivers width
    /// grows with the square root of discharge, depth with about its 0.4th power and speed with about its 0.1th power,
    /// and the three multiply to the discharge (Leopold and Maddock, 1953). Works in physical units, at any scale.
    /// </summary>
    internal static class StreamChannel
    {
        /// <summary>The least discharge of a stream that flows all year, in cubic metres per second (1 litre per second).</summary>
        public const float MinDischarge = 0.001f;

        // Width and depth at 1 m^3/s, in metres. Chosen together: discharge over width times depth leaves a speed of
        // about 0.67 m/s at 1 m^3/s (0.9 m/s at 20 m^3/s), typical of lowland rivers. Change one and the speed changes.
        // About 5 m wide and 0.3 m deep at 1 m^3/s; 22 m and 1 m at 20 m^3/s; a brook of 1 litre per second, 16 cm and 2 cm.
        private const float WidthAtOneCubicMetre = 5f;
        private const float DepthAtOneCubicMetre = 0.3f;
        private const float DepthExponent = 0.4f;

        /// <summary>The width in metres of a stream carrying the given discharge in cubic metres per second, or 0 if too little for a stream.</summary>
        public static float WidthAt(float discharge) =>
            discharge < MinDischarge ? 0f : WidthAtOneCubicMetre * (float)Math.Sqrt(discharge);

        /// <summary>The depth in metres of a stream carrying the given discharge in cubic metres per second, or 0 if too little for a stream.</summary>
        public static float DepthAt(float discharge) =>
            discharge < MinDischarge ? 0f : DepthAtOneCubicMetre * (float)Math.Pow(discharge, DepthExponent);

        /// <summary>The width in metres of the stream at every vertex, or 0 where none runs.</summary>
        /// <param name="discharge">Discharge at every vertex in cubic metres per second (see FlowAccumulation).</param>
        public static FloatMap WidthOf(FloatMap discharge)
        {
            var width = new FloatMap(discharge.Size);
            for (int i = 0; i < width.Data.Length; i++)
                width.Data[i] = WidthAt(discharge.Data[i]);
            return width;
        }
    }
}
