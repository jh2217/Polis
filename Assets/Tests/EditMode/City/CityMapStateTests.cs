using System;
using System.Collections.Generic;
using NUnit.Framework;
using Polis.Sim.Grids;
using Polis.Sim.Hydrology;

namespace Polis.Sim.City.Tests
{
    public class CityMapStateTests
    {
        private static CityMapState StateOf(HeightMap heights) =>
            new CityMapState(heights, new HeightMap(heights.Size), new FloatMap(heights.Size), new FloatMap(heights.Size), new FlowDirections(heights.Size), new List<(int x, int y)>(), CardinalDirection.West, new FloatMap(heights.Size), new FloatMap(heights.Size), new FloatMap(heights.Size), new FloatMap(heights.Size), new FloatMap(heights.Size), new FloatMap(heights.Size), new FloatMap(heights.Size), new FloatMap(heights.Size));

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
            var localDischarge = new FloatMap(2, 2);
            var flow = new FlowDirections(new MapSize(2, 2));
            var riverCourse = new List<(int x, int y)> { (0, 1), (1, 1) };
            var streamWidth = new FloatMap(2, 2);
            var flatness = new FloatMap(2, 2);
            var rockHardness = new FloatMap(2, 2);
            var temperature = new FloatMap(2, 2);
            var temperatureIndex = new FloatMap(2, 2);
            var precipitation = new FloatMap(2, 2);
            var precipitationIndex = new FloatMap(2, 2);
            var surfaceHumidity = new FloatMap(2, 2);

            var state = new CityMapState(heights, filledHeights, discharge, localDischarge, flow, riverCourse, CardinalDirection.South, streamWidth, flatness, rockHardness, temperature, temperatureIndex, precipitation, precipitationIndex, surfaceHumidity);

            Assert.AreSame(heights, state.Heights);
            Assert.AreSame(filledHeights, state.FilledHeights);
            Assert.AreSame(discharge, state.Discharge);
            Assert.AreSame(localDischarge, state.LocalDischarge);
            Assert.AreSame(flow, state.Flow);
            Assert.AreSame(riverCourse, state.RiverCourse);
            Assert.AreEqual(CardinalDirection.South, state.RiverEntrySide);
            Assert.AreSame(streamWidth, state.StreamWidth);
            Assert.AreSame(flatness, state.Flatness);
            Assert.AreSame(rockHardness, state.RockHardness);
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
            var d = new FlowDirections(new MapSize(2, 2));
            var e = new List<(int x, int y)>();

            Assert.Throws<ArgumentNullException>(() => new CityMapState(null, h, f, f, d, e, CardinalDirection.West, f, f, f, f, f, f, f, f));
            Assert.Throws<ArgumentNullException>(() => new CityMapState(h, null, f, f, d, e, CardinalDirection.West, f, f, f, f, f, f, f, f));
            Assert.Throws<ArgumentNullException>(() => new CityMapState(h, h, null, f, d, e, CardinalDirection.West, f, f, f, f, f, f, f, f));
            Assert.Throws<ArgumentNullException>(() => new CityMapState(h, h, f, null, d, e, CardinalDirection.West, f, f, f, f, f, f, f, f));
            Assert.Throws<ArgumentNullException>(() => new CityMapState(h, h, f, f, null, e, CardinalDirection.West, f, f, f, f, f, f, f, f));
            Assert.Throws<ArgumentNullException>(() => new CityMapState(h, h, f, f, d, null, CardinalDirection.West, f, f, f, f, f, f, f, f));
            Assert.Throws<ArgumentNullException>(() => new CityMapState(h, h, f, f, d, e, CardinalDirection.West, null, f, f, f, f, f, f, f));
            Assert.Throws<ArgumentNullException>(() => new CityMapState(h, h, f, f, d, e, CardinalDirection.West, f, null, f, f, f, f, f, f));
            Assert.Throws<ArgumentNullException>(() => new CityMapState(h, h, f, f, d, e, CardinalDirection.West, f, f, null, f, f, f, f, f));
            Assert.Throws<ArgumentNullException>(() => new CityMapState(h, h, f, f, d, e, CardinalDirection.West, f, f, f, null, f, f, f, f));
            Assert.Throws<ArgumentNullException>(() => new CityMapState(h, h, f, f, d, e, CardinalDirection.West, f, f, f, f, null, f, f, f));
            Assert.Throws<ArgumentNullException>(() => new CityMapState(h, h, f, f, d, e, CardinalDirection.West, f, f, f, f, f, null, f, f));
            Assert.Throws<ArgumentNullException>(() => new CityMapState(h, h, f, f, d, e, CardinalDirection.West, f, f, f, f, f, f, null, f));
            Assert.Throws<ArgumentNullException>(() => new CityMapState(h, h, f, f, d, e, CardinalDirection.West, f, f, f, f, f, f, f, null));
        }
    }
}
