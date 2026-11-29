using System;
using Polis.Sim.Grids;

namespace Polis.Sim.City
{
    /// <summary>
    /// The surface of one city tile, defined by the heights at its four corner vertices. Its slope limit and proportions
    /// are the city map's (CityScale).
    /// Corner names are H{dx}{dy}: H10 is the vertex at (tx + 1, ty).
    /// A tile whose corners are all at one height is flat; one whose corners differ by up to MaxSlope height steps
    /// (CliffRiseMeters) is a slope. If its raw corners differ by more, it is a cliff tile: its top is clamped to the
    /// highest corner minus MaxSlope, and the drop to the true vertex height shows up as a vertical wall along the
    /// tile edge (built by the renderer).
    /// </summary>
    public readonly struct TileShape
    {
        /// <summary>The steepest rise a tile may have across it, in metres; steeper is a cliff (45 degrees on 10 m tiles).</summary>
        public const float CliffRiseMeters = 10f;

        /// <summary>The steepest slope a tile may have, in whole height steps (CliffRiseMeters); anything steeper is a cliff.</summary>
        public const int MaxSlope = (int)(CliffRiseMeters / CityScale.MetersPerHeightStep);

        /// <summary>The world height of one height step, in tile widths (true proportions).</summary>
        public const float HeightStepInTileWidths = CityScale.MetersPerHeightStep / CityScale.MetersPerTile;

        public readonly int H00;
        public readonly int H10;
        public readonly int H01;
        public readonly int H11;

        /// <summary>True when the raw corner heights differ by more than MaxSlope.</summary>
        public readonly bool IsCliff;

        /// <summary>
        /// Whether the tile's top is split into its two triangles along the diagonal from H00 to H11, rather than from
        /// H10 to H01: the diagonal whose ends differ less in height, which avoids needless creases (on a tie, H00 to
        /// H11). Everything drawn on the tile's top follows the same split, so it lies flat on the same triangles.
        /// </summary>
        public bool SplitsAlong00To11 => Math.Abs(H00 - H11) <= Math.Abs(H10 - H01);

        private TileShape(int h00, int h10, int h01, int h11, bool isCliff)
        {
            H00 = h00;
            H10 = h10;
            H01 = h01;
            H11 = h11;
            IsCliff = isCliff;
        }

        /// <summary>The shape of every tile of the map, at map.Size.Index(tx, ty).</summary>
        public static TileShape[] AllOf(HeightMap map)
        {
            var tiles = map.Size;
            var shapes = new TileShape[tiles.Count];
            for (int ty = 0; ty < tiles.Y; ty++)
            for (int tx = 0; tx < tiles.X; tx++)
                shapes[tiles.Index(tx, ty)] = Of(map, tx, ty);
            return shapes;
        }

        /// <summary>The shape of tile (tx, ty), whose corners are the vertices (tx, ty) to (tx + 1, ty + 1).</summary>
        public static TileShape Of(HeightMap map, int tx, int ty)
        {
            int h00 = map[tx, ty];
            int h10 = map[tx + 1, ty];
            int h01 = map[tx, ty + 1];
            int h11 = map[tx + 1, ty + 1];

            int max = Math.Max(Math.Max(h00, h10), Math.Max(h01, h11));
            int min = Math.Min(Math.Min(h00, h10), Math.Min(h01, h11));
            int floor = max - MaxSlope;

            return new TileShape(
                Math.Max(h00, floor), Math.Max(h10, floor),
                Math.Max(h01, floor), Math.Max(h11, floor),
                max - min > MaxSlope);
        }
    }
}
