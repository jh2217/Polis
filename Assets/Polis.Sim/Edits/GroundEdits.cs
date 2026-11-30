using System;
using System.Collections.Generic;
using Polis.Sim.Grids;

namespace Polis.Sim.Edits
{
    /// <summary>
    /// The edit layer: every change the player has made to the ground's height, in the order made. The generated
    /// terrain is never changed; the water reads the effective ground, the terrain with these edits applied in order,
    /// so where two edits cover a vertex the later one has the last word. Removing an edit (undoing it, or a dam
    /// destroyed) brings back the ground as it would be without it.
    /// </summary>
    internal sealed class GroundEdits
    {
        private readonly List<GroundEdit> _edits = new List<GroundEdit>();

        /// <summary>The edits, oldest first.</summary>
        public IReadOnlyList<GroundEdit> All => _edits;

        /// <summary>Adds an edit after all the others.</summary>
        /// <exception cref="ArgumentNullException">edit is null.</exception>
        /// <exception cref="ArgumentException">edit is already in the layer.</exception>
        public void Add(GroundEdit edit)
        {
            if (edit == null) throw new ArgumentNullException(nameof(edit));
            if (_edits.Contains(edit)) throw new ArgumentException("The edit is already in the layer.", nameof(edit));
            _edits.Add(edit);
        }

        /// <summary>Removes an edit; true if it was in the layer.</summary>
        public bool Remove(GroundEdit edit) => _edits.Remove(edit);

        /// <summary>The effective ground: a new map of the terrain with every edit applied in order. The terrain is unchanged.</summary>
        /// <exception cref="ArgumentOutOfRangeException">An edit covers a vertex outside the terrain.</exception>
        public HeightMap Applied(HeightMap terrain)
        {
            var ground = terrain.Copy();
            foreach (var edit in _edits)
            foreach (var (x, y) in edit.Vertices)
            {
                if (!ground.InBounds(x, y))
                    throw new ArgumentOutOfRangeException(nameof(terrain), $"An edit covers ({x}, {y}), outside a map of {terrain.Size.X} by {terrain.Size.Y} tiles.");
                ground[x, y] = edit.Applied(ground[x, y]);
            }
            return ground;
        }
    }
}
