using System;
using Polis.Sim.Grids;

namespace Polis.Sim.Hydrology
{
    /// <summary>
    /// The part of precipitation that runs off into streams instead of evaporating from the ground and plants, from
    /// Turc's formula (1954) for long-term annual evaporation: evaporation rises with warmth, and dry ground loses
    /// nearly all its rain while wet ground can lose only so much. Fitted on catchments across climates, so it holds
    /// for the world map and the city map alike.
    /// </summary>
    internal static class Runoff
    {
        // Turc's evaporating power of the air in mm per year at mean temperature T: 300 + 25 T + 0.05 T^3.
        private const float EvaporatingPowerAtZero = 300f;
        private const float EvaporatingPowerPerDegree = 25f;
        private const float EvaporatingPowerPerDegreeCubed = 0.05f;
        // Turc's constant: how close evaporation can come to all the rain in dry climates.
        private const float DryLimit = 0.9f;
        // Below about -10 degrees C the formula's evaporating power reaches zero; it stays at this floor in mm per year.
        private const float MinEvaporatingPower = 1f;

        /// <summary>Runoff in mm per year from annual precipitation in mm per year at a mean temperature in degrees C.</summary>
        public static float At(float precipitation, float temperature)
        {
            if (precipitation <= 0f) return 0f;
            float ratio = precipitation / EvaporatingPower(temperature);
            float evaporation = precipitation / (float)Math.Sqrt(DryLimit + ratio * ratio);
            return Math.Max(0f, precipitation - evaporation);
        }

        /// <summary>
        /// Turc's evaporating power of the air in mm per year at a mean temperature in degrees C: the most water it can
        /// take up in a year, and so the evaporation from open water, which never runs short (about 840 mm at 15 C, in
        /// the range real temperate lakes lose). At least 1 mm, which it reaches below about -10 C.
        /// </summary>
        public static float EvaporatingPower(float temperature) =>
            Math.Max(MinEvaporatingPower,
                EvaporatingPowerAtZero + EvaporatingPowerPerDegree * temperature + EvaporatingPowerPerDegreeCubed * temperature * temperature * temperature);

        /// <summary>Runoff at every vertex in mm per year.</summary>
        /// <param name="precipitation">Precipitation at every vertex in mm per year.</param>
        /// <param name="temperature">Mean temperature at every vertex in degrees C, with the same vertex layout.</param>
        public static FloatMap Of(FloatMap precipitation, FloatMap temperature)
        {
            var runoff = new FloatMap(precipitation.Size);
            for (int i = 0; i < runoff.Data.Length; i++)
                runoff.Data[i] = At(precipitation.Data[i], temperature.Data[i]);
            return runoff;
        }
    }
}
