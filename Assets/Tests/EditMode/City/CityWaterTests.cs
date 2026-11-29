using System;
using NUnit.Framework;
using Polis.Sim.Grids;
using Polis.Sim.Hydrology;

namespace Polis.Sim.City.Tests
{
    public class CityWaterTests
    {
        private static CityMapState MapWithRiver(float inflow)
        {
            var settings = CityMapSettings.Default;
            settings.Elevation.UseSeed = true;
            settings.Elevation.Seed = 8;
            settings.MajorRiver.Inflow = inflow;
            return CityMapGenerator.Generate(new MapSize(40, 40), new SimRng(1), settings);
        }

        [Test]
        public void New_TheMajorRiverRunsAtItsDepthFromTheStart()
        {
            var map = MapWithRiver(20f);

            var depth = new CityWater(map).Depth();

            // Wherever the generated discharge is the river's, the water is as deep as a river of that discharge.
            int riverVertices = 0;
            for (int i = 0; i < depth.Data.Length; i++)
            {
                if (map.Discharge.Data[i] < 20f) continue;
                riverVertices++;
                Assert.GreaterOrEqual(depth.Data[i], StreamChannel.DepthAt(20f) - 1e-4f);
            }
            Assert.Greater(riverVertices, 40);
        }

        [Test]
        public void SurfaceHeight_IsTheGroundPlusTheDepth_InHeightSteps()
        {
            var map = MapWithRiver(20f);
            var water = new CityWater(map);

            var depth = water.Depth();
            var surface = water.SurfaceHeight();

            for (int i = 0; i < surface.Data.Length; i++)
            {
                Assert.GreaterOrEqual(depth.Data[i], 0f);
                Assert.AreEqual(map.Heights.Data[i] + depth.Data[i] / CityScale.MetersPerHeightStep, surface.Data[i], 1e-5f);
            }
        }

        [Test]
        public void Tick_FromTheSettledStart_ChangesLittle()
        {
            var map = MapWithRiver(20f);
            var water = new CityWater(map);
            var before = water.Depth();

            for (int tick = 0; tick < 24; tick++) water.Tick();

            var after = water.Depth();
            for (int i = 0; i < after.Data.Length; i++)
                Assert.AreEqual(before.Data[i], after.Data[i], 0.01f, $"at vertex {i}");
        }

        [Test]
        public void Constructor_RejectsNoMap()
        {
            Assert.Throws<ArgumentNullException>(() => new CityWater(null));
        }
    }
}
