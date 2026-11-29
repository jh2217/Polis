using System.Collections.Generic;
using NUnit.Framework;
using Polis.Sim.Grids;
using Polis.Sim.Hydrology;

namespace Polis.Sim.Tests.Hydrology
{
    public class RiverBedTests
    {
        // Random heights from 0 to 9 with a river laid across them from the west to the north, before any carving.
        private static (HeightMap heights, RiverPath river) RoughWithRiver(ulong seed)
        {
            var rng = new SimRng(seed);
            var heights = new HeightMap(30, 30);
            for (int i = 0; i < heights.Data.Length; i++) heights.Data[i] = rng.NextInt(10);
            var river = RiverPath.Generate(heights.ToFloatMap(), GridFixtures.EvenRock(heights.ToFloatMap()), CardinalDirection.West, CardinalDirection.North, 30f, seed, new GridScale(10f, 2f));
            return (heights, river);
        }

        [Test]
        public void Enforced_TheBedNeverRisesTowardTheExit()
        {
            var (heights, river) = RoughWithRiver(1);

            var bed = RiverBed.Enforced(heights, river.Vertices);

            for (int i = 1; i < river.Vertices.Count; i++)
            {
                var (x, y) = river.Vertices[i];
                var (px, py) = river.Vertices[i - 1];
                Assert.LessOrEqual(bed[x, y], bed[px, py], $"vertex {i}");
            }
        }

        [Test]
        public void Enforced_OnlyLowersTheRiversOwnVertices()
        {
            var (heights, river) = RoughWithRiver(4);

            var bed = RiverBed.Enforced(heights, river.Vertices);

            var onRiver = new HashSet<(int x, int y)>(river.Vertices);
            for (int y = 0; y < heights.VertexSize.Y; y++)
            for (int x = 0; x < heights.VertexSize.X; x++)
                if (onRiver.Contains((x, y))) Assert.LessOrEqual(bed[x, y], heights[x, y]);
                else Assert.AreEqual(heights[x, y], bed[x, y], $"off the river at ({x}, {y})");
        }

        [Test]
        public void Enforced_LeavesABedThatAlreadyFallsAsItIs()
        {
            // A flat channel at 3 in ground at 5, falling to 2 halfway along: nothing to lower, so no trench is dug.
            var heights = new HeightMap(10, 4);
            for (int i = 0; i < heights.Data.Length; i++) heights.Data[i] = 5;
            var river = new List<(int x, int y)>();
            for (int x = 0; x <= 10; x++)
            {
                for (int y = 1; y <= 3; y++) heights[x, y] = x < 5 ? 3 : 2;
                river.Add((x, 2));
            }

            var bed = RiverBed.Enforced(heights, river);

            CollectionAssert.AreEqual(heights.Data, bed.Data);
        }

        [Test]
        public void Enforced_LowersAVertexLeftAStepAboveTheOneBeforeIt()
        {
            // Rounding left the third vertex a step up where the course zigzags across a step's edge.
            var heights = new HeightMap(4, 0);
            heights[0, 0] = 3;
            heights[1, 0] = 2;
            heights[2, 0] = 3;
            heights[3, 0] = 2;
            heights[4, 0] = 2;
            var river = new List<(int x, int y)> { (0, 0), (1, 0), (2, 0), (3, 0), (4, 0) };

            var bed = RiverBed.Enforced(heights, river);

            CollectionAssert.AreEqual(new[] { 3, 2, 2, 2, 2 }, bed.Data);
        }
    }
}
