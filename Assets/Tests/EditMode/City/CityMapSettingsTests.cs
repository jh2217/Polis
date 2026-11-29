using NUnit.Framework;
using Polis.Sim.Terrain;
using Polis.Sim.Climate;
using Polis.Sim.Hydrology;

namespace Polis.Sim.City.Tests
{
    public class CityMapSettingsTests
    {
        [Test]
        public void Default_CombinesThePartsDefaults()
        {
            var d = CityMapSettings.Default;

            Assert.AreEqual(ElevationSettings.Default.Relief, d.Elevation.Relief);
            Assert.AreEqual(0f, d.SiteElevation);
            Assert.AreEqual(ClimateSettings.Default.SeaLevelTemperature, d.Climate.SeaLevelTemperature);
            Assert.AreEqual(ClimateSettings.Default.AnnualPrecipitation, d.Climate.AnnualPrecipitation);
            Assert.AreEqual(MajorRiverSettings.Default.Inflow, d.MajorRiver.Inflow);
            Assert.AreEqual(MajorRiverSettings.Default.EntrySide, d.MajorRiver.EntrySide);
            Assert.AreEqual(MajorRiverSettings.Default.ExitSide, d.MajorRiver.ExitSide);
        }

        [Test]
        public void Validated_ValidatesEveryPartsSettings()
        {
            var s = CityMapSettings.Default;
            s.Elevation.HillSpacing = -5f;
            s.Climate.AirHumidity = 5f;
            s.MajorRiver.Inflow = -5f;

            var v = s.Validated();

            Assert.AreEqual(ElevationSettings.MinFeatureSize, v.Elevation.HillSpacing);
            Assert.AreEqual(1f, v.Climate.AirHumidity);
            Assert.AreEqual(0f, v.MajorRiver.Inflow);
        }

        [TestCase(-1000f, CityMapSettings.MinSiteElevation)]
        [TestCase(9000f, CityMapSettings.MaxSiteElevation)]
        [TestCase(1500f, 1500f)]
        public void Validated_KeepsTheSiteBetweenTheLowestDryLandAndWherePeopleLive(float site, float expected)
        {
            var s = CityMapSettings.Default;
            s.SiteElevation = site;

            Assert.AreEqual(expected, s.Validated().SiteElevation);
        }
    }
}
