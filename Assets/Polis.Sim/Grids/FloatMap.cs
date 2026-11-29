namespace Polis.Sim.Grids
{
    /// <summary>
    /// A float value at every vertex of the grid, stored in one flat array with the same layout as HeightMap:
    /// a map of X by Y tiles has (X + 1) by (Y + 1) vertices. Indexer and Index take vertex coordinates.
    /// </summary>
    public sealed class FloatMap
    {
        /// <summary>Map dimensions in tiles.</summary>
        public readonly MapSize Size;
        /// <summary>Vertex-grid dimensions: one more than Size in each direction.</summary>
        public readonly MapSize VertexSize;
        /// <summary>The values, one per vertex, row by row from (0, 0); Index gives a vertex's position.</summary>
        public readonly float[] Data;

        public FloatMap(MapSize size)
        {
            Size = size;
            VertexSize = new MapSize(size.X + 1, size.Y + 1);
            Data = new float[VertexSize.Count];
        }

        public FloatMap(int x, int y) : this(new MapSize(x, y)) { }

        /// <summary>The position of vertex (vx, vy) in Data.</summary>
        public int Index(int vx, int vy) => VertexSize.Index(vx, vy);

        /// <summary>Whether (vx, vy) is a vertex of the grid.</summary>
        public bool InBounds(int vx, int vy) => VertexSize.Contains(vx, vy);

        public float this[int vx, int vy]
        {
            get => Data[Index(vx, vy)];
            set => Data[Index(vx, vy)] = value;
        }

        /// <summary>A new map with the same values.</summary>
        internal FloatMap Copy()
        {
            var copy = new FloatMap(Size);
            System.Array.Copy(Data, copy.Data, Data.Length);
            return copy;
        }

        /// <summary>
        /// The value at a point between vertices, blended from the four vertices around it (bilinear). Points beyond
        /// the grid take the value at the nearest point on its edge.
        /// </summary>
        internal float Sample(float x, float y)
        {
            x = System.Math.Clamp(x, 0f, VertexSize.X - 1);
            y = System.Math.Clamp(y, 0f, VertexSize.Y - 1);
            int x0 = System.Math.Min((int)x, VertexSize.X - 1);
            int y0 = System.Math.Min((int)y, VertexSize.Y - 1);
            int x1 = System.Math.Min(x0 + 1, VertexSize.X - 1);
            int y1 = System.Math.Min(y0 + 1, VertexSize.Y - 1);
            float tx = x - x0;
            float ty = y - y0;
            float south = this[x0, y0] + (this[x1, y0] - this[x0, y0]) * tx;
            float north = this[x0, y1] + (this[x1, y1] - this[x0, y1]) * tx;
            return south + (north - south) * ty;
        }
    }
}
