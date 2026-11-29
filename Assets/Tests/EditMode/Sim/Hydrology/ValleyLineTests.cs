using System;
using System.Collections.Generic;
using NUnit.Framework;
using Polis.Sim.Grids;
using Polis.Sim.Hydrology;

namespace Polis.Sim.Tests.Hydrology
{
    public class ValleyLineTests
    {
        private static readonly GridScale Scale = new GridScale(10f, 2f);
        private static readonly MapSize Size = new MapSize(40, 30);

        // Flat ground with a 40 m ridge across the whole map from south to north, which the valley has to cut through.
        private static FloatMap Ridge()
        {
            var ground = new FloatMap(Size);
            for (int y = 0; y <= Size.Y; y++)
            for (int x = 18; x <= 22; x++)
                ground[x, y] = 40f;
            return ground;
        }

        [TestCaseSource(typeof(GridFixtures), nameof(GridFixtures.Crossings))]
        public void Generate_RunsFromTheEntrySideToTheExitSide(CardinalDirection entry, CardinalDirection exit)
        {
            var valley = ValleyLine.Generate(new FloatMap(Size), GridFixtures.EvenRock(new FloatMap(Size)), entry, exit, Scale);

            Assert.IsTrue(GridFixtures.OnSide(valley.Points[0].x, valley.Points[0].y, entry, Size), $"starts at {valley.Points[0]}");
            Assert.IsTrue(GridFixtures.OnSide(valley.Points[valley.Points.Count - 1].x, valley.Points[valley.Points.Count - 1].y, exit, Size), $"ends at {valley.Points[valley.Points.Count - 1]}");
        }

        [TestCaseSource(typeof(GridFixtures), nameof(GridFixtures.Crossings))]
        public void Generate_KeepsAwayFromTheEdgeExceptWhereItRunsInAndOut(CardinalDirection entry, CardinalDirection exit)
        {
            var valley = ValleyLine.Generate(new FloatMap(Size), GridFixtures.EvenRock(new FloatMap(Size)), entry, exit, Scale);

            var along = Polyline.DistancesAlong(valley.Points);
            float length = along[along.Length - 1];
            float margin = RiverPath.EdgeMargin;
            for (int i = 0; i < valley.Points.Count; i++)
            {
                if (along[i] <= margin || along[i] >= length - margin) continue;
                var (x, y) = valley.Points[i];
                Assert.IsTrue(x >= margin - 1e-3f && y >= margin - 1e-3f && x <= Size.X - margin + 1e-3f && y <= Size.Y - margin + 1e-3f, $"point {i} at ({x}, {y})");
            }
        }

        [Test]
        public void Generate_PlacesPointsEvenlyAlongTheLine()
        {
            var valley = ValleyLine.Generate(Ridge(), GridFixtures.EvenRock(Ridge()), CardinalDirection.West, CardinalDirection.North, Scale);

            for (int i = 1; i < valley.Points.Count; i++)
                Assert.LessOrEqual(Polyline.Distance(valley.Points[i - 1], valley.Points[i]), 0.5f + 1e-4f, $"point {i}");
        }

        [Test]
        public void Generate_GoesAroundAHillThroughTheLowGround()
        {
            // Flat ground with a 50 m hill rising from the south edge across the straight way from west to east,
            // leaving a low gap to its north.
            var ground = new FloatMap(Size);
            for (int y = 0; y <= 18; y++)
            for (int x = 15; x <= 25; x++)
                ground[x, y] = 50f;

            var valley = ValleyLine.Generate(ground, GridFixtures.EvenRock(ground), CardinalDirection.West, CardinalDirection.East, Scale);

            foreach (var (x, y) in valley.Points)
                if (x >= 15f && x <= 25f)
                    Assert.Greater(y, 18f, $"valley at ({x}, {y}) runs over the hill");
        }

        [Test]
        public void Generate_EntersAndLeavesWhereItsEdgesAreLowest()
        {
            // Ground falling 1 m per tile toward row 20 from both sides: a trough the valley should enter and leave by.
            var ground = new FloatMap(Size);
            for (int y = 0; y <= Size.Y; y++)
            for (int x = 0; x <= Size.X; x++)
                ground[x, y] = Math.Abs(y - 20);

            var valley = ValleyLine.Generate(ground, GridFixtures.EvenRock(ground), CardinalDirection.West, CardinalDirection.East, Scale);

            Assert.AreEqual((0f, 20f), valley.Points[0]);
            Assert.AreEqual((40f, 20f), valley.Points[valley.Points.Count - 1]);
        }

        [Test]
        public void Generate_IsConfinedWhereItCutsThroughHighGround_AndOpenInTheLowland()
        {
            var valley = ValleyLine.Generate(Ridge(), GridFixtures.EvenRock(Ridge()), CardinalDirection.West, CardinalDirection.East, Scale);

            Assert.AreEqual(valley.Points.Count, valley.Confinement.Count);
            float atRidge = 0f;
            for (int i = 0; i < valley.Points.Count; i++)
            {
                var (x, _) = valley.Points[i];
                if (x >= 19f && x <= 21f) atRidge = Math.Max(atRidge, valley.Confinement[i]);
                if (x <= 6f) Assert.AreEqual(0f, valley.Confinement[i], 1e-3f, $"open lowland at {x}");
            }
            Assert.Greater(atRidge, 0.5f);
        }

        [Test]
        public void Generate_OnLevelGroundIsOpenEverywhere()
        {
            var valley = ValleyLine.Generate(new FloatMap(Size), GridFixtures.EvenRock(new FloatMap(Size)), CardinalDirection.South, CardinalDirection.East, Scale);

            foreach (float c in valley.Confinement) Assert.AreEqual(0f, c);
        }

        [Test]
        public void Generate_RejectsAMapTooSmallForARiver()
        {
            Assert.Throws<ArgumentException>(() => ValleyLine.Generate(new FloatMap(3, 20), GridFixtures.EvenRock(new FloatMap(3, 20)), CardinalDirection.West, CardinalDirection.East, Scale));
        }

        [Test]
        public void Generate_JudgesConfinementInMetresWhateverTheTileSize()
        {
            // The same 400 m by 300 m ground on 10 m and on 5 m tiles: a 40 m high ridge, 40 m wide, across the map.
            ValleyLine Valley(float metersPerTile)
            {
                var size = new MapSize((int)(400f / metersPerTile), (int)(300f / metersPerTile));
                var ground = new FloatMap(size);
                for (int y = 0; y <= size.Y; y++)
                for (int x = 0; x <= size.X; x++)
                    if (Math.Abs(x * metersPerTile - 200f) <= 20f) ground[x, y] = 40f;
                return ValleyLine.Generate(ground, GridFixtures.EvenRock(ground), CardinalDirection.West, CardinalDirection.East, new GridScale(metersPerTile, 2f));
            }

            float AtRidge(ValleyLine valley, float metersPerTile)
            {
                float most = 0f;
                for (int i = 0; i < valley.Points.Count; i++)
                    if (Math.Abs(valley.Points[i].x * metersPerTile - 200f) <= 10f) most = Math.Max(most, valley.Confinement[i]);
                return most;
            }

            float coarse = AtRidge(Valley(10f), 10f);
            float fine = AtRidge(Valley(5f), 5f);

            Assert.Greater(coarse, 0.5f);
            Assert.AreEqual(coarse, fine, 0.15f);
        }

        [Test]
        public void Generate_GoesAroundHardGroundAcrossLevelGround()
        {
            // Level ground, soft everywhere but for a block of hard rock across the straight way from west to east,
            // rising from the south edge and leaving soft ground to its north.
            var level = new FloatMap(Size);
            var hardness = new FloatMap(Size);
            for (int y = 0; y <= 18; y++)
            for (int x = 15; x <= 25; x++)
                hardness[x, y] = 1f;

            var valley = ValleyLine.Generate(level, hardness, CardinalDirection.West, CardinalDirection.East, Scale);

            // Smoothing rounds the route's corners where it bends around the block, so look along the block's middle.
            foreach (var (x, y) in valley.Points)
                if (x >= 17f && x <= 23f)
                    Assert.Greater(y, 18f, $"valley at ({x}, {y}) runs through the hard rock");
        }

        [Test]
        public void Generate_RejectsHardnessOfADifferentSize()
        {
            Assert.Throws<ArgumentException>(() =>
                ValleyLine.Generate(new FloatMap(Size), new FloatMap(10, 10), CardinalDirection.West, CardinalDirection.East, Scale));
        }
    }
}
