using System;

namespace Polis.Sim.Grids
{
    /// <summary>The four directions along the grid's axes as a set, and the direction of a step.</summary>
    internal static class CardinalDirections
    {
        private static readonly CardinalDirection[] Values = (CardinalDirection[])Enum.GetValues(typeof(CardinalDirection));

        /// <summary>The four directions, in the order they are declared.</summary>
        public static ReadOnlySpan<CardinalDirection> All => Values;

        /// <summary>The direction of a step of (dx, dy): the inverse of CardinalDirectionExtensions.Step.</summary>
        /// <exception cref="ArgumentException">The step is not one vertex along an axis.</exception>
        public static CardinalDirection OfStep(int dx, int dy)
        {
            switch ((dx, dy))
            {
                case (-1, 0): return CardinalDirection.West;
                case (1, 0): return CardinalDirection.East;
                case (0, -1): return CardinalDirection.South;
                case (0, 1): return CardinalDirection.North;
                default: throw new ArgumentException($"A step of ({dx}, {dy}) is not one vertex along an axis.");
            }
        }
    }
}
