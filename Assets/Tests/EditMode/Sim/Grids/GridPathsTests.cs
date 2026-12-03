using System;
using System.Collections.Generic;
using NUnit.Framework;
using Polis.Sim.Grids;

namespace Polis.Sim.Tests.Grids
{
    public class GridPathsTests
    {
        private static readonly MapSize Vertices = new MapSize(12, 10);
        private const float Diagonal = 1.41421356f;

        private static float Flat((int x, int y) from, (int x, int y) to) => 1f;

        // The cost of the route under the same rule the search uses: each step's length times its cost per tile.
        private static float CostOf(List<(int x, int y)> route, Func<(int x, int y), (int x, int y), float> costPerTile)
        {
            float total = 0f;
            for (int i = 1; i < route.Count; i++)
            {
                bool diagonal = route[i].x != route[i - 1].x && route[i].y != route[i - 1].y;
                total += (diagonal ? Diagonal : 1f) * costPerTile(route[i - 1], route[i]);
            }
            return total;
        }

        private static void AssertIsAChainOfNeighbours(List<(int x, int y)> route)
        {
            for (int i = 1; i < route.Count; i++)
            {
                int dx = Math.Abs(route[i].x - route[i - 1].x);
                int dy = Math.Abs(route[i].y - route[i - 1].y);
                Assert.IsTrue(Math.Max(dx, dy) == 1, $"from {route[i - 1]} to {route[i]}");
            }
        }

        [Test]
        public void Cheapest_RunsFromStartToEnd_StepByStep()
        {
            var route = GridPaths.Cheapest(Vertices, (1, 2), (9, 7), Flat);

            Assert.AreEqual((1, 2), route[0]);
            Assert.AreEqual((9, 7), route[route.Count - 1]);
            AssertIsAChainOfNeighbours(route);
        }

        [Test]
        public void Cheapest_OnLevelGroundTakesDiagonalsAsFarAsTheyHelp()
        {
            // 8 east and 5 north: 5 diagonal steps and 3 straight ones, whatever their order.
            var route = GridPaths.Cheapest(Vertices, (1, 2), (9, 7), Flat);

            Assert.AreEqual(9, route.Count);
            Assert.AreEqual(5f * Diagonal + 3f, CostOf(route, Flat), 1e-4f);
        }

        [Test]
        public void Cheapest_GoesAroundAWallThroughItsGap()
        {
            // A wall along x = 5 with a gap at y = 8 only.
            float Walled((int x, int y) from, (int x, int y) to) => to.x == 5 && to.y != 8 ? float.PositiveInfinity : 1f;

            var route = GridPaths.Cheapest(Vertices, (1, 2), (9, 2), Walled);

            CollectionAssert.Contains(route, (5, 8));
            foreach (var v in route) Assert.IsFalse(v.x == 5 && v.y != 8, $"through the wall at {v}");
            AssertIsAChainOfNeighbours(route);
        }

        [Test]
        public void Cheapest_PrefersALongerWayRoundToADearShortcut()
        {
            // The straight row y = 5 costs 10 per tile; every other vertex 1.
            float DearRow((int x, int y) from, (int x, int y) to) => to.y == 5 ? 10f : 1f;

            var route = GridPaths.Cheapest(Vertices, (0, 5), (11, 5), DearRow);

            for (int i = 1; i < route.Count - 1; i++) Assert.AreNotEqual(5, route[i].y, $"vertex {i} on the dear row");
        }

        [Test]
        public void Cheapest_IsNullWhereTheEndCannotBeReached()
        {
            float Sealed((int x, int y) from, (int x, int y) to) => to.x == 5 ? float.PositiveInfinity : 1f;

            Assert.IsNull(GridPaths.Cheapest(Vertices, (1, 2), (9, 2), Sealed));
        }

        [Test]
        public void Cheapest_FromAVertexToItselfIsThatVertex()
        {
            CollectionAssert.AreEqual(new[] { (3, 4) }, GridPaths.Cheapest(Vertices, (3, 4), (3, 4), Flat));
        }

        [Test]
        public void Cheapest_RejectsAStartOrEndOffTheGrid()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => GridPaths.Cheapest(Vertices, (-1, 0), (3, 3), Flat));
            Assert.Throws<ArgumentOutOfRangeException>(() => GridPaths.Cheapest(Vertices, (0, 0), (12, 3), Flat));
        }

        [Test]
        public void Line_AlongAnAxis_IsTheStraightRunOfVertices()
        {
            CollectionAssert.AreEqual(new[] { (2, 3), (3, 3), (4, 3), (5, 3) }, GridPaths.Line((2, 3), (5, 3)));
            CollectionAssert.AreEqual(new[] { (4, 5), (4, 4), (4, 3) }, GridPaths.Line((4, 5), (4, 3)));
        }

        [Test]
        public void Line_ToItself_IsThatVertexAlone()
        {
            CollectionAssert.AreEqual(new[] { (3, 3) }, GridPaths.Line((3, 3), (3, 3)));
        }

        [Test]
        public void Line_BetweenAnyTwoVertices_RunsAlongTileSidesOnly_FromStartToEnd_WithoutDetours()
        {
            var rng = new Random(5);
            for (int i = 0; i < 300; i++)
            {
                var a = (rng.Next(0, 20), rng.Next(0, 20));
                var b = (rng.Next(0, 20), rng.Next(0, 20));

                var line = GridPaths.Line(a, b);

                Assert.AreEqual(a, line[0]);
                Assert.AreEqual(b, line[line.Count - 1]);
                Assert.AreEqual(Math.Abs(a.Item1 - b.Item1) + Math.Abs(a.Item2 - b.Item2) + 1, line.Count, $"{a} to {b}");
                for (int k = 1; k < line.Count; k++)
                    Assert.AreEqual(1, Math.Abs(line[k].x - line[k - 1].x) + Math.Abs(line[k].y - line[k - 1].y), $"{a} to {b} at {k}");
            }
        }

        [Test]
        public void Line_IsTheSameChainFromEitherEnd()
        {
            var rng = new Random(6);
            for (int i = 0; i < 300; i++)
            {
                var a = (rng.Next(0, 20), rng.Next(0, 20));
                var b = (rng.Next(0, 20), rng.Next(0, 20));

                var forward = GridPaths.Line(a, b);
                var backward = GridPaths.Line(b, a);
                backward.Reverse();

                CollectionAssert.AreEqual(forward, backward, $"{a} to {b}");
            }
        }

        [Test]
        public void Line_StaysWithinATileOfTheStraightLine()
        {
            var rng = new Random(7);
            for (int i = 0; i < 300; i++)
            {
                var a = (rng.Next(0, 40), rng.Next(0, 40));
                var b = (rng.Next(0, 40), rng.Next(0, 40));
                if (a == b) continue;
                var straight = new List<(float x, float y)> { (a.Item1, a.Item2), (b.Item1, b.Item2) };

                foreach (var (x, y) in GridPaths.Line(a, b))
                    Assert.Less(Polyline.DistanceToLine(straight, x, y), 1f, $"{a} to {b} at ({x}, {y})");
            }
        }
    }
}
