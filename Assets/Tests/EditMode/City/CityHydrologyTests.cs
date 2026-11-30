using System.Linq;
using NUnit.Framework;
using Polis.Sim.Grids;

namespace Polis.Sim.City.Tests
{
    public class CityHydrologyTests
    {
        private static CityMapState MapWithRiver()
        {
            var settings = CityMapSettings.Default;
            settings.Elevation.UseSeed = true;
            settings.Elevation.Seed = 8;
            settings.MajorRiver.Inflow = 20f;
            return CityMapGenerator.Generate(new MapSize(40, 40), new SimRng(1), settings);
        }

        // The index of a course vertex in the middle third of the course whose column the course crosses only there,
        // so a dam along that column cuts the course once.
        private static int SingleCrossing(CityMapState map)
        {
            var course = map.RiverCourse;
            for (int k = course.Count / 3; k < 2 * course.Count / 3; k++)
                if (course.Count(v => v.x == course[k].x) == 1) return k;
            Assert.Fail("The course crosses every middle column more than once.");
            return -1;
        }

        // The ground with every vertex of column x raised to `crest` steps where lower: a dam across the whole map.
        private static HeightMap DammedAt(HeightMap terrain, int x, int crest)
        {
            var ground = terrain.Copy();
            for (int y = 0; y < ground.VertexSize.Y; y++)
                if (ground[x, y] < crest) ground[x, y] = crest;
            return ground;
        }

        private static CityHydrology.Result Of(CityMapState map, HeightMap ground) =>
            CityHydrology.Of(map.Heights, ground, map.RiverCourse, map.RiverEntrySide, map.LocalDischarge);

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
            var middle = map.RiverCourse[SingleCrossing(map)];
            int crest = map.RiverCourse.Max(v => map.Heights[v.x, v.y]) + 2;

            var result = Of(map, DammedAt(map.Heights, middle.x, crest));

            // Every course vertex upstream of the dam stands under the reservoir, the entry included: the valley where
            // the river comes in does not drain while its course is cut.
            foreach (var (x, y) in map.RiverCourse.TakeWhile(v => v.x != middle.x))
                Assert.AreEqual(crest, result.Filled[x, y], $"course vertex ({x}, {y})");
        }

        [Test]
        public void Of_ADamAcrossTheRiver_LeavesItFlowingBelowTheDam()
        {
            var map = MapWithRiver();
            var middle = map.RiverCourse[SingleCrossing(map)];
            int crest = map.RiverCourse.Max(v => map.Heights[v.x, v.y]) + 2;

            var result = Of(map, DammedAt(map.Heights, middle.x, crest));

            // Below the dam the course still drains as it did: as generated, nothing is filled there.
            foreach (var (x, y) in map.RiverCourse.SkipWhile(v => v.x != middle.x).Skip(3))
                Assert.AreEqual(map.Heights[x, y], result.Filled[x, y], $"course vertex ({x}, {y})");
        }
    }
}
