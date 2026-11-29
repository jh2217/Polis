using NUnit.Framework;
using Polis.Sim.Grids;

namespace Polis.Sim.Tests.Grids
{
    public class FloatMapTests
    {
        [Test]
        public void Constructor_HasOneValuePerVertex()
        {
            var map = new FloatMap(4, 3);

            Assert.AreEqual(5, map.VertexSize.X);
            Assert.AreEqual(4, map.VertexSize.Y);
            Assert.AreEqual(20, map.Data.Length);
        }

        [Test]
        public void Indexer_ReadsAndWritesTheSameSlotAsIndex()
        {
            var map = new FloatMap(4, 3);

            map[2, 1] = 0.25f;

            Assert.AreEqual(0.25f, map.Data[map.Index(2, 1)]);
            Assert.AreEqual(0.25f, map[2, 1]);
        }

        [Test]
        public void InBounds_CoversVertexGrid()
        {
            var map = new FloatMap(4, 3);

            Assert.IsTrue(map.InBounds(4, 3));
            Assert.IsFalse(map.InBounds(5, 3));
            Assert.IsFalse(map.InBounds(0, -1));
        }

        // A plane: 2 per vertex east, 3 per vertex north, so bilinear sampling reproduces it exactly.
        private static FloatMap Plane()
        {
            var map = new FloatMap(4, 3);
            for (int y = 0; y < map.VertexSize.Y; y++)
            for (int x = 0; x < map.VertexSize.X; x++)
                map[x, y] = 1f + 2f * x + 3f * y;
            return map;
        }

        [Test]
        public void Sample_AtAVertexIsItsValue()
        {
            var map = Plane();

            for (int y = 0; y < map.VertexSize.Y; y++)
            for (int x = 0; x < map.VertexSize.X; x++)
                Assert.AreEqual(map[x, y], map.Sample(x, y), $"at ({x}, {y})");
        }

        [Test]
        public void Sample_BetweenVerticesFollowsAPlaneExactly()
        {
            var map = Plane();

            Assert.AreEqual(1f + 2f * 1.5f + 3f * 2.25f, map.Sample(1.5f, 2.25f), 1e-5f);
            Assert.AreEqual(1f + 2f * 3.9f + 3f * 0.1f, map.Sample(3.9f, 0.1f), 1e-5f);
        }

        [Test]
        public void Sample_InTheMiddleOfATileIsTheMeanOfItsCorners()
        {
            var map = new FloatMap(1, 1);
            map[0, 0] = 1f;
            map[1, 0] = 2f;
            map[0, 1] = 4f;
            map[1, 1] = 9f;

            Assert.AreEqual(4f, map.Sample(0.5f, 0.5f), 1e-6f);
        }

        [Test]
        public void Sample_BeyondTheGridTakesTheNearestEdgeValue()
        {
            var map = Plane();

            Assert.AreEqual(map.Sample(0f, 1.5f), map.Sample(-3f, 1.5f));
            Assert.AreEqual(map.Sample(4f, 3f), map.Sample(10f, 7f));
        }

        [Test]
        public void Copy_HasTheSameValues_InItsOwnArray()
        {
            var map = Plane();

            var copy = map.Copy();
            copy[1, 1] = -1f;

            Assert.AreEqual(map.Size, copy.Size);
            Assert.AreNotEqual(-1f, map[1, 1]);
            copy[1, 1] = map[1, 1];
            CollectionAssert.AreEqual(map.Data, copy.Data);
        }
    }
}
