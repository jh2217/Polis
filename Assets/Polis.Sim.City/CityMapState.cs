using System;
using System.Collections.Generic;
using Polis.Sim.Grids;
using Polis.Sim.Hydrology;

namespace Polis.Sim.City
{
    /// <summary>The generated state of a city map. Components that react to a new map read from this.</summary>
    public sealed class CityMapState
    {
        /// <summary>Height at every vertex, in height steps above the map's lowest possible ground.</summary>
        public HeightMap Heights { get; }

        /// <summary>
        /// Heights with every depression filled to the level at which it overflows, so water can reach the map's edge,
        /// or the major river, from every vertex without going uphill. Where it is above Heights, a lake could stand.
        /// </summary>
        public HeightMap FilledHeights { get; }

        /// <summary>
        /// The water flowing through every vertex in cubic metres per second: the runoff of all the land that drains
        /// through it, the vertex's own included.
        /// </summary>
        public FloatMap Discharge { get; }

        /// <summary>
        /// The water each vertex adds to the streams in cubic metres per second: its own tile's runoff, plus the major
        /// river's inflow at the vertex where it enters. Discharge is this gathered downstream.
        /// </summary>
        public FloatMap LocalDischarge { get; }

        /// <summary>The direction water flows from every vertex, over FilledHeights.</summary>
        internal FlowDirections Flow { get; }

        /// <summary>The major river's vertices from where it enters to where it leaves; empty without a major river.</summary>
        internal IReadOnlyList<(int x, int y)> RiverCourse { get; }

        /// <summary>The edge of the map the major river enters by.</summary>
        internal CardinalDirection RiverEntrySide { get; }

        /// <summary>The width in metres of the stream or river at every vertex, or 0 where none runs.</summary>
        public FloatMap StreamWidth { get; }

        /// <summary>Flatness in [0, 1] at every vertex; the generator lets less fine detail through where it is high.</summary>
        public FloatMap Flatness { get; }

        /// <summary>How hard the ground is to wear away at every vertex, from 0 (soft) to 1 (hard).</summary>
        public FloatMap RockHardness { get; }

        /// <summary>Temperature in degrees C at every vertex.</summary>
        public FloatMap Temperature { get; }

        /// <summary>Temperature index in [0, 1] at every vertex, from cold to hot: Temperature on a fixed scale.</summary>
        public FloatMap TemperatureIndex { get; }

        /// <summary>
        /// Precipitation at every vertex, in mm per year: the region's precipitation, the same across a city map.
        /// </summary>
        public FloatMap Precipitation { get; }

        /// <summary>Precipitation index in [0, 1] at every vertex, from dry to wet: Precipitation on a fixed scale.</summary>
        public FloatMap PrecipitationIndex { get; }

        /// <summary>
        /// Relative humidity in [0, 1] of the air at ground level at every vertex. Cold ground reads more humid than warm
        /// ground under the same air; 1 means the ground is in cloud or fog.
        /// </summary>
        public FloatMap SurfaceHumidity { get; }

        /// <summary>Map size in tiles.</summary>
        public MapSize Size => Heights.Size;

        /// <summary>Highest vertex height in the map, in height steps (see CityScale.MetersPerHeightStep) above its lowest possible ground.</summary>
        public int MaxHeight { get; }

        internal CityMapState(HeightMap heights, HeightMap filledHeights, FloatMap discharge, FloatMap localDischarge, FlowDirections flow, IReadOnlyList<(int x, int y)> riverCourse, CardinalDirection riverEntrySide, FloatMap streamWidth, FloatMap flatness, FloatMap rockHardness, FloatMap temperature, FloatMap temperatureIndex, FloatMap precipitation, FloatMap precipitationIndex, FloatMap surfaceHumidity)
        {
            Heights = heights ?? throw new ArgumentNullException(nameof(heights));
            FilledHeights = filledHeights ?? throw new ArgumentNullException(nameof(filledHeights));
            Discharge = discharge ?? throw new ArgumentNullException(nameof(discharge));
            LocalDischarge = localDischarge ?? throw new ArgumentNullException(nameof(localDischarge));
            Flow = flow ?? throw new ArgumentNullException(nameof(flow));
            RiverCourse = riverCourse ?? throw new ArgumentNullException(nameof(riverCourse));
            RiverEntrySide = riverEntrySide;
            StreamWidth = streamWidth ?? throw new ArgumentNullException(nameof(streamWidth));
            Flatness = flatness ?? throw new ArgumentNullException(nameof(flatness));
            RockHardness = rockHardness ?? throw new ArgumentNullException(nameof(rockHardness));
            Temperature = temperature ?? throw new ArgumentNullException(nameof(temperature));
            TemperatureIndex = temperatureIndex ?? throw new ArgumentNullException(nameof(temperatureIndex));
            Precipitation = precipitation ?? throw new ArgumentNullException(nameof(precipitation));
            PrecipitationIndex = precipitationIndex ?? throw new ArgumentNullException(nameof(precipitationIndex));
            SurfaceHumidity = surfaceHumidity ?? throw new ArgumentNullException(nameof(surfaceHumidity));
            foreach (int h in heights.Data)
                if (h > MaxHeight) MaxHeight = h;
        }
    }
}
