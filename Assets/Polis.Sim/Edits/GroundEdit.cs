using System;
using System.Collections.Generic;
using System.Linq;
using Polis.Sim.Grids;

namespace Polis.Sim.Edits
{
    /// <summary>
    /// One change the player makes to the ground's height, kept apart from the generated terrain (see GroundEdits):
    /// the vertices it covers, and the height in height steps it raises them to (a dam's crest) or lowers them to (a
    /// canal's bed). Ground already at or beyond that height is left as it is. Immutable.
    /// </summary>
    internal sealed class GroundEdit
    {
        /// <summary>The vertices the edit covers, each once.</summary>
        public IReadOnlyList<(int x, int y)> Vertices { get; }

        /// <summary>The height the edit brings its vertices to, in height steps.</summary>
        public int Height { get; }

        /// <summary>True if the edit raises ground below Height to it; false if it lowers ground above Height to it.</summary>
        public bool Raises { get; }

        private GroundEdit(IEnumerable<(int x, int y)> vertices, int height, bool raises)
        {
            if (vertices == null) throw new ArgumentNullException(nameof(vertices));
            Vertices = vertices.Distinct().ToArray();
            if (Vertices.Count == 0) throw new ArgumentException("An edit covers at least one vertex.", nameof(vertices));
            if (height < 0) throw new ArgumentOutOfRangeException(nameof(height), height, "A height is at least 0 height steps.");
            Height = height;
            Raises = raises;
        }

        /// <summary>Raises the ground at the vertices to height steps where it is lower, as a dam does to its crest.</summary>
        /// <exception cref="ArgumentException">vertices is empty.</exception>
        /// <exception cref="ArgumentOutOfRangeException">height is negative.</exception>
        public static GroundEdit Raise(IEnumerable<(int x, int y)> vertices, int height) => new GroundEdit(vertices, height, true);

        /// <summary>Lowers the ground at the vertices to height steps where it is higher, as a canal does to its bed.</summary>
        /// <exception cref="ArgumentException">vertices is empty.</exception>
        /// <exception cref="ArgumentOutOfRangeException">height is negative.</exception>
        public static GroundEdit Lower(IEnumerable<(int x, int y)> vertices, int height) => new GroundEdit(vertices, height, false);

        /// <summary>The height of ground at `height` steps once this edit applies to it, in height steps.</summary>
        public int Applied(int height) => Raises ? Math.Max(height, Height) : Math.Min(height, Height);

        /// <summary>Applies the edit to the ground, changing it in place.</summary>
        /// <exception cref="ArgumentOutOfRangeException">The edit covers a vertex outside the ground.</exception>
        public void ApplyTo(HeightMap ground)
        {
            foreach (var (x, y) in Vertices)
            {
                if (!ground.InBounds(x, y))
                    throw new ArgumentOutOfRangeException(nameof(ground), $"An edit covers ({x}, {y}), outside a map of {ground.Size.X} by {ground.Size.Y} tiles.");
                ground[x, y] = Applied(ground[x, y]);
            }
        }
    }
}
