using System;
using NUnit.Framework;
using Polis.Sim.Grids;
using Polis.Sim.Water;

namespace Polis.Sim.Tests.Water
{
    public class GatesTests
    {
        [Test]
        public void AddAndRemove_KeepTheGatesInTheOrderAdded()
        {
            var gates = new Gates(new MapSize(4, 4));
            var first = new Gate((0, 0), (1, 0), 0, 1f);
            var second = new Gate((4, 4), (3, 4), 0, 1f);

            gates.Add(first);
            gates.Add(second);
            CollectionAssert.AreEqual(new[] { first, second }, gates.All);

            Assert.IsTrue(gates.Remove(first));
            Assert.IsFalse(gates.Remove(first));
            CollectionAssert.AreEqual(new[] { second }, gates.All);
        }

        [Test]
        public void Add_RejectsNoGate_TheSameGateTwice_AndAGateOffTheMap()
        {
            var gates = new Gates(new MapSize(4, 4));
            var gate = new Gate((0, 0), (1, 0), 0, 1f);
            gates.Add(gate);

            Assert.Throws<ArgumentNullException>(() => gates.Add(null));
            Assert.Throws<ArgumentException>(() => gates.Add(gate));
            Assert.Throws<ArgumentOutOfRangeException>(() => gates.Add(new Gate((4, 4), (5, 4), 0, 1f)));
            Assert.Throws<ArgumentOutOfRangeException>(() => gates.Add(new Gate((-1, 0), (0, 0), 0, 1f)));
            Assert.AreEqual(1, gates.All.Count);
        }
    }
}
