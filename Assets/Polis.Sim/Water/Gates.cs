using System;
using System.Collections.Generic;
using Polis.Sim.Grids;

namespace Polis.Sim.Water
{
    /// <summary>
    /// The gates on a map. The surface water reads them every tick, so adding, removing or adjusting a gate needs no
    /// recompute of the ground's hydrology: the water follows from the next tick.
    /// </summary>
    internal sealed class Gates
    {
        // The map's vertices, one more each way than its tiles.
        private readonly MapSize _vertices;
        private readonly List<Gate> _gates = new List<Gate>();

        /// <summary>The gates, in the order added; where several drain one body, they draw on it in this order.</summary>
        public IReadOnlyList<Gate> All => _gates;

        /// <summary>No gates, on a map of the given size in tiles.</summary>
        public Gates(MapSize size)
        {
            _vertices = new MapSize(size.X + 1, size.Y + 1);
        }

        /// <summary>Adds a gate after all the others.</summary>
        /// <exception cref="ArgumentNullException">gate is null.</exception>
        /// <exception cref="ArgumentException">gate is already on the map.</exception>
        /// <exception cref="ArgumentOutOfRangeException">gate's inlet or outlet lies off the map.</exception>
        public void Add(Gate gate)
        {
            if (gate == null) throw new ArgumentNullException(nameof(gate));
            if (_gates.Contains(gate)) throw new ArgumentException("The gate is already on the map.", nameof(gate));
            foreach (var (x, y) in new[] { gate.Inlet, gate.Outlet })
                if (!_vertices.Contains(x, y))
                    throw new ArgumentOutOfRangeException(nameof(gate), $"The gate reaches ({x}, {y}), off a map of {_vertices.X - 1} by {_vertices.Y - 1} tiles.");
            _gates.Add(gate);
        }

        /// <summary>Removes a gate; true if it was on the map.</summary>
        public bool Remove(Gate gate) => _gates.Remove(gate);
    }
}
