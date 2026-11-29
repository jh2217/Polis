using NUnit.Framework;
using Polis.Sim.Grids;

namespace Polis.Sim.City.Tests
{
    public class TileShapeTests
    {
        [Test]
        public void MaxSlope_IsTheMostHeightStepsThatFitInTheCliffRise()
        {
            Assert.LessOrEqual(TileShape.MaxSlope * CityScale.MetersPerHeightStep, TileShape.CliffRiseMeters);
            Assert.Greater((TileShape.MaxSlope + 1) * CityScale.MetersPerHeightStep, TileShape.CliffRiseMeters);
        }

        [Test]
        public void HeightStepInTileWidths_KeepsTrueProportions()
        {
            Assert.AreEqual(CityScale.MetersPerHeightStep, TileShape.HeightStepInTileWidths * CityScale.MetersPerTile, 1e-5f);
        }

        [Test]
        public void Of_SlopeWithinLimit_IsUnchangedAndNotACliff()
        {
            var map = new HeightMap(1, 1);
            map[0, 0] = 0;
            map[1, 0] = TileShape.MaxSlope / 2;
            map[0, 1] = TileShape.MaxSlope;
            map[1, 1] = TileShape.MaxSlope;

            var s = TileShape.Of(map, 0, 0);

            Assert.IsFalse(s.IsCliff);
            Assert.AreEqual(0, s.H00);
            Assert.AreEqual(TileShape.MaxSlope / 2, s.H10);
            Assert.AreEqual(TileShape.MaxSlope, s.H01);
            Assert.AreEqual(TileShape.MaxSlope, s.H11);
        }

        [Test]
        public void Of_DropBeyondLimit_IsACliff_AndLowCornersAreClampedToMaxMinusLimit()
        {
            var map = new HeightMap(1, 1);
            map[0, 0] = 0;
            map[1, 0] = 0;
            map[0, 1] = TileShape.MaxSlope * 3;
            map[1, 1] = TileShape.MaxSlope * 3 - 1;

            var s = TileShape.Of(map, 0, 0);

            Assert.IsTrue(s.IsCliff);
            Assert.AreEqual(TileShape.MaxSlope * 2, s.H00);
            Assert.AreEqual(TileShape.MaxSlope * 2, s.H10);
            Assert.AreEqual(TileShape.MaxSlope * 3, s.H01);
            Assert.AreEqual(TileShape.MaxSlope * 3 - 1, s.H11);
        }

        [Test]
        public void Of_DropExactlyAtLimit_IsNotACliff()
        {
            var map = new HeightMap(1, 1);
            map[1, 1] = TileShape.MaxSlope;

            Assert.IsFalse(TileShape.Of(map, 0, 0).IsCliff);
        }

        [Test]
        public void Of_DiagonalDropBeyondLimit_IsACliff()
        {
            var map = new HeightMap(1, 1);
            map[0, 0] = 0;
            map[1, 0] = TileShape.MaxSlope;
            map[0, 1] = TileShape.MaxSlope;
            map[1, 1] = TileShape.MaxSlope * 2; // every edge drops by MaxSlope, but corner to corner by twice that

            Assert.IsTrue(TileShape.Of(map, 0, 0).IsCliff);
        }

        [Test]
        public void AllOf_HasTheShapeOfEveryTile_AtItsIndex()
        {
            // Heights up to three slopes apart, so some tiles are cliffs.
            var map = new HeightMap(4, 3);
            var rng = new SimRng(2);
            for (int i = 0; i < map.Data.Length; i++) map.Data[i] = rng.NextInt(3 * TileShape.MaxSlope);

            var shapes = TileShape.AllOf(map);

            Assert.AreEqual(map.Size.Count, shapes.Length);
            for (int ty = 0; ty < map.Size.Y; ty++)
            for (int tx = 0; tx < map.Size.X; tx++)
                Assert.AreEqual(TileShape.Of(map, tx, ty), shapes[map.Size.Index(tx, ty)], $"tile ({tx}, {ty})");
        }

        [TestCase(0, 0, 0, 0, true)]
        [TestCase(2, 1, 1, 2, true)]
        [TestCase(0, 1, 1, 2, false)]
        [TestCase(1, 0, 2, 1, true)]
        [TestCase(2, 0, 1, 0, false)]
        public void SplitsAlong00To11_TakesTheDiagonalWhoseEndsDifferLess(int h00, int h10, int h01, int h11, bool along00To11)
        {
            var map = new HeightMap(1, 1);
            map[0, 0] = h00;
            map[1, 0] = h10;
            map[0, 1] = h01;
            map[1, 1] = h11;

            Assert.AreEqual(along00To11, TileShape.Of(map, 0, 0).SplitsAlong00To11);
        }
    }
}
