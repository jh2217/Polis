using System;
using NUnit.Framework;
using Polis.Sim.Water;

namespace Polis.Sim.Tests.Water
{
    public class GateTests
    {
        [Test]
        public void Constructor_KeepsItsVertices_SillAndRate()
        {
            var gate = new Gate((1, 2), (3, 2), 4, 0.5f);

            Assert.AreEqual((1, 2), gate.Inlet);
            Assert.AreEqual((3, 2), gate.Outlet);
            Assert.AreEqual(4, gate.Sill);
            Assert.AreEqual(0.5f, gate.Rate);
        }

        [Test]
        public void Constructor_RejectsTheSameVertexAsInletAndOutlet()
        {
            Assert.Throws<ArgumentException>(() => new Gate((1, 2), (1, 2), 0, 1f));
        }

        [Test]
        public void SillAndRate_RejectValuesOutOfRange()
        {
            var gate = new Gate((1, 2), (3, 2), 0, 0f);

            Assert.Throws<ArgumentOutOfRangeException>(() => gate.Sill = -1);
            Assert.Throws<ArgumentOutOfRangeException>(() => gate.Rate = -0.1f);
            Assert.Throws<ArgumentOutOfRangeException>(() => gate.Rate = float.NaN);
            Assert.Throws<ArgumentOutOfRangeException>(() => gate.Rate = float.PositiveInfinity);
            Assert.Throws<ArgumentOutOfRangeException>(() => new Gate((1, 2), (3, 2), -1, 0f));
            Assert.AreEqual(0, gate.Sill);
            Assert.AreEqual(0f, gate.Rate);
        }
    }
}
