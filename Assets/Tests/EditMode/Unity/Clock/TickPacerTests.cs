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
            var pacer = new TickPacer();

            Assert.AreEqual(0, pacer.Advance(0.4f, 1f));
            Assert.AreEqual(0, pacer.Advance(0.4f, 1f));
            Assert.AreEqual(1, pacer.Advance(0.4f, 1f));
            Assert.AreEqual(0, pacer.Advance(0.4f, 1f));
        }

        [Test]
        public void Advance_OverManyUnevenFrames_GivesTheTimeOverThePace_ToWithinOneTick()
        {
            var pacer = new TickPacer();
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
        }

        [Test]
        public void Advance_AtAPaceOf0_IsPaused_AndCarriesNothingOver()
        {
            var pacer = new TickPacer();
            pacer.Advance(0.9f, 1f);

            Assert.AreEqual(0, pacer.Advance(100f, 0f));
            Assert.AreEqual(0, pacer.Advance(0.5f, 1f), "the time before the pause still counted");
        }

        [Test]
        public void Advance_AfterALongFrame_GivesEverySeasonOwed_AndKeepsTheFraction()
        {
            var pacer = new TickPacer();

            Assert.AreEqual(10, pacer.Advance(10.5f, 1f));
            Assert.AreEqual(1, pacer.Advance(0.5f, 1f), "the half second left over was lost");
        }

        [Test]
        public void Advance_RejectsATimeOrPaceBelowZeroOrNotFinite()
        {
            var pacer = new TickPacer();

            Assert.Throws<ArgumentOutOfRangeException>(() => pacer.Advance(-1f, 1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => pacer.Advance(float.NaN, 1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => pacer.Advance(1f, -1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => pacer.Advance(1f, float.PositiveInfinity));
            Assert.Throws<ArgumentOutOfRangeException>(() => pacer.Advance(1e30f, 1f), "more ticks than an int holds");
        }

        [Test]
        public void Reset_ForgetsTheFractionCarriedOver()
        {
            var pacer = new TickPacer();
            pacer.Advance(0.9f, 1f);

            pacer.Reset();

            Assert.AreEqual(0, pacer.Advance(0.5f, 1f));
        }
    }
}
