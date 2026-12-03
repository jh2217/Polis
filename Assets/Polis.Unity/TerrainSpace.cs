using Polis.Sim.City;
using UnityEngine;

namespace Polis.Unity
{
    /// <summary>
    /// Where the map lies in the world, relative to its MapHost: one world unit per tile, x east and z north, and
    /// heights in height steps scaled to tile widths (TileShape.HeightStepInTileWidths), so the terrain keeps its
    /// true proportions.
    /// </summary>
    public static class TerrainSpace
    {
        /// <summary>The world position of the point (x, y) on the map, in tiles, at the given height in height steps.</summary>
        public static Vector3 Position(float x, float y, float height) =>
            new Vector3(x, height * TileShape.HeightStepInTileWidths, y);

        /// <summary>The vertex nearest a position on the map, as a position relative to the map's origin (the inverse of Position's x and y, in tiles).</summary>
        public static (int x, int y) VertexAt(Vector3 position) =>
            (Mathf.RoundToInt(position.x), Mathf.RoundToInt(position.z));
    }
}
