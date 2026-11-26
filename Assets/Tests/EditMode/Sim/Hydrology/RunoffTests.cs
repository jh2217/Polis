using NUnit.Framework;
using Polis.Sim.Grids;
using Polis.Sim.Hydrology;

namespace Polis.Sim.Tests.Hydrology
{
    public class RunoffTests
    {
        private static readonly float[] Temperatures = { -30f, -10f, 0f, 10f, 20f, 30f };
        private static readonly float[] Precipitations = { 0f, 100f, 300f, 800f, 1500f, 3000f };

        [Test]
        public void At_IsNeverNegativeNorMoreThanTheRain()
        {
            foreach (float t in Temperatures)
            foreach (float p in Precipitations)
                Assert.That(Runoff.At(p, t), Is.InRange(0f, p), $"at {p} mm, {t} C");
        }

        [Test]
        public void At_IsZeroWithoutRain()
        {
            foreach (float t in Temperatures) Assert.AreEqual(0f, Runoff.At(0f, t));
        }

        [Test]
        public void At_GrowsWithRain()
        {
            foreach (float t in Temperatures)
                for (int i = 1; i < Precipitations.Length; i++)
                    Assert.GreaterOrEqual(Runoff.At(Precipitations[i], t), Runoff.At(Precipitations[i - 1], t), $"at {t} C");
        }

        [Test]
        public void At_ShrinksWithWarmth()
        {
            foreach (float p in Precipitations)
                for (int i = 1; i < Temperatures.Length; i++)
                    Assert.LessOrEqual(Runoff.At(p, Temperatures[i]), Runoff.At(p, Temperatures[i - 1]), $"at {p} mm");
        }

        // Rough figures for real climates: a temperate lowland loses well over half its rain to evaporation, a hot
        // dry steppe nearly all of it, and cold wet uplands little of it.
        [TestCase(800f, 10f, 200f, 400f)]
        [TestCase(300f, 25f, 0f, 20f)]
        [TestCase(2000f, 0f, 1500f, 1800f)]
        public void At_MatchesKnownClimates(float precipitation, float temperature, float least, float most)
        {
            Assert.That(Runoff.At(precipitation, temperature), Is.InRange(least, most));
        }

        [Test]
        public void Of_GivesEveryVertexTheRunoffOfItsOwnClimate()
        {
            var precipitation = new FloatMap(1, 0);
            var temperature = new FloatMap(1, 0);
            precipitation[0, 0] = 800f;
            temperature[0, 0] = 10f;
            precipitation[1, 0] = 1500f;
            temperature[1, 0] = 20f;

            var runoff = Runoff.Of(precipitation, temperature);

            Assert.AreEqual(Runoff.At(800f, 10f), runoff[0, 0]);
            Assert.AreEqual(Runoff.At(1500f, 20f), runoff[1, 0]);
        }
    }
}
