using System;
using NUnit.Framework;
using Polis.Sim.Water;

namespace Polis.Sim.Tests.Water
{
    public class GateTests
    {
        [Test]
        public void Sill_CanBeChanged_AndReadsTheSameThroughEitherType()
        {
            var gate = new Gate((1, 2), (3, 2), 4, 0.5f);
            WaterTransfer transfer = gate;

            gate.Sill = 2;

            Assert.AreEqual(2, gate.Sill);
            Assert.AreEqual(2, transfer.Sill);
        }

        [Test]
        public void Sill_RejectsBelowZero()
        {
            var gate = new Gate((1, 2), (3, 2), 1, 0f);

            Assert.Throws<ArgumentOutOfRangeException>(() => gate.Sill = -1);
            Assert.AreEqual(1, gate.Sill);
        }

        [Test]
        public void OutletAmong_IsItsOutlet_AndTheGroundThereHoldsItBack()
        {
            var gate = new Gate((1, 2), (3, 2), 0, 1f);

            Assert.AreEqual((3, 2), gate.OutletAmong(null));
            Assert.IsTrue(gate.HeldBackByGround);
            Assert.IsFalse(gate.DrawsFromStreams);
        }
    }
}
