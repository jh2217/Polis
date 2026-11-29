using System;
using System.Collections.Generic;
using NUnit.Framework;
using Polis.Sim.Grids;
using Polis.Sim.Hydrology;

namespace Polis.Sim.Tests.Hydrology
{
    public class MeandersTests
    {
        private static readonly GridScale Scale = new GridScale(10f, 2f);
        private static readonly MapSize Size = new MapSize(60, 30);
        private const float ChannelWidth = 20f;
        private const float ValleyRow = 15f;

        // A straight valley line from the west edge to the east along ValleyRow, a point every half tile.
        private static List<(float x, float y)> StraightValley(float row = ValleyRow)
        {
            var points = new List<(float x, float y)>();
            for (int i = 0; i <= 2 * Size.X; i++) points.Add((i / 2f, row));
            return points;
        }

        private static float[] Everywhere(int count, float confinement)
        {
            var values = new float[count];
            for (int i = 0; i < count; i++) values[i] = confinement;
            return values;
        }

        private static List<(float x, float y)> Course(IReadOnlyList<float> confinement, ulong seed = 1) =>
            Meanders.Course(StraightValley(), confinement, ChannelWidth, seed, Scale, Size);

        [Test]
        public void Swing_IsAQuarterOfAMeanderWavelengthOf11ChannelWidths()
        {
            Assert.AreEqual(0.25f * 11f * ChannelWidth, Meanders.Swing(ChannelWidth, Scale), 1e-3f);
        }

        [Test]
        public void Swing_InMetresDoesNotDependOnTheCellSize()
        {
            Assert.AreEqual(Meanders.Swing(ChannelWidth, Scale), Meanders.Swing(ChannelWidth, new GridScale(4f, 2f)), 1e-3f);
        }

        [Test]
        public void Swing_GrowsWithTheRiversWidth()
        {
            Assert.Greater(Meanders.Swing(40f, Scale), Meanders.Swing(5f, Scale));
            Assert.Greater(Meanders.Swing(5f, Scale), 0f);
        }

        [Test]
        public void Course_HasOnePointPerValleyPoint_AndMeandersWhereTheValleyIsOpen()
        {
            var valley = StraightValley();

            var course = Course(Everywhere(valley.Count, 0f));

            Assert.AreEqual(valley.Count, course.Count);
            float farthest = 0f;
            foreach (var (_, y) in course) farthest = Math.Max(farthest, Math.Abs(y - ValleyRow));
            Assert.Greater(farthest, 0f);
        }

        [Test]
        public void Course_StaysWithinTheSwingOfTheValleyLine_LessWhereConfined()
        {
            // Open in the west half, half confined in the east.
            var valley = StraightValley();
            var confinement = new float[valley.Count];
            for (int i = 0; i < confinement.Length; i++) confinement[i] = valley[i].x < Size.X / 2f ? 0f : 0.5f;

            var course = Course(confinement);

            float swing = Meanders.Swing(ChannelWidth, Scale) / Scale.MetersPerTile;
            for (int i = 0; i < course.Count; i++)
                Assert.LessOrEqual(Math.Abs(course[i].y - ValleyRow), swing * (1f - confinement[i] * confinement[i]) + 1e-3f, $"point {i}");
        }

        [Test]
        public void Course_FollowsTheValleyLineWhereFullyConfined()
        {
            var valley = StraightValley();

            var course = Course(Everywhere(valley.Count, 1f));

            CollectionAssert.AreEqual(valley, course);
        }

        [Test]
        public void Course_RunsStraightInFromTheEdgeAtEitherEnd()
        {
            var valley = StraightValley();

            var course = Course(Everywhere(valley.Count, 0f));

            for (int i = 0; i < course.Count; i++)
                if (valley[i].x <= RiverPath.EdgeMargin || valley[i].x >= Size.X - RiverPath.EdgeMargin)
                    Assert.AreEqual(valley[i], course[i], $"point {i}");
        }

        [Test]
        public void Course_KeepsAwayFromTheMapsEdge()
        {
            // A valley close to the south edge: the meanders would swing off the map.
            var valley = StraightValley(row: 3f);

            var course = Meanders.Course(valley, Everywhere(valley.Count, 0f), ChannelWidth, 1, Scale, Size);

            foreach (var (x, y) in course)
                Assert.IsTrue(y >= RiverPath.EdgeMargin && y <= Size.Y - RiverPath.EdgeMargin, $"at ({x}, {y})");
        }

        [Test]
        public void Course_SameSeedGivesTheSameCourse_DifferentSeedsDiffer()
        {
            var open = Everywhere(StraightValley().Count, 0f);

            CollectionAssert.AreEqual(Course(open, 5), Course(open, 5));
            CollectionAssert.AreNotEqual(Course(open, 5), Course(open, 6));
        }

        [Test]
        public void Course_RejectsConfinementThatDoesNotMatchTheValley()
        {
            Assert.Throws<ArgumentException>(() => Course(new float[3]));
        }

        [Test]
        public void Course_GrowsToItsFullSwingWithinAQuarterWavelengthOfTheStraightRunIn()
        {
            // Wavelength 11 channel widths: 22 tiles. A tile past the straight run in, the course can be at most
            // 1 / (a quarter of 22) of its swing off the valley line.
            var valley = StraightValley();

            var course = Course(Everywhere(valley.Count, 0f));

            float swing = Meanders.Swing(ChannelWidth, Scale) / Scale.MetersPerTile;
            float quarterWavelength = 0.25f * 11f * ChannelWidth / Scale.MetersPerTile;
            for (int i = 0; i < course.Count; i++)
            {
                float pastRunIn = Math.Min(valley[i].x, Size.X - valley[i].x) - RiverPath.EdgeMargin;
                if (pastRunIn <= 0f || pastRunIn >= quarterWavelength) continue;
                Assert.LessOrEqual(Math.Abs(course[i].y - ValleyRow), swing * pastRunIn / quarterWavelength + 1e-3f, $"point {i}");
            }
        }

        [Test]
        public void Course_SwingsLeftAndRightInTurn_AboutTwiceAWavelength()
        {
            // A long, straight, open valley: a meander train crosses its valley line twice every wavelength (11
            // channel widths, here 22 tiles), give or take how much the bends drift.
            var size = new MapSize(1000, 60);
            var valley = new List<(float x, float y)>();
            for (int i = 0; i <= 2 * size.X; i++) valley.Add((i / 2f, 30f));
            float wavelength = 11f * ChannelWidth / Scale.MetersPerTile;

            for (ulong seed = 1; seed <= 5; seed++)
            {
                var course = Meanders.Course(valley, Everywhere(valley.Count, 0f), ChannelWidth, seed, Scale, size);
                int crossings = 0;
                for (int i = 1; i < course.Count; i++)
                    if (Math.Sign(course[i].y - 30f) * Math.Sign(course[i - 1].y - 30f) < 0) crossings++;
                float perWavelength = crossings / (size.X / wavelength);
                Assert.That(perWavelength, Is.InRange(1.6f, 2.4f), $"seed {seed}");
            }
        }

        [Test]
        public void Course_BendsVaryInSize_SomeBarelyBending()
        {
            // On a long, straight, open valley, the farthest the course swings between two crossings of the valley line
            // differs from bend to bend: the smallest bends are well under half the largest.
            var size = new MapSize(1000, 60);
            var valley = new List<(float x, float y)>();
            for (int i = 0; i <= 2 * size.X; i++) valley.Add((i / 2f, 30f));

            var course = Meanders.Course(valley, Everywhere(valley.Count, 0f), ChannelWidth, 1, Scale, size);

            var bends = new List<float>();
            float farthest = 0f;
            for (int i = 1; i < course.Count; i++)
            {
                if (Math.Sign(course[i].y - 30f) * Math.Sign(course[i - 1].y - 30f) < 0)
                {
                    bends.Add(farthest);
                    farthest = 0f;
                }
                farthest = Math.Max(farthest, Math.Abs(course[i].y - 30f));
            }
            bends.RemoveAt(0);
            bends.Sort();
            Assert.Less(bends[bends.Count / 10], 0.5f * bends[bends.Count - 1 - bends.Count / 10]);
        }

        [Test]
        public void Course_OfARiverWithNoWidth_IsItsValleyLine()
        {
            var valley = StraightValley();

            var course = Meanders.Course(valley, Everywhere(valley.Count, 0f), 0f, 1, Scale, Size);

            CollectionAssert.AreEqual(valley, course);
        }
    }
}
