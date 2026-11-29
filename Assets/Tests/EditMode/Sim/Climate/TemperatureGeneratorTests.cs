using NUnit.Framework;
using Polis.Sim.Climate;
using Polis.Sim.Grids;

namespace Polis.Sim.Tests.Climate
{
    public class TemperatureGeneratorTests
    {
        private static readonly GridScale Scale = new GridScale(10f, 2f);

        private static HeightMap SlopedMap(int size, int maxHeight)
        {
            var map = new HeightMap(size, size);
            for (int y = 0; y < map.VertexSize.Y; y++)
            for (int x = 0; x < map.VertexSize.X; x++)
                map[x, y] = maxHeight * x / size;
            return map;
        }

        [Test]
        public void Generate_HasOneTemperaturePerVertex_AndTheIndexIsInUnitRange()
        {
            var result = TemperatureGenerator.Generate(SlopedMap(24, 10), 0f, ClimateSettings.Default, Scale);

            Assert.AreEqual(25 * 25, result.Temperature.Data.Length);
            Assert.AreEqual(25 * 25, result.TemperatureIndex.Data.Length);
            foreach (float v in result.TemperatureIndex.Data) Assert.That(v, Is.InRange(0f, 1f));
        }

        [Test]
        public void Generate_EveryVertexHasTheTemperatureOfItsHeight()
        {
            var map = SlopedMap(24, 10);
            var climate = ClimateSettings.Default;

            var temperature = TemperatureGenerator.Generate(map, 0f, climate, Scale).Temperature;

            for (int y = 0; y < map.VertexSize.Y; y++)
            for (int x = 0; x < map.VertexSize.X; x++)
                Assert.AreEqual(TemperatureGenerator.TemperatureAtElevation(map[x, y] * Scale.MetersPerHeightStep, climate), temperature[x, y], 1e-5f);
        }

        [Test]
        public void Generate_TheIndexIsTheClimateIndexOfTheTemperature()
        {
            var result = TemperatureGenerator.Generate(SlopedMap(24, 10), 0f, ClimateSettings.Default, Scale);

            CollectionAssert.AreEqual(ClimateIndex.TemperatureIndexOf(result.Temperature).Data, result.TemperatureIndex.Data);
        }

        [Test]
        public void Generate_SeaLevelTemperature_ShiftsEveryVertexByTheSameAmount()
        {
            var map = SlopedMap(24, 10);
            var mild = ClimateSettings.Default;
            var hot = mild;
            hot.SeaLevelTemperature = mild.SeaLevelTemperature + 7f;

            var mildField = TemperatureGenerator.Generate(map, 0f, mild, Scale).Temperature;
            var hotField = TemperatureGenerator.Generate(map, 0f, hot, Scale).Temperature;

            for (int i = 0; i < mildField.Data.Length; i++)
                Assert.AreEqual(7f, hotField.Data[i] - mildField.Data[i], 1e-4f);
        }

        [Test]
        public void Generate_TheSameElevationIsTheSameTemperatureWhateverTheHeightStep()
        {
            // 10 steps of 2 m and 20 steps of 1 m are both 20 m up.
            var twoMetreSteps = GridFixtures.Level(4, 10);
            var oneMetreSteps = GridFixtures.Level(4, 20);

            var coarse = TemperatureGenerator.Generate(twoMetreSteps, 0f, ClimateSettings.Default, new GridScale(10f, 2f)).Temperature;
            var fine = TemperatureGenerator.Generate(oneMetreSteps, 0f, ClimateSettings.Default, new GridScale(10f, 1f)).Temperature;

            CollectionAssert.AreEqual(coarse.Data, fine.Data);
        }

        [Test]
        public void TemperatureAtElevation_IsTheSeaLevelTemperatureAtSeaLevel()
        {
            var climate = ClimateSettings.Default;

            Assert.AreEqual(climate.SeaLevelTemperature, TemperatureGenerator.TemperatureAtElevation(0f, climate), 1e-5f);
        }

        [Test]
        public void TemperatureAtElevation_IsAboutSixAndAHalfDegreesColderOneKilometreUp()
        {
            var climate = ClimateSettings.Default;
            Assert.AreEqual(climate.SeaLevelTemperature - 6.5f, TemperatureGenerator.TemperatureAtElevation(1000f, climate), 1e-3f);
        }

        [Test]
        public void TemperatureAtElevation_KeepsCoolingAsTheGroundRises()
        {
            var climate = ClimateSettings.Default;

            float previous = TemperatureGenerator.TemperatureAtElevation(0f, climate);
            for (int meters = 10; meters <= 2000; meters += 10)
            {
                float temperature = TemperatureGenerator.TemperatureAtElevation(meters, climate);
                Assert.Less(temperature, previous, $"at {meters} m");
                previous = temperature;
            }
        }

        [Test]
        public void Generate_OutOfRangeSettings_GiveTheSameMapAsTheirValidatedForm()
        {
            var map = SlopedMap(24, 10);
            var wild = ClimateSettings.Default;
            wild.SeaLevelTemperature = 500f;

            var fromWild = TemperatureGenerator.Generate(map, 0f, wild, Scale).Temperature;
            var fromValidated = TemperatureGenerator.Generate(map, 0f, wild.Validated(), Scale).Temperature;

            CollectionAssert.AreEqual(fromValidated.Data, fromWild.Data);
        }

        [Test]
        public void Generate_ASiteAKilometreUpIsAboutSixAndAHalfDegreesColder()
        {
            var map = SlopedMap(8, 10);

            var lowland = TemperatureGenerator.Generate(map, 0f, ClimateSettings.Default, Scale).Temperature;
            var upland = TemperatureGenerator.Generate(map, 1000f, ClimateSettings.Default, Scale).Temperature;

            for (int i = 0; i < lowland.Data.Length; i++) Assert.AreEqual(lowland.Data[i] - 6.5f, upland.Data[i], 1e-3f);
        }
    }
}
