using System;

namespace Polis.Sim.Grids
{
    /// <summary>
    /// The real size of a map's tiles and height steps. Algorithms shared by the world map and the city map take one,
    /// so they work at either scale.
    /// </summary>
    internal readonly struct GridScale
    {
        /// <summary>The width of one tile in metres; vertices are one tile apart.</summary>
        public readonly float MetersPerTile;
        /// <summary>The height of one height step in metres.</summary>
        public readonly float MetersPerHeightStep;

        public GridScale(float metersPerTile, float metersPerHeightStep)
        {
            MetersPerTile = metersPerTile;
            MetersPerHeightStep = metersPerHeightStep;
        }

        /// <summary>The whole number of height steps nearest to the given height in metres.</summary>
        public int HeightStepsIn(float meters) => (int)Math.Round(meters / MetersPerHeightStep);
    }
}
