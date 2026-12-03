using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Polis.Sim.Grids;

namespace Polis.Sim.City.Tests
{
    public class CityHydrologyTests
    {
        private static readonly CardinalDirection[] EntrySides =
            { CardinalDirection.West, CardinalDirection.East, CardinalDirection.North, CardinalDirection.South };

        private static CityMapState MapWithRiver(CardinalDirection entrySide = CardinalDirection.West)
        {
            var settings = CityMapSettings.Default;
            settings.Elevation.UseSeed = true;
            settings.Elevation.Seed = 8;
            settings.MajorRiver.Inflow = 20f;
            settings.MajorRiver.EntrySide = entrySide;
            settings.MajorRiver.ExitSide = entrySide.Opposite();
            return CityMapGenerator.Generate(new MapSize(40, 40), new SimRng(1), settings);
        }

        // Where a vertex lies along the river's general direction: its column for a river entering from the west or
        // east, its row for one entering from the north or south. A dam across the river covers one such line.
        private static Func<(int x, int y), int> Along(CityMapState map)
        {
            var (ex, ey) = map.RiverCourse[0];
            var (lx, ly) = map.RiverCourse[map.RiverCourse.Count - 1];
            return Math.Abs(lx - ex) >= Math.Abs(ly - ey) ? v => v.x : v => v.y;
        }

        // The index of a course vertex in the middle third of the course whose line across the river the course
        // crosses only there, so a dam along that line cuts the course once.
        private static int SingleCrossing(CityMapState map)
        {
            var course = map.RiverCourse;
            var along = Along(map);
            for (int k = course.Count / 3; k < 2 * course.Count / 3; k++)
                if (course.Count(v => along(v) == along(course[k])) == 1) return k;
            Assert.Fail("The course crosses every middle line more than once.");
            return -1;
        }

        // The ground with every vertex on the line across the river through `at` raised to `crest` steps where lower:
        // a dam across the whole map.
        private static HeightMap DammedAt(CityMapState map, (int x, int y) at, int crest)
        {
            var along = Along(map);
            var ground = map.Heights.Copy();
            for (int y = 0; y < ground.VertexSize.Y; y++)
            for (int x = 0; x < ground.VertexSize.X; x++)
                if (along((x, y)) == along(at) && ground[x, y] < crest) ground[x, y] = crest;
            return ground;
        }

        private static CityHydrology.Result Of(CityMapState map, HeightMap ground) =>
            CityHydrology.Of(map.Heights, ground, map.RiverCourse, map.LocalDischarge);

        [Test]
        public void Of_TheGroundAsGenerated_GivesTheGeneratorsMaps()
        {
            var map = MapWithRiver();

            var result = Of(map, map.Heights);

            CollectionAssert.AreEqual(map.FilledHeights.Data, result.Filled.Data);
            CollectionAssert.AreEqual(map.Discharge.Data, result.Discharge.Data);
            for (int y = 0; y < map.Heights.VertexSize.Y; y++)
            for (int x = 0; x < map.Heights.VertexSize.X; x++)
                Assert.AreEqual(map.Flow[x, y], result.Flow[x, y], $"at ({x}, {y})");
        }

        [Test]
        public void Of_ADamAcrossTheRiver_BacksItsWaterUpToTheDamsCrest_AllTheWayToWhereItEnters()
        {
            var map = MapWithRiver();
            var along = Along(map);
            var middle = map.RiverCourse[SingleCrossing(map)];
            int crest = map.RiverCourse.Max(v => map.Heights[v.x, v.y]) + 2;

            var result = Of(map, DammedAt(map, middle, crest));

            // Every course vertex upstream of the dam stands under the reservoir, the entry included: the valley where
            // the river comes in does not drain while its course is cut.
            foreach (var (x, y) in map.RiverCourse.TakeWhile(v => along(v) != along(middle)))
                Assert.AreEqual(crest, result.Filled[x, y], $"course vertex ({x}, {y})");
        }

        [Test]
        public void Of_ADamAcrossTheRiver_ClosesTheEdgeAlongWhereItEnters_FromEverySide()
        {
            foreach (var side in EntrySides)
            {
                var map = MapWithRiver(side);
                var middle = map.RiverCourse[SingleCrossing(map)];
                int crest = map.RiverCourse.Max(v => map.Heights[v.x, v.y]) + 2;

                var result = Of(map, DammedAt(map, middle, crest));

                // The entry and its neighbours along the edge, which lie in the river's channel, no longer drain off
                // the map. (Whether the reservoir then fills to the crest depends on the rest of its rim: on some of
                // these maps a lower saddle elsewhere on the edge lets it out first.)
                var (ex, ey) = map.RiverCourse[0];
                var (outX, outY) = side.Step();
                foreach (var (x, y) in new[] { (ex, ey), (ex + outY, ey + outX), (ex - outY, ey - outX) })
                    Assert.IsNotNull(result.Flow[x, y], $"entering from the {side}, edge vertex ({x}, {y}) drains off the map");
            }
        }

        [Test]
        public void Of_ADamAcrossTheRiver_LeavesALowerValleyOnTheEntryEdgeDraining()
        {
            // 12 by 12 tiles of floodplain at 5 steps, the river's channel at 4 along y = 6 from the west edge, and a
            // lower valley at 2 in the corner south of it, running off the same edge.
            var terrain = new HeightMap(12, 12);
            for (int y = 0; y <= 12; y++)
            for (int x = 0; x <= 12; x++)
                terrain[x, y] = y >= 9 && x <= 3 ? 2 : 5;
            var course = Enumerable.Range(0, 13).Select(x => (x, 6)).ToList();
            foreach (var (x, y) in course) terrain[x, y] = 4;
            var ground = terrain.Copy();
            for (int y = 0; y <= 12; y++) ground[6, y] = Math.Max(ground[6, y], 7);
            var local = new FloatMap(12, 12);
            local[0, 6] = 20f;

            var result = CityHydrology.Of(terrain, ground, course, local);

            // The river's own valley is held back: the entry and the floodplain beside it on the edge.
            foreach (var y in new[] { 5, 6, 7, 8 })
                Assert.IsNotNull(result.Flow[0, y], $"edge vertex (0, {y}) drains off the map");
            // The lower valley is not part of the reservoir: it still runs off the map, and nothing fills there.
            foreach (var y in new[] { 9, 10, 11, 12 })
            {
                Assert.IsNull(result.Flow[0, y], $"edge vertex (0, {y}), in the lower valley, no longer drains off the map");
                Assert.AreEqual(2, result.Filled[0, y]);
            }
        }

        [Test]
        public void Of_ADamAcrossTheRiver_DrainsLevelGroundBesideTheReservoirIntoTheCourse()
        {
            // 12 by 12 tiles of high ground (10 steps) with a floodplain at 5 along y = 3 to 9, the river's channel at 4 along y = 6, dammed to 7 at x = 8.
            // The reservoir backs up over the floodplain; its flat water drains into the river's course above the dam,
            // not away across the flat on a route of its own.
            var terrain = new HeightMap(12, 12);
            for (int y = 0; y <= 12; y++)
            for (int x = 0; x <= 12; x++)
                terrain[x, y] = y >= 3 && y <= 9 ? 5 : 10;
            var course = Enumerable.Range(0, 13).Select(x => (x, 6)).ToList();
            foreach (var (x, y) in course) terrain[x, y] = 4;
            var ground = terrain.Copy();
            for (int y = 0; y <= 12; y++) ground[8, y] = 7;
            var local = new FloatMap(12, 12);
            local[0, 6] = 20f;

            var result = CityHydrology.Of(terrain, ground, course, local);

            foreach (var start in new[] { (3, 3), (3, 9), (6, 4), (6, 8) })
            {
                (int x, int y)? at = start;
                int steps = 0;
                while (at != null && at.Value.y != 6 && steps++ < 40)
                    at = result.Flow.Downstream(at.Value.x, at.Value.y);
                Assert.IsNotNull(at, $"water from {start} leaves the map");
                Assert.AreEqual(6, at.Value.y, $"water from {start} does not reach the river's course");
                Assert.LessOrEqual(steps, 7, $"water from {start} takes {steps} steps to reach the course");
            }
        }

        [Test]
        public void Of_ADamAcrossTheRiver_LeavesItFlowingBelowTheDam()
        {
            var map = MapWithRiver();
            var along = Along(map);
            var middle = map.RiverCourse[SingleCrossing(map)];
            int crest = map.RiverCourse.Max(v => map.Heights[v.x, v.y]) + 2;

            var result = Of(map, DammedAt(map, middle, crest));

            // Below the dam the course still drains as it did: as generated, nothing is filled there.
            foreach (var (x, y) in map.RiverCourse.SkipWhile(v => along(v) != along(middle)).Skip(3))
                Assert.AreEqual(map.Heights[x, y], result.Filled[x, y], $"course vertex ({x}, {y})");
        }

        [Test]
        public void Of_ACourseNotEnteringOnTheMapsEdge_Throws()
        {
            var heights = new HeightMap(4, 4);
            var course = new List<(int x, int y)> { (1, 2), (2, 2), (3, 2), (4, 2) };

            Assert.Throws<ArgumentException>(() => CityHydrology.Of(heights, heights, course, new FloatMap(4, 4)));
        }
    }
}
