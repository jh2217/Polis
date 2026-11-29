using NUnit.Framework;
using Polis.Sim.Grids;
using Polis.Sim.Hydrology;

namespace Polis.Sim.City.Tests
{
    public class CityMapGeneratorTests
    {
        private static CityMapSettings Seeded(ulong seed)
        {
            var s = CityMapSettings.Default;
            s.Elevation.UseSeed = true;
            s.Elevation.Seed = seed;
            return s;
        }

        [Test]
        public void Generate_AllFieldsMatchTheMapSize()
        {
            var state = CityMapGenerator.Generate(new MapSize(20, 12), new SimRng(1), CityMapSettings.Default);

            Assert.AreEqual(20, state.Size.X);
            Assert.AreEqual(12, state.Size.Y);
            int vertices = 21 * 13;
            Assert.AreEqual(vertices, state.Heights.Data.Length);
            Assert.AreEqual(vertices, state.Flatness.Data.Length);
            Assert.AreEqual(vertices, state.RockHardness.Data.Length);
            Assert.AreEqual(vertices, state.Temperature.Data.Length);
            Assert.AreEqual(vertices, state.PrecipitationIndex.Data.Length);
            Assert.AreEqual(vertices, state.SurfaceHumidity.Data.Length);
        }

        [Test]
        public void Generate_SurfaceHumidity_StaysBetweenZeroAndOne()
        {
            var state = CityMapGenerator.Generate(new MapSize(20, 12), new SimRng(1), CityMapSettings.Default);

            foreach (float v in state.SurfaceHumidity.Data) Assert.That(v, Is.InRange(0f, 1f));
        }

        [Test]
        public void Generate_SameSeed_ProducesIdenticalFields_DifferentSeedDiffers()
        {
            var a = CityMapGenerator.Generate(new MapSize(24, 24), new SimRng(1), Seeded(5));
            var b = CityMapGenerator.Generate(new MapSize(24, 24), new SimRng(99), Seeded(5));
            var c = CityMapGenerator.Generate(new MapSize(24, 24), new SimRng(1), Seeded(6));

            CollectionAssert.AreEqual(a.Heights.Data, b.Heights.Data);
            CollectionAssert.AreEqual(a.Flatness.Data, b.Flatness.Data);
            CollectionAssert.AreEqual(a.RockHardness.Data, b.RockHardness.Data);
            CollectionAssert.AreEqual(a.Temperature.Data, b.Temperature.Data);
            CollectionAssert.AreNotEqual(a.Heights.Data, c.Heights.Data);
            CollectionAssert.AreNotEqual(a.Temperature.Data, c.Temperature.Data);
        }

        [Test]
        public void Generate_UseSeedOff_RngDecidesTheTerrainAndSoTheTemperature()
        {
            var s = CityMapSettings.Default;

            var a = CityMapGenerator.Generate(new MapSize(24, 24), new SimRng(3), s);
            var b = CityMapGenerator.Generate(new MapSize(24, 24), new SimRng(4), s);

            CollectionAssert.AreNotEqual(a.Heights.Data, b.Heights.Data);
            CollectionAssert.AreNotEqual(a.Temperature.Data, b.Temperature.Data);
        }

        [Test]
        public void Generate_WithoutAMajorRiver_FilledHeightsAreTheHeightsWithTheirDepressionsFilled()
        {
            var settings = Seeded(8);
            settings.MajorRiver.Inflow = 0f;
            var state = CityMapGenerator.Generate(new MapSize(24, 24), new SimRng(1), settings);

            CollectionAssert.AreEqual(PitFilling.Filled(state.Heights).Data, state.FilledHeights.Data);
        }

        [Test]
        public void Generate_WithoutAMajorRiver_AllTheRunoffLeavesTheMap()
        {
            var size = new MapSize(24, 24);
            var settings = Seeded(8);
            settings.MajorRiver.Inflow = 0f;
            var state = CityMapGenerator.Generate(size, new SimRng(1), settings);

            var flow = FlowDirectionGenerator.Generate(state.FilledHeights);
            var runoff = Runoff.Of(state.Precipitation, state.Temperature);
            float tileArea = CityScale.MetersPerTile * CityScale.MetersPerTile;
            float secondsPerYear = 365.25f * 24f * 3600f;
            float expected = 0f, leaving = 0f;
            for (int y = 0; y <= size.Y; y++)
            for (int x = 0; x <= size.X; x++)
            {
                expected += runoff[x, y] / 1000f * tileArea / secondsPerYear;
                if (!flow[x, y].HasValue) leaving += state.Discharge[x, y];
            }
            Assert.Greater(expected, 0f);
            Assert.AreEqual(expected, leaving, expected * 1e-4f);
        }

        [Test]
        public void Generate_ADryRegionWithoutAMajorRiverHasNoStreams()
        {
            var settings = Seeded(8);
            settings.Climate.AnnualPrecipitation = 0f;
            settings.MajorRiver.Inflow = 0f;

            var state = CityMapGenerator.Generate(new MapSize(24, 24), new SimRng(1), settings);

            foreach (float q in state.Discharge.Data) Assert.AreEqual(0f, q);
            foreach (float w in state.StreamWidth.Data) Assert.AreEqual(0f, w);
        }

        [Test]
        public void Generate_AMajorRiverCrossesEvenADryRegion()
        {
            var settings = Seeded(8);
            settings.Climate.AnnualPrecipitation = 0f;
            settings.MajorRiver.Inflow = 20f;
            settings.MajorRiver.EntrySide = CardinalDirection.West;
            settings.MajorRiver.ExitSide = CardinalDirection.East;
            var size = new MapSize(24, 24);

            var state = CityMapGenerator.Generate(size, new SimRng(1), settings);

            // With no rain, the only water is the river's: it runs all the way across the map at its full inflow.
            var columns = new bool[size.X + 1];
            for (int y = 0; y <= size.Y; y++)
            for (int x = 0; x <= size.X; x++)
            {
                if (state.Discharge[x, y] == 0f) continue;
                Assert.AreEqual(20f, state.Discharge[x, y], 1e-3f, $"at ({x}, {y})");
                Assert.Greater(state.StreamWidth[x, y], 0f, $"at ({x}, {y})");
                columns[x] = true;
            }
            foreach (bool crossed in columns) Assert.IsTrue(crossed);
        }

        [Test]
        public void Generate_StreamWidthFollowsTheDischarge()
        {
            var state = CityMapGenerator.Generate(new MapSize(24, 24), new SimRng(1), Seeded(8));

            CollectionAssert.AreEqual(StreamChannel.WidthOf(state.Discharge).Data, state.StreamWidth.Data);
        }

        [Test]
        public void Generate_DischargeIsTheLocalDischargeGatheredAlongTheFlow()
        {
            var state = CityMapGenerator.Generate(new MapSize(40, 40), new SimRng(1), Seeded(8));

            CollectionAssert.AreEqual(FlowAccumulation.Accumulated(state.Flow, state.LocalDischarge).Data, state.Discharge.Data);
        }

        [Test]
        public void Generate_LocalDischarge_IsTheRunoffOfEveryTile_PlusTheMajorRiversInflow()
        {
            var settings = Seeded(8);
            settings.MajorRiver.Inflow = 20f;
            var state = CityMapGenerator.Generate(new MapSize(40, 40), new SimRng(1), settings);

            double runoff = 0, local = 0;
            float tileArea = CityScale.MetersPerTile * CityScale.MetersPerTile;
            foreach (float r in Runoff.Of(state.Precipitation, state.Temperature).Data)
                runoff += r / 1000.0 * tileArea / (365.25 * 24 * 3600);
            foreach (float q in state.LocalDischarge.Data) local += q;
            Assert.Greater(runoff, 0.0);
            Assert.AreEqual(runoff + 20.0, local, 1e-3);
        }

        [Test]
        public void Generate_HigherGroundIsColder()
        {
            var state = CityMapGenerator.Generate(new MapSize(24, 24), new SimRng(1), Seeded(8));

            var heights = state.Heights.Data;
            var temperature = state.Temperature.Data;
            for (int i = 0; i < heights.Length; i++)
            for (int j = 0; j < heights.Length; j++)
                if (heights[i] > heights[j])
                    Assert.Less(temperature[i], temperature[j]);
        }

        [Test]
        public void Generate_PrecipitationIsTheRegionsEverywhere()
        {
            var settings = Seeded(8);
            settings.Climate.AnnualPrecipitation = 1500f;

            var state = CityMapGenerator.Generate(new MapSize(24, 24), new SimRng(1), settings);

            foreach (float v in state.Precipitation.Data) Assert.AreEqual(1500f, v);
        }

        [Test]
        public void Generate_AHigherSiteKeepsTheTerrain_AndIsColder()
        {
            var lowland = Seeded(8);
            var upland = Seeded(8);
            upland.SiteElevation = 1000f;

            var low = CityMapGenerator.Generate(new MapSize(24, 24), new SimRng(1), lowland);
            var high = CityMapGenerator.Generate(new MapSize(24, 24), new SimRng(1), upland);

            CollectionAssert.AreEqual(low.Heights.Data, high.Heights.Data);
            for (int i = 0; i < low.Temperature.Data.Length; i++)
                Assert.AreEqual(low.Temperature.Data[i] - 6.5f, high.Temperature.Data[i], 1e-3f);
        }

        [Test]
        public void Generate_TakesAMapOfMinMapSize_WithItsRiver()
        {
            var settings = Seeded(8);
            settings.MajorRiver.Inflow = 20f;

            var state = CityMapGenerator.Generate(CityMapGenerator.MinMapSize, new SimRng(1), settings);

            float most = 0f;
            foreach (float q in state.Discharge.Data) most = System.Math.Max(most, q);
            Assert.GreaterOrEqual(most, 20f);
        }

        [Test]
        public void Generate_RejectsAMapSmallerThanMinMapSize()
        {
            var least = CityMapGenerator.MinMapSize;

            Assert.Throws<System.ArgumentOutOfRangeException>(() => CityMapGenerator.Generate(new MapSize(least.X - 1, 24), new SimRng(1), Seeded(8)));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => CityMapGenerator.Generate(new MapSize(24, least.Y - 1), new SimRng(1), Seeded(8)));
        }

        [TestCase(1UL)]
        [TestCase(2UL)]
        [TestCase(3UL)]
        public void Generate_TheMajorRiversValleyAddsNoCliffs(ulong seed)
        {
            // The same terrain with and without the river: every tile that is a cliff with it was a cliff without it.
            var dry = Seeded(seed);
            dry.MajorRiver.Inflow = 0f;
            var wet = Seeded(seed);
            wet.MajorRiver.Inflow = 20f;
            wet.MajorRiver.EntrySide = CardinalDirection.West;
            wet.MajorRiver.ExitSide = CardinalDirection.South;

            var without = TileShape.AllOf(CityMapGenerator.Generate(new MapSize(64, 64), new SimRng(seed), dry).Heights);
            var with = TileShape.AllOf(CityMapGenerator.Generate(new MapSize(64, 64), new SimRng(seed), wet).Heights);

            for (int i = 0; i < with.Length; i++)
                if (with[i].IsCliff) Assert.IsTrue(without[i].IsCliff, $"tile {i} became a cliff");
        }
    }
}
