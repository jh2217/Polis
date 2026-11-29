using System;
using System.Collections.Generic;
using NUnit.Framework;
using Polis.Sim.Grids;
using Polis.Sim.Hydrology;

namespace Polis.Sim.Tests.Hydrology
{
    public class RiverPathTests
    {
        private static readonly GridScale Scale = new GridScale(10f, 2f);
        private static readonly MapSize Size = new MapSize(40, 30);
        private static readonly MapSize Vertices = new MapSize(Size.X + 1, Size.Y + 1);

        private static List<(float x, float y)> Line(params (float x, float y)[] corners)
        {
            var points = new List<(float x, float y)>();
            for (int i = 0; i + 1 < corners.Length; i++)
                for (int k = 0; k < 10; k++)
                {
                    float t = k / 10f;
                    points.Add((corners[i].x + (corners[i + 1].x - corners[i].x) * t, corners[i].y + (corners[i + 1].y - corners[i].y) * t));
                }
            points.Add(corners[corners.Length - 1]);
            return points;
        }

        [TestCaseSource(typeof(GridFixtures), nameof(GridFixtures.Crossings))]
        public void Generate_RunsFromTheEntrySideToTheExitSide(CardinalDirection entry, CardinalDirection exit)
        {
            var river = RiverPath.Generate(new FloatMap(Size), GridFixtures.EvenRock(new FloatMap(Size)), entry, exit, 20f, 1, Scale);

            Assert.IsTrue(GridFixtures.OnSide(river.Entry.x, river.Entry.y, entry, Size), $"entry {river.Entry}");
            Assert.IsTrue(GridFixtures.OnSide(river.Exit.x, river.Exit.y, exit, Size), $"exit {river.Exit}");
        }

        [TestCaseSource(typeof(GridFixtures), nameof(GridFixtures.Crossings))]
        public void Generate_TouchesTheEdgeOnlyWhereItEntersAndLeaves(CardinalDirection entry, CardinalDirection exit)
        {
            var river = RiverPath.Generate(new FloatMap(Size), GridFixtures.EvenRock(new FloatMap(Size)), entry, exit, 20f, 2, Scale);

            for (int i = 1; i < river.Vertices.Count - 1; i++)
                Assert.IsFalse(Vertices.OnEdge(river.Vertices[i].x, river.Vertices[i].y), $"vertex {i} at {river.Vertices[i]}");
        }

        [TestCaseSource(typeof(GridFixtures), nameof(GridFixtures.Crossings))]
        public void Generate_StepsStraightFromVertexToVertex_NeverTwiceThroughOne(CardinalDirection entry, CardinalDirection exit)
        {
            var river = RiverPath.Generate(new FloatMap(Size), GridFixtures.EvenRock(new FloatMap(Size)), entry, exit, 40f, 3, Scale);

            var seen = new HashSet<(int x, int y)>();
            for (int i = 0; i < river.Vertices.Count; i++)
            {
                Assert.IsTrue(seen.Add(river.Vertices[i]), $"vertex {river.Vertices[i]} visited twice");
                if (i == 0) continue;
                int steps = Math.Abs(river.Vertices[i].x - river.Vertices[i - 1].x) + Math.Abs(river.Vertices[i].y - river.Vertices[i - 1].y);
                Assert.AreEqual(1, steps, $"from {river.Vertices[i - 1]} to {river.Vertices[i]}");
            }
        }

        [Test]
        public void Generate_SameSeedGivesTheSameCourse_DifferentSeedsDiffer()
        {
            var a = RiverPath.Generate(new FloatMap(Size), GridFixtures.EvenRock(new FloatMap(Size)), CardinalDirection.West, CardinalDirection.East, 20f, 5, Scale);
            var b = RiverPath.Generate(new FloatMap(Size), GridFixtures.EvenRock(new FloatMap(Size)), CardinalDirection.West, CardinalDirection.East, 20f, 5, Scale);
            var c = RiverPath.Generate(new FloatMap(Size), GridFixtures.EvenRock(new FloatMap(Size)), CardinalDirection.West, CardinalDirection.East, 20f, 6, Scale);

            CollectionAssert.AreEqual(a.Vertices, b.Vertices);
            CollectionAssert.AreNotEqual(a.Vertices, c.Vertices);
        }

        [TestCaseSource(typeof(GridFixtures), nameof(GridFixtures.Crossings))]
        public void Generate_TheValleyLineRunsFromEntryToExit(CardinalDirection entry, CardinalDirection exit)
        {
            var river = RiverPath.Generate(new FloatMap(Size), GridFixtures.EvenRock(new FloatMap(Size)), entry, exit, 20f, 4, Scale);

            var first = river.Valley[0];
            var last = river.Valley[river.Valley.Count - 1];
            Assert.AreEqual(river.Entry, ((int)first.x, (int)first.y));
            Assert.AreEqual(river.Exit, ((int)last.x, (int)last.y));
        }

        [Test]
        public void Constructor_WithoutAValleyLine_TheCourseIsItsOwnValley()
        {
            var points = Line((0f, 5f), (10f, 5f));

            var river = new RiverPath(points);

            Assert.AreSame(points, river.Valley);
            Assert.AreEqual(0f, river.MeanderSwing);
        }

        [Test]
        public void Generate_MeandersAlongTheValleyLineOfTheGround()
        {
            // A ridge across the map, so the valley is confined in places.
            var ground = new FloatMap(Size);
            for (int y = 0; y <= Size.Y; y++)
            for (int x = 18; x <= 22; x++)
                ground[x, y] = 40f;

            var river = RiverPath.Generate(ground, GridFixtures.EvenRock(ground), CardinalDirection.West, CardinalDirection.East, 20f, 1, Scale);

            var valley = ValleyLine.Generate(ground, GridFixtures.EvenRock(ground), CardinalDirection.West, CardinalDirection.East, Scale);
            CollectionAssert.AreEqual(valley.Points, river.Valley);
            CollectionAssert.AreEqual(valley.Confinement, river.Confinement);
            CollectionAssert.AreEqual(Meanders.Course(valley.Points, valley.Confinement, 20f, 1, Scale, Size), river.Centreline);
            Assert.AreEqual(Meanders.Swing(20f, Scale), river.MeanderSwing);
        }

        [Test]
        public void Generate_TakesAMapOfMinMapSize_AndRejectsAnySmaller()
        {
            var least = RiverPath.MinMapSize;

            var river = RiverPath.Generate(new FloatMap(least), GridFixtures.EvenRock(new FloatMap(least)), CardinalDirection.West, CardinalDirection.East, 20f, 1, Scale);

            Assert.AreEqual(0, river.Entry.x);
            Assert.AreEqual(least.X, river.Exit.x);
            Assert.Throws<ArgumentException>(() => RiverPath.Generate(new FloatMap(least.X - 1, 20), GridFixtures.EvenRock(new FloatMap(least.X - 1, 20)), CardinalDirection.West, CardinalDirection.East, 20f, 1, Scale));
            Assert.Throws<ArgumentException>(() => RiverPath.Generate(new FloatMap(20, least.Y - 1), GridFixtures.EvenRock(new FloatMap(20, least.Y - 1)), CardinalDirection.West, CardinalDirection.East, 20f, 1, Scale));
        }

        [Test]
        public void Vertices_FollowAStraightCentreline()
        {
            var river = new RiverPath(Line((0f, 5f), (10f, 5f)));

            Assert.AreEqual(11, river.Vertices.Count);
            for (int x = 0; x <= 10; x++) Assert.AreEqual((x, 5), river.Vertices[x]);
        }

        [Test]
        public void Vertices_StepAroundCornersOfADiagonalCentreline()
        {
            var river = new RiverPath(Line((0f, 0f), (3f, 3f)));

            Assert.AreEqual((0, 0), river.Entry);
            Assert.AreEqual((3, 3), river.Exit);
            Assert.AreEqual(7, river.Vertices.Count);
        }

        [Test]
        public void Vertices_CutOffALoopWhereTheCentrelineCrossesItself()
        {
            // East, then a loop north and back west across its own course, then on east.
            var river = new RiverPath(Line((0f, 5f), (6f, 5f), (6f, 8f), (3f, 8f), (3f, 3f), (3f, 5f), (10f, 5f)));

            var seen = new HashSet<(int x, int y)>();
            foreach (var v in river.Vertices) Assert.IsTrue(seen.Add(v), $"vertex {v} visited twice");
            Assert.AreEqual((0, 5), river.Entry);
            Assert.AreEqual((10, 5), river.Exit);
        }
    }
}
