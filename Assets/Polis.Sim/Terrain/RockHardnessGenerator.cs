using Polis.Sim.Grids;

namespace Polis.Sim.Terrain
{
    /// <summary>
    /// How hard the ground is to wear away at every vertex, from 0 (soft) to 1 (hard), in patches of harder and softer
    /// ground about PatchSize metres across, as rock comes. Works at any scale.
    /// </summary>
    internal static class RockHardnessGenerator
    {
        // The typical width of a patch of harder or softer ground, in metres: a stylistic choice.
        private const float PatchSize = 200f;
        // Keeps the hardness independent of the terrain noise and the meanders while sharing the map's seed.
        private const ulong SeedSalt = 0x2545F4914F6CDD1DUL;

        /// <summary>The hardness at every vertex of a map of the given size, from 0 (soft) to 1 (hard).</summary>
        /// <param name="size">Map size in tiles; values are generated for every vertex, so (X + 1) by (Y + 1) of them.</param>
        /// <param name="scale">The real size of a tile, which turns PatchSize into tiles.</param>
        public static FloatMap Generate(MapSize size, ulong seed, GridScale scale)
        {
            var noise = new Noise(new SimRng(seed ^ SeedSalt).NextULong());
            // Noise cycles per vertex: vertices are a tile apart, so a patch spans PatchSize / MetersPerTile of them.
            float patches = scale.MetersPerTile / PatchSize;
            var hardness = new FloatMap(size);
            for (int y = 0; y < hardness.VertexSize.Y; y++)
            for (int x = 0; x < hardness.VertexSize.X; x++)
                hardness[x, y] = noise.Value(x * patches, y * patches);
            return hardness;
        }
    }
}
