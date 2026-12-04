using System;
using NUnit.Framework;
using Polis.Sim.Grids;
using Polis.Sim.Water;

namespace Polis.Sim.Tests.Water
{
    public class WaterTransfersTests
    {
        [Test]
        public void AddAndRemove_KeepThemInTheOrderAdded()
        {
            var transfers = new WaterTransfers(new MapSize(4, 4));
            var first = new Gate((0, 0), (1, 0), 0, 1f);
            var second = new Gate((4, 4), (3, 4), 0, 1f);

            transfers.Add(first);
            transfers.Add(second);
            CollectionAssert.AreEqual(new[] { first, second }, transfers.All);

            Assert.IsTrue(transfers.Remove(first));
            Assert.IsFalse(transfers.Remove(first));
            CollectionAssert.AreEqual(new[] { second }, transfers.All);
        }

        [Test]
        public void Add_RejectsAChannelWhoseRouteLeavesTheMap_ThoughItsEndsLieOnIt()
        {
            var transfers = new WaterTransfers(new MapSize(4, 4));
            var route = new[] { (1, 0), (1, -1), (2, -1), (2, 0) };

            Assert.Throws<ArgumentOutOfRangeException>(() => transfers.Add(new Channel(route, new[] { 1, 1, 1, 1 }, 1f)));
        }

        [Test]
        public void Add_RejectsNothing_TheSameOneTwice_AndOneOffTheMap()
        {
            var transfers = new WaterTransfers(new MapSize(4, 4));
            var gate = new Gate((0, 0), (1, 0), 0, 1f);
            transfers.Add(gate);

            Assert.Throws<ArgumentNullException>(() => transfers.Add(null));
            Assert.Throws<ArgumentException>(() => transfers.Add(gate));
            Assert.Throws<ArgumentOutOfRangeException>(() => transfers.Add(new Gate((4, 4), (5, 4), 0, 1f)));
            Assert.Throws<ArgumentOutOfRangeException>(() => transfers.Add(new Gate((-1, 0), (0, 0), 0, 1f)));
            Assert.AreEqual(1, transfers.All.Count);
        }
    }
}
