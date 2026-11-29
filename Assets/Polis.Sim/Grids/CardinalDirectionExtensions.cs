using System;

namespace Polis.Sim.Grids
{
    /// <summary>Steps and reversals of the four directions along the grid's axes.</summary>
    internal static class CardinalDirectionExtensions
    {
        /// <summary>The direction pointing the opposite way: for an edge of the map, the edge across the map.</summary>
        public static CardinalDirection Opposite(this CardinalDirection direction)
        {
            switch (direction)
            {
                case CardinalDirection.West: return CardinalDirection.East;
                case CardinalDirection.East: return CardinalDirection.West;
                case CardinalDirection.South: return CardinalDirection.North;
                case CardinalDirection.North: return CardinalDirection.South;
                default: throw UndefinedDirection(direction);
            }
        }

        /// <summary>The change in (x, y) of one step toward the direction, where x increases east and y increases north.</summary>
        public static (int dx, int dy) Step(this CardinalDirection direction)
        {
            switch (direction)
            {
                case CardinalDirection.West: return (-1, 0);
                case CardinalDirection.East: return (1, 0);
                case CardinalDirection.South: return (0, -1);
                case CardinalDirection.North: return (0, 1);
                default: throw UndefinedDirection(direction);
            }
        }

        private static ArgumentOutOfRangeException UndefinedDirection(CardinalDirection direction) =>
            new ArgumentOutOfRangeException(nameof(direction), direction, "Not a defined cardinal direction.");
    }
}
