using Polis.Sim.Grids;

namespace Polis.Sim.Hydrology
{
    /// <summary>
    /// The direction water flows from every vertex of the grid, toward one of its neighbours, or none where it
    /// leaves the map. Same vertex layout as HeightMap. Indexer and Index take vertex coordinates.
    /// </summary>
    internal sealed class FlowDirections
    {
        private const sbyte LeavesMap = -1;

        /// <summary>Map dimensions in tiles.</summary>
        public readonly MapSize Size;
        /// <summary>Vertex-grid dimensions: one more than Size in each direction.</summary>
        public readonly MapSize VertexSize;

        // One byte per vertex: the CompassDirection, or LeavesMap.
        private readonly sbyte[] _data;

        /// <summary>A grid where water leaves the map from every vertex until directions are set.</summary>
        public FlowDirections(MapSize size)
        {
            Size = size;
            VertexSize = new MapSize(size.X + 1, size.Y + 1);
            _data = new sbyte[VertexSize.Count];
            for (int i = 0; i < _data.Length; i++) _data[i] = LeavesMap;
        }

        public int Index(int vx, int vy) => vy * VertexSize.X + vx;

        public bool InBounds(int vx, int vy) => vx >= 0 && vy >= 0 && vx < VertexSize.X && vy < VertexSize.Y;

        /// <summary>The direction water flows from the vertex, or null where it leaves the map.</summary>
        public CompassDirection? this[int vx, int vy]
        {
            get
            {
                sbyte value = _data[Index(vx, vy)];
                return value == LeavesMap ? (CompassDirection?)null : (CompassDirection)value;
            }
            set => _data[Index(vx, vy)] = value.HasValue ? (sbyte)value.Value : LeavesMap;
        }

        /// <summary>The vertex water flows to from (vx, vy), or null where it leaves the map.</summary>
        public (int x, int y)? Downstream(int vx, int vy)
        {
            var direction = this[vx, vy];
            if (!direction.HasValue) return null;
            var (dx, dy) = direction.Value.Step();
            return (vx + dx, vy + dy);
        }
    }
}
