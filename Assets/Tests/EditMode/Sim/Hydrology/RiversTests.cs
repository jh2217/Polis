using NUnit.Framework;
using Polis.Sim.Grids;
using Polis.Sim.Hydrology;

namespace Polis.Sim.Tests.Hydrology
{
    public class RiversTests
    {
        [Test]
        public void WidthAt_IsZeroBelowAStreamsDischarge()
        {
            Assert.AreEqual(0f, Rivers.WidthAt(0f));
            Assert.AreEqual(0f, Rivers.WidthAt(Rivers.MinStreamDischarge * 0.99f));
        }

        [Test]
        public void WidthAt_IsPositiveFromAStreamsDischarge()
        {
            Assert.Greater(Rivers.WidthAt(Rivers.MinStreamDischarge), 0f);
        }

        [Test]
        public void WidthAt_GrowsWithDischarge()
        {
            float previous = 0f;
            foreach (float q in new[] { 0.001f, 0.01f, 0.1f, 1f, 10f, 100f, 1000f })
            {
                Assert.Greater(Rivers.WidthAt(q), previous, $"at {q} m^3/s");
                previous = Rivers.WidthAt(q);
            }
        }

        // Rough widths of real channels: a brook, a small river, a large river.
        [TestCase(1f, 2f, 10f)]
        [TestCase(10f, 8f, 30f)]
        [TestCase(100f, 30f, 100f)]
        public void WidthAt_MatchesRealRivers(float discharge, float least, float most)
        {
            Assert.That(Rivers.WidthAt(discharge), Is.InRange(least, most));
        }

        [Test]
        public void Width_GivesEveryVertexTheWidthOfItsOwnDischarge()
        {
            var discharge = new FloatMap(2, 0);
            discharge[0, 0] = 0f;
            discharge[1, 0] = 0.5f;
            discharge[2, 0] = 20f;

            var width = Rivers.Width(discharge);

            Assert.AreEqual(0f, width[0, 0]);
            Assert.AreEqual(Rivers.WidthAt(0.5f), width[1, 0]);
            Assert.AreEqual(Rivers.WidthAt(20f), width[2, 0]);
        }
    }
}
