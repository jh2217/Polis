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

        [Test]
        public void TryOf_PutsEveryNodeAfterAllTheNodesFlowingOrLinkedIntoIt()
        {
            // Two chains, 0 -> 1 -> 2 and 3 -> 4 -> 5, with links from 4 to 0 and from 2 to 5 (as a gate's water
            // flowing from a body to an outlet on another branch).
            int[] downstream = { 1, 2, -1, 4, 5, -1 };
            var links = new[] { (4, 0), (2, 5) };

            Assert.IsTrue(DrainageOrder.TryOf(downstream, links, out int[] order));

            CollectionAssert.AreEquivalent(new[] { 0, 1, 2, 3, 4, 5 }, order);
            var position = new int[downstream.Length];
            for (int k = 0; k < order.Length; k++) position[order[k]] = k;
            for (int i = 0; i < downstream.Length; i++)
                if (downstream[i] >= 0) Assert.Less(position[i], position[downstream[i]], $"{i} comes after {downstream[i]}");
            foreach (var (from, to) in links) Assert.Less(position[from], position[to], $"{from} comes after {to}, which it links to");
        }

        [Test]
        public void TryOf_ALinkClosingACircle_IsFalse()
        {
            // 0 -> 1 -> 2, and a link from 2 back to 0.
            Assert.IsFalse(DrainageOrder.TryOf(new[] { 1, 2, -1 }, new[] { (2, 0) }, out int[] order));
            Assert.IsNull(order);
        }

        [Test]
        public void TryOf_RejectsALinkToOrFromANodeThatDoesNotExist()
        {
            Assert.Throws<ArgumentException>(() => DrainageOrder.TryOf(new[] { -1, -1 }, new[] { (0, 2) }, out _));
            Assert.Throws<ArgumentException>(() => DrainageOrder.TryOf(new[] { -1, -1 }, new[] { (-1, 0) }, out _));
        }
    }
}
