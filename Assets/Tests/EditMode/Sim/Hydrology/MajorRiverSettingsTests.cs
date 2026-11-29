using NUnit.Framework;
using Polis.Sim.Grids;
using Polis.Sim.Hydrology;

namespace Polis.Sim.Tests.Hydrology
{
    public class MajorRiverSettingsTests
    {
        [Test]
        public void Default_HasARiverCrossingTheMap()
        {
            var d = MajorRiverSettings.Default;

            Assert.Greater(d.Inflow, 0f);
            Assert.AreNotEqual(d.EntrySide, d.ExitSide);
        }

        [Test]
        public void Validated_KeepsValidSettings()
        {
            var s = new MajorRiverSettings { Inflow = 50f, EntrySide = CardinalDirection.North, ExitSide = CardinalDirection.West };

            var v = s.Validated();

            Assert.AreEqual(50f, v.Inflow);
            Assert.AreEqual(CardinalDirection.North, v.EntrySide);
            Assert.AreEqual(CardinalDirection.West, v.ExitSide);
        }

        [Test]
        public void Validated_RaisesNegativeInflowToNoRiver()
        {
            var s = MajorRiverSettings.Default;
            s.Inflow = -5f;

            Assert.AreEqual(0f, s.Validated().Inflow);
        }

        [Test]
        public void Validated_MovesAnExitOnTheEntrysEdgeAcrossTheMap()
        {
            var s = new MajorRiverSettings { Inflow = 10f, EntrySide = CardinalDirection.South, ExitSide = CardinalDirection.South };

            var v = s.Validated();

            Assert.AreEqual(CardinalDirection.South, v.EntrySide);
            Assert.AreEqual(CardinalDirection.North, v.ExitSide);
        }

        [Test]
        public void Validated_DoesNotModifyTheOriginal()
        {
            var s = MajorRiverSettings.Default;
            s.Inflow = -5f;

            s.Validated();

            Assert.AreEqual(-5f, s.Inflow);
        }
    }
}
