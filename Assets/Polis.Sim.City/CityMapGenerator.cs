using System;
using Polis.Sim.Climate;
using Polis.Sim.Grids;
using Polis.Sim.Hydrology;
using Polis.Sim.Terrain;

namespace Polis.Sim.City
{
    /// <summary>Runs the generators in order (elevation with the major river's valley carved into it, rounded to height steps, temperature, precipitation, then the water: pit filling, flow routing, runoff, discharge and rivers) and gathers their output into a CityMapState. Every generator works at the city map's scale (CityScale).</summary>
    public static class CityMapGenerator
    {
        /// <summary>The smallest city map, in tiles each way: the room a major river needs to cross it.</summary>
        public static readonly MapSize MinMapSize = RiverPath.MinMapSize;

        /// <param name="size">Map size in tiles; at least MinMapSize.</param>
        /// <exception cref="ArgumentOutOfRangeException">size is smaller than MinMapSize in either direction.</exception>
        /// <param name="rng">Source of the map's seed when Elevation.UseSeed is false.</param>
        public static CityMapState Generate(MapSize size, SimRng rng, CityMapSettings settings)
        {
            if (!size.AtLeast(MinMapSize))
                throw new ArgumentOutOfRangeException(nameof(size), $"{size.X} by {size.Y}", $"A city map is at least {MinMapSize.X} by {MinMapSize.Y} tiles.");

            settings = settings.Validated();
            float siteElevation = settings.SiteElevation;
            var terrain = ElevationGenerator.Generate(size, rng, settings.Elevation, siteElevation, CityScale.Grid);
            var elevation = terrain.Elevation;
            var hardness = RockHardnessGenerator.Generate(size, terrain.Seed, CityScale.Grid);

            float inflow = settings.MajorRiver.Inflow;
            RiverPath majorRiver = null;
            if (inflow >= StreamChannel.MinDischarge)
            {
                float width = StreamChannel.WidthAt(inflow);
                majorRiver = RiverPath.Generate(elevation, hardness, settings.MajorRiver.EntrySide, settings.MajorRiver.ExitSide, width, terrain.Seed, CityScale.Grid);
                elevation = ValleyCarving.Carved(elevation, majorRiver, width, siteElevation, CityScale.Grid);
            }

            var heights = HeightSteps.Of(elevation, siteElevation, CityScale.Grid);
            if (majorRiver != null) heights = RiverBed.Enforced(heights, majorRiver.Vertices);

            var temperature = TemperatureGenerator.Generate(heights, siteElevation, settings.Climate, CityScale.Grid);
            var precipitation = PrecipitationGenerator.Generate(temperature.Temperature, settings.Climate);

            var riverCourse = majorRiver?.Vertices ?? Array.Empty<(int x, int y)>();
            var runoff = Runoff.Of(precipitation.Precipitation, temperature.Temperature);
            var localDischarge = FlowAccumulation.LocalDischarge(runoff, CityScale.Grid);
            if (majorRiver != null) localDischarge[majorRiver.Entry.x, majorRiver.Entry.y] += inflow;
            var water = CityHydrology.Of(heights, heights, riverCourse, settings.MajorRiver.EntrySide, localDischarge);
            var discharge = water.Discharge;

            return new CityMapState(heights, water.Filled, discharge, localDischarge, water.Flow, riverCourse, settings.MajorRiver.EntrySide, StreamChannel.WidthOf(discharge), terrain.Flatness, hardness, temperature.Temperature, temperature.TemperatureIndex, precipitation.Precipitation, precipitation.PrecipitationIndex, precipitation.SurfaceHumidity);
        }
    }
}
