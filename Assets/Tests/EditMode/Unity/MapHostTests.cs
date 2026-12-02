using NUnit.Framework;
using Polis.Sim;
using Polis.Sim.City;
using Polis.Sim.Grids;
using UnityEngine;

namespace Polis.Unity.Tests
{
    public class MapHostTests
    {
        private GameObject _go;
        private MapHost _host;

        [SetUp]
        public void SetUp()
        {
            _go = new GameObject("MapHost");
            _host = _go.AddComponent<MapHost>();
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_go);

        private static CityMapState SmallMap(ulong seed = 1)
        {
            var settings = CityMapSettings.Default;
            settings.Elevation.UseSeed = true;
            settings.Elevation.Seed = 8;
            return CityMapGenerator.Generate(new MapSize(24, 24), new SimRng(seed), settings);
        }

        [Test]
        public void Set_GivesTheMapItsWater_BeforeMapReplacedIsRaised()
        {
            var map = SmallMap();
            CityWater seen = null;
            _host.MapReplaced += state => seen = _host.Water;

            _host.Set(map);

            Assert.IsNotNull(seen);
            Assert.AreSame(seen, _host.Water);
            Assert.AreSame(map, _host.Current);
            Assert.AreSame(map, _host.Water.Map);
        }

        [Test]
        public void Set_ANewMap_ReplacesTheWater()
        {
            _host.Set(SmallMap());
            var first = _host.Water;

            _host.Set(SmallMap(2));

            Assert.AreNotSame(first, _host.Water);
        }

        [Test]
        public void Advance_RaisesAdvancedWithTheSeasons_AndTimesTheTicks()
        {
            _host.Set(SmallMap());
            int seasons = 0;
            _host.Advanced += n => seasons += n;

            _host.Advance(3);

            Assert.AreEqual(3, seasons);
            Assert.GreaterOrEqual(_host.LastAdvanceMilliseconds, 0.0);
        }

        [Test]
        public void Advance_WithoutAMap_OrNoSeasons_DoesNothing()
        {
            int raised = 0;
            _host.Advanced += n => raised++;

            _host.Advance(2);
            _host.Set(SmallMap());
            _host.Advance(0);

            Assert.AreEqual(0, raised);
        }

        [Test]
        public void GroundChanged_IsRaisedWhenTheWatersGroundIsEdited_ButNotByAnOldMapsWater()
        {
            _host.Set(SmallMap());
            var old = _host.Water;
            _host.Set(SmallMap(2));
            int raised = 0;
            _host.GroundEdited += () => raised++;
            var column = new[] { (12, 0), (12, 1), (12, 2) };

            _host.Water.Raise(column, 5);
            Assert.AreEqual(1, raised);
            old.Raise(column, 5);

            Assert.AreEqual(1, raised, "the replaced map's water still reports to the host");
        }
    }
}
