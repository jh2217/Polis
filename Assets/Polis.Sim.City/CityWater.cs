using System;
using Polis.Sim.Grids;
using Polis.Sim.Water;

namespace Polis.Sim.City
{
    /// <summary>
    /// The water on a city map: its rivers, streams and lakes, at the city's scale. Starts settled, with every lake
    /// at its balance level and the rivers carrying their discharge; each Tick advances it by one hour of game time.
    /// </summary>
    public sealed class CityWater
    {
        private readonly SurfaceWater _water;

        /// <summary>The map the water lies on.</summary>
        public CityMapState Map { get; }

        /// <summary>The water of a newly generated map, settled.</summary>
        /// <exception cref="ArgumentNullException">map is null.</exception>
        public CityWater(CityMapState map)
        {
            Map = map ?? throw new ArgumentNullException(nameof(map));
            _water = new SurfaceWater(map.Heights, map.FilledHeights, map.Flow, map.LocalDischarge, map.Precipitation, map.Temperature, CityScale.Grid);
            _water.StartAtBalance();
        }

        /// <summary>Advances the water by one hour of game time.</summary>
        public void Tick() => _water.Tick();

        /// <summary>The depth of the water at every vertex in metres; 0 where the ground is dry.</summary>
        public FloatMap Depth() => _water.Depth();

        /// <summary>
        /// The height of the water's surface at every vertex, in height steps (CityScale.MetersPerHeightStep) above the
        /// map's lowest possible ground, with a fraction for the depth: the ground's height where it is dry.
        /// </summary>
        public FloatMap SurfaceHeight()
        {
            var depth = _water.Depth();
            var surface = new FloatMap(Map.Size);
            for (int i = 0; i < surface.Data.Length; i++)
                surface.Data[i] = Map.Heights.Data[i] + depth.Data[i] / CityScale.MetersPerHeightStep;
            return surface;
        }
    }
}
