using System;
using System.Collections.Generic;
using Polis.Sim.Grids;

namespace Polis.Sim.Hydrology
{
    /// <summary>
    /// Keeps a major river's bed from rising toward its exit once the terrain is in whole height steps. Rounding a bed
    /// that falls gently can leave a vertex a step above the one before it where the course zigzags across a step's
    /// edge; such a vertex is lowered to the one before. Only ever lowers the river's own vertices, and leaves a bed
    /// that already falls steadily as it is.
    /// </summary>
    internal static class RiverBed
    {
        /// <summary>A copy of heights with the river's vertices lowered where they rise above the vertex before them.</summary>
        /// <param name="river">The river's vertices from entry to exit.</param>
        public static HeightMap Enforced(HeightMap heights, IReadOnlyList<(int x, int y)> river)
        {
            var result = heights.Copy();

            for (int i = 1; i < river.Count; i++)
            {
                var (x, y) = river[i];
                var (px, py) = river[i - 1];
                result[x, y] = Math.Min(result[x, y], result[px, py]);
            }
            return result;
        }
    }
}
