using System;
using NUnit.Framework;
using Polis.Sim.Grids;

namespace Polis.Sim.Tests.Grids
{
    public class MapSizeTests
    {
        [Test]
        public void MapSize_StoresXAndY()
        {
            var size = new MapSize(5, 3);
            Assert.AreEqual(5, size.X);
            Assert.AreEqual(3, size.Y);
        }

        [Test]
        public void MapSize_Count_IsTileTotal()
        {
            Assert.AreEqual(15, new MapSize(5, 3).Count);
        }

        [TestCase(0, 0, true)]
        [TestCase(4, 2, true)]
        [TestCase(4, 0, true)]
        [TestCase(0, 2, true)]
        [TestCase(-1, 0, false)]
        [TestCase(0, -1, false)]
        [TestCase(5, 0, false)]
        [TestCase(0, 3, false)]
        public void Contains_HoldsTheCornersAndNothingPastThem(int x, int y, bool inside)
        {
            Assert.AreEqual(inside, new MapSize(5, 3).Contains(x, y));
        }

        [Test]
        public void Index_RunsRowByRow_ThroughEveryPlaceOnce()
        {
            var size = new MapSize(5, 3);

            int expected = 0;
            for (int y = 0; y < size.Y; y++)
            for (int x = 0; x < size.X; x++)
                Assert.AreEqual(expected++, size.Index(x, y), $"at ({x}, {y})");
            Assert.AreEqual(size.Count, expected);
        }

        [Test]
        public void Index_OfAGridsNextRowFollowsItsWidth_NotAnotherGrids()
        {
            // A map's tiles and its vertices differ in width by one: indexing one with the other's width would shear it.
            var tiles = new MapSize(5, 3);
            var vertices = new MapSize(6, 4);

            Assert.AreEqual(5, tiles.Index(0, 1));
            Assert.AreEqual(6, vertices.Index(0, 1));
        }

        [Test]
        public void OnEdge_IsTheOutermostRowsAndColumnsOnly()
        {
            var size = new MapSize(5, 3);

            int onEdge = 0;
            for (int y = 0; y < size.Y; y++)
            for (int x = 0; x < size.X; x++)
                if (size.OnEdge(x, y)) onEdge++;
                else Assert.IsTrue(x > 0 && y > 0 && x < size.X - 1 && y < size.Y - 1, $"({x}, {y}) is on the edge");
            // A 5 by 3 grid has a single inner row of 3.
            Assert.AreEqual(15 - 3, onEdge);
        }

        [TestCase(5, 3, true)]
        [TestCase(9, 9, true)]
        [TestCase(4, 3, false)]
        [TestCase(5, 2, false)]
        [TestCase(2, 9, false)]
        public void AtLeast_IsTrueOnlyWhenNeitherDirectionIsSmaller(int x, int y, bool atLeast)
        {
            Assert.AreEqual(atLeast, new MapSize(x, y).AtLeast(new MapSize(5, 3)));
        }

        [Test]
        public void Constructor_TakesAnEmptyGrid_ButRejectsANegativeOne()
        {
            Assert.AreEqual(0, new MapSize(0, 0).Count);
            Assert.Throws<ArgumentOutOfRangeException>(() => new MapSize(-1, 3));
            Assert.Throws<ArgumentOutOfRangeException>(() => new MapSize(3, -1));
        }
    }
}
