using Polis.Sim.Grids;

namespace Polis.Sim.Terrain
{
    /// <summary>
    /// Rounds continuous elevation in metres to whole height steps, the terrain's final form: the mesh, hydrology and
    /// everything after them work in steps. Done once, after every step that shapes the ground, so that changes
    /// smaller than a step add up instead of being rounded away one by one.
    /// </summary>
    internal static class HeightSteps
    {
        /// <summary>The height at every vertex in the nearest whole number of height steps.</summary>
        /// <param name="elevation">Elevation at every vertex in metres.</param>
        public static HeightMap Of(FloatMap elevation, GridScale scale)
        {
            var heights = new HeightMap(elevation.Size);
            for (int i = 0; i < heights.Data.Length; i++)
                heights.Data[i] = scale.HeightStepsIn(elevation.Data[i]);
            return heights;
        }
    }
}
