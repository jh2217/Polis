using System;
using Polis.Sim.Climate;
using Polis.Sim.Grids;
using Polis.Sim.Hydrology;
using Polis.Sim.Terrain;

namespace Polis.Sim
{
    /// <summary>Runs the generators in order (elevation, rounded to height steps, temperature, precipitation, then the water: pit filling, flow routing, runoff, discharge and rivers) and gathers their output into a MapState.</summary>
    public static class MapGenerator
    {
        /// <param name="size">Map size in tiles.</param>
        /// <param name="rng">Source of the map's seed when Elevation.UseSeed is false.</param>
        public static MapState Generate(MapSize size, SimRng rng, MapSettings settings)
        {
            settings = settings.Validated();
            var elevation = ElevationGenerator.Generate(size, rng, settings.Elevation, CityScale.Grid);
            var heights = HeightSteps.Of(elevation.Elevation, CityScale.Grid);
            var temperature = TemperatureGenerator.Generate(heights, settings.Climate);
            var precipitation = PrecipitationGenerator.Generate(temperature.Temperature, settings.Climate);
            var filledHeights = PitFilling.Filled(heights);
            var flow = FlowDirectionGenerator.Generate(filledHeights);
            var runoff = Runoff.Of(precipitation.Precipitation, temperature.Temperature);
            var discharge = FlowAccumulation.Discharge(flow, runoff, CityScale.Grid);
            return new MapState(heights, filledHeights, discharge, Rivers.Width(discharge), elevation.Flatness, temperature.Temperature, temperature.TemperatureIndex, precipitation.Precipitation, precipitation.PrecipitationIndex, precipitation.SurfaceHumidity);
        }
    }
}
