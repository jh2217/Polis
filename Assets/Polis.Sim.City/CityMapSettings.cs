using System;
using Polis.Sim.Climate;
using Polis.Sim.Hydrology;
using Polis.Sim.Terrain;

namespace Polis.Sim.City
{
    /// <summary>
    /// Inputs to CityMapGenerator: the terrain's shape, and what the world map tells the city map about its site (how
    /// high it lies, its climate, and the major river crossing it). Validated brings every value into its valid range.
    /// </summary>
    [Serializable]
    public struct CityMapSettings
    {
        /// <summary>The lowest SiteElevation allowed, in metres: the shore of the Dead Sea, the lowest dry land.</summary>
        public const float MinSiteElevation = -430f;
        /// <summary>The highest SiteElevation allowed, in metres: about the highest that people have lived all year.</summary>
        public const float MaxSiteElevation = 5000f;

        /// <summary>The shape of the terrain.</summary>
        public ElevationSettings Elevation;
        /// <summary>
        /// How high above sea level the map's lowest ground lies, in metres: near 0 for a coastal plain, a kilometre or
        /// more for a mountain valley. Higher sites are colder.
        /// </summary>
        public float SiteElevation;
        /// <summary>The region's climate.</summary>
        public ClimateSettings Climate;
        /// <summary>The major river crossing the map; none if its inflow is 0.</summary>
        public MajorRiverSettings MajorRiver;

        /// <summary>Every part's defaults, on a site at sea level.</summary>
        public static CityMapSettings Default => new CityMapSettings
        {
            Elevation = ElevationSettings.Default,
            SiteElevation = 0f,
            Climate = ClimateSettings.Default,
            MajorRiver = MajorRiverSettings.Default,
        };

        /// <summary>A copy with every part's settings brought into their valid ranges; Generate does this itself.</summary>
        public CityMapSettings Validated()
        {
            var s = this;
            s.Elevation = s.Elevation.Validated();
            s.SiteElevation = Math.Clamp(s.SiteElevation, MinSiteElevation, MaxSiteElevation);
            s.Climate = s.Climate.Validated();
            s.MajorRiver = s.MajorRiver.Validated();
            return s;
        }
    }
}
