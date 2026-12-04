using System;
using NUnit.Framework;
using Polis.Sim.Water;

namespace Polis.Sim.Tests.Water
{
    public class WaterTransferTests
    {
        // What every transfer shares, checked through a gate, the plainest one.
        [Test]
        public void Constructor_KeepsItsVertices_SillAndMaxDischarge()
        {
            WaterTransfer transfer = new Gate((1, 2), (3, 2), 4, 0.5f);

            Assert.AreEqual((1, 2), transfer.Inlet);
            Assert.AreEqual((3, 2), transfer.Outlet);
            Assert.AreEqual(4, transfer.Sill);
            Assert.AreEqual(0.5f, transfer.MaxDischarge);
            CollectionAssert.AreEqual(new[] { (1, 2), (3, 2) }, transfer.Vertices);
        }

        [Test]
        public void Constructor_RejectsTheSameVertexAsInletAndOutlet_OrASillBelowZero()
        {
            Assert.Throws<ArgumentException>(() => new Gate((1, 2), (1, 2), 0, 1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new Gate((1, 2), (3, 2), -1, 0f));
        }

        [TestCase(-0.1f)]
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        public void MaxDischarge_RejectsValuesOutOfRange(float value)
        {
            var transfer = new Gate((1, 2), (3, 2), 0, 0f);

            Assert.Throws<ArgumentOutOfRangeException>(() => transfer.MaxDischarge = value);
            Assert.AreEqual(0f, transfer.MaxDischarge);
        }
    }
}
