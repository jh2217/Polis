using System;

namespace Polis.Sim.Grids
{
    /// <summary>
    /// The size of a grid, X columns by Y rows: a map's tiles, or its vertices (a map's VertexSize, one more each way).
    /// Its values are stored row by row in one flat array, and Index is the one place that layout is written.
    /// Unrelated to terrain elevation.
    /// </summary>
    public readonly struct MapSize
    {
        /// <summary>The number of columns.</summary>
        public readonly int X;
        /// <summary>The number of rows.</summary>
        public readonly int Y;

        /// <exception cref="ArgumentOutOfRangeException">x or y is negative.</exception>
        public MapSize(int x, int y)
        {
            if (x < 0) throw new ArgumentOutOfRangeException(nameof(x), x, "A grid cannot have fewer than 0 columns.");
            if (y < 0) throw new ArgumentOutOfRangeException(nameof(y), y, "A grid cannot have fewer than 0 rows.");
            X = x;
            Y = y;
        }

        /// <summary>Total number of places in the grid.</summary>
        public int Count => X * Y;

        /// <summary>Whether the grid is at least as large as other in both directions.</summary>
        public bool AtLeast(MapSize other) => X >= other.X && Y >= other.Y;

        /// <summary>Whether (x, y) is a place in the grid.</summary>
        public bool Contains(int x, int y) => x >= 0 && y >= 0 && x < X && y < Y;

        /// <summary>Whether (x, y) is in the grid's outermost row or column.</summary>
        public bool OnEdge(int x, int y) => x == 0 || y == 0 || x == X - 1 || y == Y - 1;

        /// <summary>The position of (x, y) in the grid's flat array, row by row from (0, 0).</summary>
        public int Index(int x, int y) => y * X + x;
    }
}
