namespace Polis.Sim.Grids
{
    /// <summary>
    /// Integer terrain heights defined at the grid's vertices, stored in one flat array.
    /// A map of X by Y tiles has (X + 1) by (Y + 1) vertices; each tile's shape comes from its four corners.
    /// Indexer and Index take vertex coordinates.
    /// </summary>
    public sealed class HeightMap
    {
        /// <summary>Map dimensions in tiles.</summary>
        public readonly MapSize Size;
        /// <summary>Vertex-grid dimensions: one more than Size in each direction.</summary>
        public readonly MapSize VertexSize;
        /// <summary>Height at each vertex, in whole height steps (GridScale.MetersPerHeightStep) above the map's lowest possible ground.</summary>
        public readonly int[] Data;

        public HeightMap(MapSize size)
        {
            Size = size;
            VertexSize = new MapSize(size.X + 1, size.Y + 1);
            Data = new int[VertexSize.Count];
        }

        public HeightMap(int x, int y) : this(new MapSize(x, y)) { }

        /// <summary>A new map with the same heights.</summary>
        internal HeightMap Copy()
        {
            var copy = new HeightMap(Size);
            System.Array.Copy(Data, copy.Data, Data.Length);
            return copy;
        }

        /// <summary>The heights as floats, one per vertex, in a new FloatMap with the same layout.</summary>
        public FloatMap ToFloatMap()
        {
            var floats = new FloatMap(Size);
            for (int i = 0; i < Data.Length; i++)
                floats.Data[i] = Data[i];
            return floats;
        }

        /// <summary>The position of vertex (vx, vy) in Data.</summary>
        public int Index(int vx, int vy) => VertexSize.Index(vx, vy);

        /// <summary>Whether (vx, vy) is a vertex of the grid.</summary>
        public bool InBounds(int vx, int vy) => VertexSize.Contains(vx, vy);

        public int this[int vx, int vy]
        {
            get => Data[Index(vx, vy)];
            set => Data[Index(vx, vy)] = value;
        }
    }
}
