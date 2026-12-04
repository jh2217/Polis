using System;
using System.Collections.Generic;
using Polis.Sim.Grids;

namespace Polis.Sim.Water
{
    /// <summary>
    /// The water transfers (gates and channels) on a map. The surface water reads them every tick, so adding, removing or
    /// adjusting one needs no recompute of the ground's hydrology: the water follows from the next tick.
    /// </summary>
    internal sealed class WaterTransfers
    {
        // The map's vertices, one more each way than its tiles.
        private readonly MapSize _vertices;
        private readonly List<WaterTransfer> _transfers = new List<WaterTransfer>();

        /// <summary>The transfers, in the order added; where several drain one body, they draw on it in this order.</summary>
        public IReadOnlyList<WaterTransfer> All => _transfers;

        /// <summary>No transfers, on a map of the given size in tiles.</summary>
        public WaterTransfers(MapSize size)
        {
            _vertices = new MapSize(size.X + 1, size.Y + 1);
        }

        /// <summary>Adds a transfer after all the others.</summary>
        /// <exception cref="ArgumentNullException">transfer is null.</exception>
        /// <exception cref="ArgumentException">transfer is already on the map.</exception>
        /// <exception cref="ArgumentOutOfRangeException">transfer reaches a vertex off the map.</exception>
        public void Add(WaterTransfer transfer)
        {
            if (transfer == null) throw new ArgumentNullException(nameof(transfer));
            if (_transfers.Contains(transfer)) throw new ArgumentException("The transfer is already on the map.", nameof(transfer));
            foreach (var (x, y) in transfer.Vertices)
                if (!_vertices.Contains(x, y))
                    throw new ArgumentOutOfRangeException(nameof(transfer), $"The transfer reaches ({x}, {y}), off a map of {_vertices.X - 1} by {_vertices.Y - 1} tiles.");
            _transfers.Add(transfer);
        }

        /// <summary>Removes a transfer; true if it was on the map.</summary>
        public bool Remove(WaterTransfer transfer) => _transfers.Remove(transfer);
    }
}
