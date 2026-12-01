using System;
using NUnit.Framework;
using Polis.Unity.Clock;

namespace Polis.Unity.Tests.Clock
{
    public class TickPacerTests
    {
        [Test]
        public void Advance_CarriesTheFractionOfATickToTheNextFrame()
        {
            var pacer = new TickPacer(10);

            Assert.AreEqual(0, pacer.Advance(0.4f, 1f));
            Assert.AreEqual(0, pacer.Advance(0.4f, 1f));
            Assert.AreEqual(1, pacer.Advance(0.4f, 1f));
            Assert.AreEqual(0, pacer.Advance(0.4f, 1f));
        }

        [Test]
        public void Advance_OverManyUnevenFrames_GivesTheTimeOverThePace_ToWithinOneTick()
        {
            var pacer = new TickPacer(10);
            var rng = new Random(3);
            double time = 0;
            int ticks = 0;

            for (int frame = 0; frame < 10000; frame++)
            {
                float seconds = (float)(0.005 + rng.NextDouble() * 0.05);
                time += seconds;
                ticks += pacer.Advance(seconds, 0.25f);
            }

            Assert.AreEqual(time / 0.25, ticks, 1.0);
            Assert.IsFalse(pacer.FellBehind);
        }

        [Test]
        public void Advance_AtAPaceOf0_IsPaused_AndCarriesNothingOver()
        {
            var pacer = new TickPacer(10);
            pacer.Advance(0.9f, 1f);

            Assert.AreEqual(0, pacer.Advance(100f, 0f));
            Assert.AreEqual(0, pacer.Advance(0.5f, 1f), "the time before the pause still counted");
        }

        [Test]
        public void Advance_OwingMoreThanTheCap_GivesTheCap_FallsBehind_AndDropsTheRest()
        {
            var pacer = new TickPacer(4);

            Assert.AreEqual(4, pacer.Advance(10f, 1f));
            Assert.IsTrue(pacer.FellBehind);

            Assert.AreEqual(0, pacer.Advance(0.5f, 1f), "the dropped ticks were still owed");
            Assert.IsFalse(pacer.FellBehind);
        }

        [Test]
        public void Advance_RejectsATimeOrPaceBelowZeroOrNotFinite()
        {
            var pacer = new TickPacer(4);

            Assert.Throws<ArgumentOutOfRangeException>(() => pacer.Advance(-1f, 1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => pacer.Advance(float.NaN, 1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => pacer.Advance(1f, -1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => pacer.Advance(1f, float.PositiveInfinity));
        }

        [Test]
        public void Constructor_RejectsACapBelowOne()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new TickPacer(0));
        }

        [Test]
        public void Reset_ForgetsTheFractionCarriedOver()
        {
            var pacer = new TickPacer(4);
            pacer.Advance(0.9f, 1f);

            pacer.Reset();

            Assert.AreEqual(0, pacer.Advance(0.5f, 1f));
        }
    }
}
