using System;
using System.Collections.Generic;
using NUnit.Framework;
using Polis.Sim.Grids;

namespace Polis.Sim.Tests.Grids
{
    public class CardinalDirectionExtensionsTests
    {
        private static readonly CardinalDirection[] All = (CardinalDirection[])Enum.GetValues(typeof(CardinalDirection));

        [TestCase(CardinalDirection.West, -1, 0)]
        [TestCase(CardinalDirection.East, 1, 0)]
        [TestCase(CardinalDirection.South, 0, -1)]
        [TestCase(CardinalDirection.North, 0, 1)]
        public void Step_MovesOneVertexAlongAnAxis(CardinalDirection direction, int dx, int dy)
        {
            Assert.AreEqual((dx, dy), direction.Step());
        }

        [Test]
        public void Step_IsDifferentForEveryDirection()
        {
            var steps = new HashSet<(int, int)>();
            foreach (var direction in All) steps.Add(direction.Step());
            Assert.AreEqual(4, steps.Count);
        }

        [TestCase(CardinalDirection.West, CardinalDirection.East)]
        [TestCase(CardinalDirection.East, CardinalDirection.West)]
        [TestCase(CardinalDirection.South, CardinalDirection.North)]
        [TestCase(CardinalDirection.North, CardinalDirection.South)]
        public void Opposite_PointsTheOtherWay(CardinalDirection direction, CardinalDirection opposite)
        {
            Assert.AreEqual(opposite, direction.Opposite());
        }

        [Test]
        public void Opposite_ReversesTheStep()
        {
            foreach (var direction in All)
            {
                var (dx, dy) = direction.Step();
                Assert.AreEqual((-dx, -dy), direction.Opposite().Step(), direction.ToString());
            }
        }

        [Test]
        public void UndefinedDirection_Throws()
        {
            var undefined = (CardinalDirection)99;

            Assert.Throws<ArgumentOutOfRangeException>(() => undefined.Step());
            Assert.Throws<ArgumentOutOfRangeException>(() => undefined.Opposite());
        }
    }
}
