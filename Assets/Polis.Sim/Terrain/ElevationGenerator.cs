using System;
using Polis.Sim.Grids;

namespace Polis.Sim.Terrain
{
    /// <summary>
    /// Builds the base terrain's elevation in metres from fBm noise plus a redistribution curve, with a low-frequency
    /// flatness field that removes fine detail to make plains. Elevation stays continuous so later steps (carving,
    /// erosion) can move ground by less than a height step; HeightSteps rounds it once at the end.
    /// </summary>
    internal static class ElevationGenerator
    {
        // Keeps the flatness field independent of the elevation noise while sharing the same seed.
        private const ulong FlatnessSeedSalt = 0xA24BAED4963EE407UL;

        /// <summary>What Generate produces.</summary>
        public readonly struct Result
        {
            /// <summary>Elevation at every vertex in metres above sea level, from the lowest elevation given up to it plus Relief.</summary>
            public readonly FloatMap Elevation;
            /// <summary>The flatness field in [0, 1] at every vertex, before FlatnessStrength is applied.</summary>
            public readonly FloatMap Flatness;
            /// <summary>The seed the map was generated from: ElevationSettings.Seed, or the one drawn from the RNG. Other generators can share it.</summary>
            public readonly ulong Seed;

            public Result(FloatMap elevation, FloatMap flatness, ulong seed)
            {
                Elevation = elevation;
                Flatness = flatness;
                Seed = seed;
            }
        }

        /// <param name="size">Map size in tiles; values are generated for every vertex, so (X + 1) by (Y + 1) of them.</param>
        /// <param name="scale">The real size of a tile and a height step, which turns the settings' metres into tiles.</param>
        /// <param name="lowestElevation">The elevation of the lowest possible ground, in metres above sea level.</param>
        public static Result Generate(MapSize size, SimRng rng, ElevationSettings settings, float lowestElevation, GridScale scale)
        {
            settings = settings.Validated();
            ulong seed = settings.UseSeed ? settings.Seed : rng.NextULong();
            var elevationNoise = new Noise(seed);
            var flatnessNoise = new Noise(seed ^ FlatnessSeedSalt);
            var map = new FloatMap(size);
            var flatnessMap = new FloatMap(size);
            // Noise cycles per vertex: vertices are a tile apart, so a feature of the given size spans size / MetersPerTile of them.
            float elevationFrequency = scale.MetersPerTile / settings.HillSpacing;
            float flatnessFrequency = scale.MetersPerTile / settings.PlainSize;
            // At least one height step, so that some ground rises above the rest once rounded to steps.
            float relief = Math.Max(settings.Relief, scale.MetersPerHeightStep);

            for (int y = 0; y < map.VertexSize.Y; y++)
            for (int x = 0; x < map.VertexSize.X; x++)
            {
                float flatness = flatnessNoise.Value(x * flatnessFrequency, y * flatnessFrequency);
                flatnessMap[x, y] = flatness;
                float detailScale = 1f - settings.FlatnessStrength * flatness;
                float n = elevationNoise.Fbm(x * elevationFrequency, y * elevationFrequency, settings.Octaves,
                    settings.Lacunarity, settings.Persistence, settings.FlatnessFromOctave, detailScale);
                float smooth = (float)Math.Pow(n, settings.Redistribution);
                map[x, y] = lowestElevation + smooth * relief;
            }
            return new Result(map, flatnessMap, seed);
        }
    }
}
