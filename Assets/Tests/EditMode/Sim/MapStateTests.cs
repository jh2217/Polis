using System;
using NUnit.Framework;
using Polis.Sim.Grids;

namespace Polis.Sim.Tests
{
    public class MapStateTests
    {
        private static MapState StateOf(HeightMap heights) =>
            new MapState(heights, new HeightMap(heights.Size), new FloatMap(heights.Size), new FloatMap(heights.Size),new FloatMap(heights.Size), new FloatMap(heights.Size), new FloatMap(heights.Size), new FloatMap(heights.Size), new FloatMap(heights.Size), new FloatMap(heights.Size));

        [Test]
        public void Size_IsTheHeightMapsSizeInTiles()
        {
            var state = StateOf(new HeightMap(4, 3));

            Assert.AreEqual(4, state.Size.X);
            Assert.AreEqual(3, state.Size.Y);
        }

        [Test]
        public void MaxHeight_IsTheHighestVertex()
        {
            var map = new HeightMap(2, 2);
            map[1, 2] = 7;
            map[0, 0] = 3;

            Assert.AreEqual(7, StateOf(map).MaxHeight);
        }

        [Test]
        public void MaxHeight_FlatZeroMap_IsZero()
        {
            Assert.AreEqual(0, StateOf(new HeightMap(2, 2)).MaxHeight);
        }

        [Test]
        public void Constructor_KeepsTheGivenMaps()
        {
            var heights = new HeightMap(2, 2);
            var filledHeights = new HeightMap(2, 2);
            var discharge = new FloatMap(2, 2);
            var riverWidth = new FloatMap(2, 2);
            var flatness = new FloatMap(2, 2);
            var temperature = new FloatMap(2, 2);
            var temperatureIndex = new FloatMap(2, 2);
            var precipitation = new FloatMap(2, 2);
            var precipitationIndex = new FloatMap(2, 2);
            var surfaceHumidity = new FloatMap(2, 2);

            var state = new MapState(heights, filledHeights, discharge, riverWidth, flatness, temperature, temperatureIndex, precipitation, precipitationIndex, surfaceHumidity);

            Assert.AreSame(heights, state.Heights);
            Assert.AreSame(filledHeights, state.FilledHeights);
            Assert.AreSame(discharge, state.Discharge);
            Assert.AreSame(riverWidth, state.RiverWidth);
            Assert.AreSame(flatness, state.Flatness);
            Assert.AreSame(temperature, state.Temperature);
            Assert.AreSame(temperatureIndex, state.TemperatureIndex);
            Assert.AreSame(precipitation, state.Precipitation);
            Assert.AreSame(precipitationIndex, state.PrecipitationIndex);
            Assert.AreSame(surfaceHumidity, state.SurfaceHumidity);
        }

        [Test]
        public void Constructor_NullMaps_Throw()
        {
            var h = new HeightMap(2, 2);
            var f = new FloatMap(2, 2);

            Assert.Throws<ArgumentNullException>(() => new MapState(null, h, f, f, f, f, f, f, f, f));
            Assert.Throws<ArgumentNullException>(() => new MapState(h, null, f, f, f, f, f, f, f, f));
            Assert.Throws<ArgumentNullException>(() => new MapState(h, h, null, f, f, f, f, f, f, f));
            Assert.Throws<ArgumentNullException>(() => new MapState(h, h, f, null, f, f, f, f, f, f));
            Assert.Throws<ArgumentNullException>(() => new MapState(h, h, f, f, null, f, f, f, f, f));
            Assert.Throws<ArgumentNullException>(() => new MapState(h, h, f, f, f, null, f, f, f, f));
            Assert.Throws<ArgumentNullException>(() => new MapState(h, h, f, f, f, f, null, f, f, f));
            Assert.Throws<ArgumentNullException>(() => new MapState(h, h, f, f, f, f, f, null, f, f));
            Assert.Throws<ArgumentNullException>(() => new MapState(h, h, f, f, f, f, f, f, null, f));
            Assert.Throws<ArgumentNullException>(() => new MapState(h, h, f, f, f, f, f, f, f, null));
        }
    }
}
