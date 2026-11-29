using System;
using NUnit.Framework;
using Polis.Sim.Hydrology;

namespace Polis.Sim.Tests.Hydrology
{
    public class DrainageOrderTests
    {
        [Test]
        public void Of_PutsEveryNodeAfterAllTheNodesUpstreamOfIt()
        {
            // Two branches joining: 0 -> 2 -> 4, 1 -> 2, 3 -> 4, and 4 leaves; 5 leaves at once.
            int[] downstream = { 2, 2, 4, 4, -1, -1 };

            int[] order = DrainageOrder.Of(downstream);

            CollectionAssert.AreEquivalent(new[] { 0, 1, 2, 3, 4, 5 }, order);
            var position = new int[downstream.Length];
            for (int k = 0; k < order.Length; k++) position[order[k]] = k;
            for (int i = 0; i < downstream.Length; i++)
                if (downstream[i] >= 0) Assert.Less(position[i], position[downstream[i]], $"{i} comes after {downstream[i]}");
        }

        [Test]
        public void Of_ALongChain_ComesInItsOwnOrder()
        {
            var downstream = new int[100000];
            for (int i = 0; i < downstream.Length; i++) downstream[i] = i + 1 < downstream.Length ? i + 1 : -1;

            int[] order = DrainageOrder.Of(downstream);

            for (int i = 0; i < order.Length; i++) Assert.AreEqual(i, order[i]);
        }

        [Test]
        public void Of_NoNodes_IsEmpty()
        {
            Assert.IsEmpty(DrainageOrder.Of(new int[0]));
        }

        [Test]
        public void Of_RejectsWaterGoingRoundInACircle()
        {
            Assert.Throws<ArgumentException>(() => DrainageOrder.Of(new[] { 1, 2, 0, -1 }));
            Assert.Throws<ArgumentException>(() => DrainageOrder.Of(new[] { 0 }));
        }

        [Test]
        public void Of_RejectsAFlowToANodeThatDoesNotExist()
        {
            Assert.Throws<ArgumentException>(() => DrainageOrder.Of(new[] { 3, -1 }));
            Assert.Throws<ArgumentException>(() => DrainageOrder.Of(new[] { -2 }));
        }
    }
}
