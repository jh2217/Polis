using Polis.Sim.Grids;

namespace Polis.Sim.Climate
{
    /// <summary>
    /// Builds a temperature field in degrees C, and a temperature index in [0, 1] derived from it (see ClimateIndex).
    /// Across a map a few km wide the region's temperature only changes with height: the air cools by
    /// Atmosphere.CoolingPerKilometer as the ground rises.
    /// </summary>
    internal static class TemperatureGenerator
    {
        /// <summary>What Generate produces.</summary>
        public readonly struct Result
        {
            /// <summary>Temperature at each vertex, in degrees C.</summary>
            public readonly FloatMap Temperature;
            /// <summary>Temperature mapped to [0, 1] (see ClimateIndex.TemperatureIndexOf).</summary>
            public readonly FloatMap TemperatureIndex;

            public Result(FloatMap temperature, FloatMap temperatureIndex)
            {
                Temperature = temperature;
                TemperatureIndex = temperatureIndex;
            }
        }

        /// <param name="heights">Vertex heights in height steps above siteElevation; the result has the same vertex layout.</param>
        /// <param name="siteElevation">The elevation of height 0, in metres above sea level.</param>
        /// <param name="scale">The height of a height step, which turns heights into metres.</param>
        public static Result Generate(HeightMap heights, float siteElevation, ClimateSettings climate, GridScale scale)
        {
            climate = climate.Validated();
            var temperature = new FloatMap(heights.Size);
            for (int y = 0; y < temperature.VertexSize.Y; y++)
            for (int x = 0; x < temperature.VertexSize.X; x++)
                temperature[x, y] = TemperatureAtElevation(siteElevation + heights[x, y] * scale.MetersPerHeightStep, climate);
            return new Result(temperature, ClimateIndex.TemperatureIndexOf(temperature));
        }

        /// <summary>The temperature in degrees C at the given elevation in metres above sea level: sea level cooled by the lapse rate.</summary>
        public static float TemperatureAtElevation(float meters, ClimateSettings climate)
        {
            climate = climate.Validated();
            return climate.SeaLevelTemperature - Atmosphere.CoolingPerKilometer * meters / 1000f;
        }
    }
}
