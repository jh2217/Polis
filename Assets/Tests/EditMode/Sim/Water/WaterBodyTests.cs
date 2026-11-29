using System;
using NUnit.Framework;
using Polis.Sim.Grids;
using Polis.Sim.Water;

namespace Polis.Sim.Tests.Water
{
    public class WaterBodyTests
    {
        private static readonly GridScale Scale = new GridScale(10f, 2f);

        // A stepped hollow in ground 3 steps high: one vertex at 0 steps, two at 1, one at 2, filling to 3.
        private static WaterBody SteppedHollow(GridScale scale, int stepsPerTwoMetres = 1)
        {
            var ground = GridFixtures.Level(6, 3 * stepsPerTwoMetres);
            ground[2, 2] = 0;
            ground[3, 2] = 1 * stepsPerTwoMetres;
            ground[2, 3] = 1 * stepsPerTwoMetres;
            ground[3, 3] = 2 * stepsPerTwoMetres;
            return new WaterBody(0, new[] { (3, 3), (2, 3), (3, 2), (2, 2) }, ground, 3 * stepsPerTwoMetres, (4, 3), scale);
        }

        [Test]
        public void Vertices_AreSortedLowestGroundFirst()
        {
            var body = SteppedHollow(Scale);

            CollectionAssert.AreEqual(new[] { (2, 2), (3, 2), (2, 3), (3, 3) }, body.Vertices);
        }

        [Test]
        public void Capacity_IsEveryVertexsDepthBelowTheSpillLevel_OverOneTileOfArea()
        {
            var body = SteppedHollow(Scale);

            // The spill level is 6 m: depths of 6, 4, 4 and 2 m over 10 m by 10 m.
            Assert.AreEqual(6f, body.SpillLevelMeters);
            Assert.AreEqual(1600.0, body.Capacity, 1e-6);
            Assert.AreEqual(body.VolumeAt(6f), body.Capacity);
        }

        [TestCase(0f, 0.0)]
        [TestCase(1f, 100.0)]
        [TestCase(3f, 500.0)]
        [TestCase(5f, 1200.0)]
        public void VolumeAt_IsTheWaterBelowTheLevel(float level, double cubicMetres)
        {
            Assert.AreEqual(cubicMetres, SteppedHollow(Scale).VolumeAt(level), 1e-6);
        }

        [Test]
        public void LevelAt_UndoesVolumeAt_AndBothRiseTogether()
        {
            var body = SteppedHollow(Scale);

            float previous = -1f;
            for (double volume = 0; volume <= body.Capacity; volume += 25)
            {
                float level = body.LevelAt(volume);
                Assert.Greater(level, previous, $"at {volume} m3");
                Assert.AreEqual(volume, body.VolumeAt(level), 1e-3, $"at {volume} m3");
                previous = level;
            }
            Assert.AreEqual(0f, body.LevelAt(0));
            Assert.AreEqual(6f, body.LevelAt(body.Capacity), 1e-5f);
        }

        [TestCase(-1.0)]
        [TestCase(1601.0)]
        [TestCase(double.NaN)]
        public void LevelAt_RejectsAVolumeOutsideTheBody(double volume)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => SteppedHollow(Scale).LevelAt(volume));
        }

        [TestCase(0f, 0)]
        [TestCase(1f, 1)]
        [TestCase(2f, 1)]
        [TestCase(2.5f, 3)]
        [TestCase(6f, 4)]
        public void SubmergedCount_CountsTheVerticesWhoseGroundIsBelowTheLevel(float level, int count)
        {
            Assert.AreEqual(count, SteppedHollow(Scale).SubmergedCount(level));
        }

        [Test]
        public void TheSameHollowInMetres_HoldsTheSameWater_WithHeightStepsOfEitherSize()
        {
            var twoMetreSteps = SteppedHollow(new GridScale(10f, 2f));
            var oneMetreSteps = SteppedHollow(new GridScale(10f, 1f), stepsPerTwoMetres: 2);

            Assert.AreEqual(twoMetreSteps.Capacity, oneMetreSteps.Capacity, 1e-6);
            Assert.AreEqual(twoMetreSteps.LevelAt(700), oneMetreSteps.LevelAt(700), 1e-5f);
        }

        [Test]
        public void TheSameHollowInMetres_HoldsTheSameWater_OnTilesOfEitherSize()
        {
            // 2 m deep over 20 m by 20 m: four 10 m tiles, or one 20 m tile.
            var fine = GridFixtures.Level(6, 1);
            foreach (var (x, y) in new[] { (2, 2), (3, 2), (2, 3), (3, 3) }) fine[x, y] = 0;
            var coarse = GridFixtures.Level(3, 1);
            coarse[1, 1] = 0;

            var fineBody = new WaterBody(0, new[] { (2, 2), (3, 2), (2, 3), (3, 3) }, fine, 1, (4, 2), new GridScale(10f, 2f));
            var coarseBody = new WaterBody(0, new[] { (1, 1) }, coarse, 1, (2, 1), new GridScale(20f, 2f));

            Assert.AreEqual(800.0, fineBody.Capacity, 1e-6);
            Assert.AreEqual(fineBody.Capacity, coarseBody.Capacity, 1e-6);
            Assert.AreEqual(fineBody.LevelAt(300), coarseBody.LevelAt(300), 1e-6f);
        }

        [Test]
        public void Constructor_RejectsNoVertices_OrOneNotBelowTheSpillLevel()
        {
            var ground = GridFixtures.Level(4, 2);
            ground[1, 1] = 0;

            Assert.Throws<ArgumentException>(() => new WaterBody(0, new (int, int)[0], ground, 2, (2, 1), Scale));
            Assert.Throws<ArgumentException>(() => new WaterBody(0, new[] { (1, 1), (2, 2) }, ground, 2, (2, 1), Scale));
        }
    }
}
