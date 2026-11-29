using Polis.Sim.Grids;

namespace Polis.Sim.Terrain
{
    /// <summary>
    /// Rounds continuous elevation in metres to whole height steps above the site elevation (the map's lowest possible
    /// ground, height 0), the terrain's final form: the mesh, hydrology and everything after them work in steps. Done once, after every step that shapes the ground, so that changes
    /// smaller than a step add up instead of being rounded away one by one.
    /// </summary>
    internal static class HeightSteps
    {
        /// <summary>The height at every vertex in the nearest whole number of height steps above lowestElevation.</summary>
        /// <param name="elevation">Elevation at every vertex in metres above sea level.</param>
        /// <param name="lowestElevation">The elevation of height 0, in metres above sea level.</param>
        public static HeightMap Of(FloatMap elevation, float lowestElevation, GridScale scale)
        {
            var heights = new HeightMap(elevation.Size);
            for (int i = 0; i < heights.Data.Length; i++)
                heights.Data[i] = scale.HeightStepsIn(elevation.Data[i] - lowestElevation);
            return heights;
        }
    }
}
