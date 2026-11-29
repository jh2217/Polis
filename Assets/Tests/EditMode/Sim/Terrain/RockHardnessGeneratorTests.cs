using NUnit.Framework;
using Polis.Sim.Grids;
using Polis.Sim.Terrain;

namespace Polis.Sim.Tests.Terrain
{
    public class RockHardnessGeneratorTests
    {
        private static readonly GridScale Scale = new GridScale(10f, 2f);

        [Test]
        public void Generate_HasOneHardnessPerVertex_FromSoftToHard_AndVaries()
        {
            var hardness = RockHardnessGenerator.Generate(new MapSize(64, 48), 1, Scale);

            Assert.AreEqual(65 * 49, hardness.Data.Length);
            float softest = 1f, hardest = 0f;
            foreach (float h in hardness.Data)
            {
                Assert.That(h, Is.InRange(0f, 1f));
                softest = System.Math.Min(softest, h);
                hardest = System.Math.Max(hardest, h);
            }
            Assert.Greater(hardest - softest, 0.3f);
        }

        [Test]
        public void Generate_SameSeedGivesTheSameRock_DifferentSeedsDiffer()
        {
            var a = RockHardnessGenerator.Generate(new MapSize(32, 32), 5, Scale);
            var b = RockHardnessGenerator.Generate(new MapSize(32, 32), 5, Scale);
            var c = RockHardnessGenerator.Generate(new MapSize(32, 32), 6, Scale);

            CollectionAssert.AreEqual(a.Data, b.Data);
            CollectionAssert.AreNotEqual(a.Data, c.Data);
        }

        [Test]
        public void Generate_IsTheSameRockInMetresWhateverTheTileSize()
        {
            // Tiles twice as wide: every vertex of the coarse map lies where every other vertex of the fine map does.
            var fine = RockHardnessGenerator.Generate(new MapSize(32, 32), 3, new GridScale(5f, 2f));
            var coarse = RockHardnessGenerator.Generate(new MapSize(16, 16), 3, new GridScale(10f, 2f));

            for (int y = 0; y <= 16; y++)
            for (int x = 0; x <= 16; x++)
                Assert.AreEqual(coarse[x, y], fine[2 * x, 2 * y], 1e-5f, $"at ({x}, {y})");
        }
    }
}
