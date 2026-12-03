using Polis.Sim.Grids;

namespace Polis.Sim.City
{
    /// <summary>
    /// What a dam would flood once built and its reservoir full (CityWater.PreviewDam): the ground whose water level it
    /// would raise. It is what the reservoir can hold, not what will have run into it by any given season. The three maps
    /// are what a water surface is drawn from.
    /// </summary>
    public sealed class DamFlood
    {
        /// <summary>The ground with the dam on it, in height steps.</summary>
        public HeightMap Ground { get; }

        /// <summary>The water's surface where the dam would flood, in height steps above the map's lowest possible ground; Ground elsewhere.</summary>
        public FloatMap SurfaceHeight { get; }

        /// <summary>The depth of the water in metres where the dam would flood; 0 elsewhere.</summary>
        public FloatMap Depth { get; }

        /// <summary>False if the dam would hold nothing back, such as one the water goes around.</summary>
        public bool FloodsAnything { get; }

        internal DamFlood(HeightMap ground, FloatMap surfaceHeight, FloatMap depth, bool floodsAnything)
        {
            Ground = ground;
            SurfaceHeight = surfaceHeight;
            Depth = depth;
            FloodsAnything = floodsAnything;
        }
    }
}
