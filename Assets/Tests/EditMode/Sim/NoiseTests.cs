using NUnit.Framework;

namespace Polis.Sim.Tests
{
    public class NoiseTests
    {
        [Test]
        public void Noise_SameSeed_SameValue()
        {
            Assert.AreEqual(new Noise(7).Fbm(1.3f, 4.2f, 4), new Noise(7).Fbm(1.3f, 4.2f, 4));
        }

        [Test]
        public void Noise_Fbm_StaysInUnitRange()
        {
            var n = new Noise(99);
            for (int i = 0; i < 2000; i++)
            {
                float v = n.Fbm(i * 0.37f - 300f, i * 0.91f - 500f, 5);
                Assert.GreaterOrEqual(v, 0f);
                Assert.LessOrEqual(v, 1f);
            }
        }

        [Test]
        public void AtPoint_SameSeedAndPoint_SameValue_DifferentSeedsDiffer()
        {
            Assert.AreEqual(new Noise(7).AtPoint(3, -4), new Noise(7).AtPoint(3, -4));
            int differ = 0;
            for (int x = 0; x < 100; x++)
                if (new Noise(7).AtPoint(x, 0) != new Noise(8).AtPoint(x, 0)) differ++;
            Assert.Greater(differ, 95);
        }

        [Test]
        public void AtPoint_IsTheValueNoiseTakesAtLatticePoints()
        {
            var n = new Noise(9);
            for (int x = -5; x <= 5; x++)
                Assert.AreEqual(n.AtPoint(x, 2 * x), n.Value(x, 2 * x), 1e-6f, $"at ({x}, {2 * x})");
        }

        [Test]
        public void AtPoint_SpreadsEvenlyOverTheUnitRange()
        {
            // Over a block of points, each quarter of [0, 1) gets about a quarter of the values.
            var n = new Noise(13);
            var counts = new int[4];
            for (int y = 0; y < 100; y++)
            for (int x = 0; x < 100; x++)
            {
                float v = n.AtPoint(x, y);
                Assert.GreaterOrEqual(v, 0f);
                Assert.Less(v, 1f);
                counts[(int)(v * 4f)]++;
            }
            foreach (int count in counts) Assert.AreEqual(2500, count, 250);
        }

        [Test]
        public void AtPoint_NeighbouringPointsAreUncorrelated()
        {
            // The correlation of each point's value with its east neighbour's, and with its north neighbour's, is near 0.
            var n = new Noise(17);
            const int size = 100;
            double sumX = 0, sumXE = 0, sumXN = 0, sumSq = 0;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                double v = n.AtPoint(x, y) - 0.5;
                sumX += v;
                sumSq += v * v;
                sumXE += v * (n.AtPoint(x + 1, y) - 0.5);
                sumXN += v * (n.AtPoint(x, y + 1) - 0.5);
            }
            Assert.AreEqual(0.0, sumXE / sumSq, 0.05, "east");
            Assert.AreEqual(0.0, sumXN / sumSq, 0.05, "north");
        }

        [Test]
        public void Fbm_DetailScaleOne_MatchesPlainFbm()
        {
            var n = new Noise(5);
            Assert.AreEqual(n.Fbm(2.7f, 1.1f, 5), n.Fbm(2.7f, 1.1f, 5, 2f, 0.5f, 2, 1f), 1e-6f);
        }

        [Test]
        public void Fbm_DetailScaleZero_KeepsOnlyOctavesBeforeDetailStart()
        {
            var n = new Noise(5);
            Assert.AreEqual(n.Fbm(2.7f, 1.1f, 2), n.Fbm(2.7f, 1.1f, 5, 2f, 0.5f, 2, 0f), 1e-6f);
        }

        [Test]
        public void Fbm_WithDetailScale_StaysInUnitRange()
        {
            var n = new Noise(11);
            for (int i = 0; i < 2000; i++)
            {
                float v = n.Fbm(i * 0.37f - 300f, i * 0.91f - 500f, 5, 2f, 0.5f, 1, (i % 5) / 4f);
                Assert.GreaterOrEqual(v, 0f);
                Assert.LessOrEqual(v, 1f);
            }
        }
    }
}
