using System;
using System.Collections.Generic;
using Polis.Sim.Grids;

namespace Polis.Sim.Hydrology
{
    /// <summary>
    /// A river's meandering course along its valley line. Natural rivers meander with a wavelength of about 11
    /// channel widths, swinging up to about a quarter of it to each side (Leopold and Wolman, 1960), left and right in
    /// turn, so the course crosses its valley line about twice a wavelength. No two bends are alike: each is placed
    /// about half a wavelength after the last, give or take, swings out by its own amount, from barely at all to the
    /// full swing, and the course curves smoothly from one bend's apex to the next. The swing shrinks
    /// where the valley is confined, and fades in over a quarter of a wavelength from the straight runs in from the
    /// map's edges.
    /// All coordinates are vertex coordinates.
    /// </summary>
    internal static class Meanders
    {
        private const float WavelengthPerWidth = 11f;
        private const float SwingPerWavelength = 0.25f;
        // How far the meanders take to reach their full swing after the straight run in from an edge, in wavelengths:
        // long enough that the river leaves the edge straight, short enough that it meanders across most of the map.
        private const float FadeInWavelengths = 0.25f;
        // How much the distance between bends varies, as a share of half a wavelength either way: real rivers' bends
        // come 7 to 15 channel widths apart per full wavelength, about 11 typically.
        private const float BendSpacingJitter = 0.35f;
        // Keeps the river's course independent of the terrain noise while sharing the map's seed.
        private const ulong SeedSalt = 0x5851F42D4C957F2DUL;

        /// <summary>The farthest a river of the given width swings to either side of its valley line where the valley is open, in metres.</summary>
        public static float Swing(float channelWidth, GridScale scale) =>
            SwingPerWavelength * Wavelength(channelWidth, scale) * scale.MetersPerTile;

        /// <summary>
        /// One point for each point of the valley line, moved sideways by the meander: no farther than Swing where
        /// the valley is open, less where confined (by the share 1 - confinement², so a river still meanders in a
        /// moderately confined valley and only runs straight where it is fully confined), and not at all along the
        /// RiverPath.EdgeMargin tiles in from each end. Stays EdgeMargin away from the map's edges.
        /// </summary>
        /// <param name="confinement">The valley's confinement at each point of valley, from 0 (open) to 1 (confined).</param>
        /// <param name="size">The map's size in tiles.</param>
        public static List<(float x, float y)> Course(IReadOnlyList<(float x, float y)> valley, IReadOnlyList<float> confinement,
            float channelWidth, ulong seed, GridScale scale, MapSize size)
        {
            if (confinement.Count != valley.Count)
                throw new ArgumentException("Confinement needs one value per valley point.", nameof(confinement));

            int margin = RiverPath.EdgeMargin;
            float wavelength = Wavelength(channelWidth, scale);
            float swing = SwingPerWavelength * wavelength;
            // A river with no width has no meanders.
            if (wavelength <= 0f) return new List<(float x, float y)>(valley);
            var along = Polyline.DistancesAlong(valley);
            float length = along[valley.Count - 1];
            var (apexAt, apexSwing) = Bends(length, wavelength, new SimRng(seed ^ SeedSalt));
            int bend = 0;

            var course = new List<(float x, float y)>(valley.Count);
            for (int i = 0; i < valley.Count; i++)
            {
                var point = valley[i];
                float fromEnds = Math.Min(along[i], length - along[i]) - margin;
                if (fromEnds <= 0f)
                {
                    course.Add(point);
                    continue;
                }
                var before = valley[Math.Max(0, i - 1)];
                var after = valley[Math.Min(valley.Count - 1, i + 1)];
                float tx = after.x - before.x;
                float ty = after.y - before.y;
                float tangent = Polyline.Distance(before, after);
                if (tangent <= 0f)
                {
                    course.Add(point);
                    continue;
                }
                float fade = Math.Min(1f, fromEnds / (FadeInWavelengths * wavelength));
                // Between the apexes of the bends on either side, eased so the course runs parallel to the valley at each
                // apex and crosses it in between.
                while (apexAt[bend + 1] < along[i]) bend++;
                float t = (along[i] - apexAt[bend]) / (apexAt[bend + 1] - apexAt[bend]);
                float eased = (1f - (float)Math.Cos(Math.PI * t)) / 2f;
                float bendSwing = apexSwing[bend] + (apexSwing[bend + 1] - apexSwing[bend]) * eased;
                float sideways = swing * (1f - confinement[i] * confinement[i]) * fade * bendSwing;
                float x = point.x - ty / tangent * sideways;
                float y = point.y + tx / tangent * sideways;
                course.Add((Math.Clamp(x, margin, size.X - margin), Math.Clamp(y, margin, size.Y - margin)));
            }
            return course;
        }

        // Where along the valley each bend's apex lies, in tiles, and how far it swings, as a share of the full swing,
        // positive to the left and negative to the right in turn, from before the valley's start to past its end.
        private static (List<float> at, List<float> swing) Bends(float length, float wavelength, SimRng rng)
        {
            var at = new List<float>();
            var swing = new List<float>();
            float half = wavelength / 2f;
            float next = -half * rng.NextFloat();
            float side = rng.NextFloat() < 0.5f ? 1f : -1f;
            while (at.Count < 2 || at[at.Count - 2] <= length)
            {
                at.Add(next);
                // Any size up to the full swing, so some bends nearly vanish and the river runs almost straight for a while.
                swing.Add(side * rng.NextFloat());
                next += half * (1f + BendSpacingJitter * (2f * rng.NextFloat() - 1f));
                side = -side;
            }
            return (at, swing);
        }

        // The meander wavelength of a river of the given width, in tiles.
        private static float Wavelength(float channelWidth, GridScale scale) => WavelengthPerWidth * channelWidth / scale.MetersPerTile;
    }
}
