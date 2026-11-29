using System;
using NUnit.Framework;
using Polis.Sim.Grids;

namespace Polis.Sim.Tests.Grids
{
    public class CardinalDirectionsTests
    {
        [Test]
        public void OfStep_IsTheDirectionWhoseStepItIs()
        {
            foreach (CardinalDirection direction in Enum.GetValues(typeof(CardinalDirection)))
            {
                var (dx, dy) = direction.Step();
                Assert.AreEqual(direction, CardinalDirections.OfStep(dx, dy));
            }
        }

        [TestCase(0, 0)]
        [TestCase(1, 1)]
        [TestCase(-1, 1)]
        [TestCase(2, 0)]
        [TestCase(0, -3)]
        public void OfStep_RejectsAnythingButOneVertexAlongAnAxis(int dx, int dy)
        {
            Assert.Throws<ArgumentException>(() => CardinalDirections.OfStep(dx, dy));
        }

        [Test]
        public void All_HoldsEachDirectionOnce_InTheOrderTheyAreDeclared()
        {
            CollectionAssert.AreEqual(Enum.GetValues(typeof(CardinalDirection)), CardinalDirections.All.ToArray());
        }
    }
}
