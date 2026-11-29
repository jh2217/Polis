using System;
using System.Collections.Generic;
using Polis.Sim.Grids;

namespace Polis.Sim.Hydrology
{
    /// <summary>
    /// The line down the middle of a major river's valley: from the lowest ground in the middle of the edge the river
    /// enters by to the lowest in the middle of the edge it leaves by, along the low ground in between, bending in
    /// curves around hills and, where the ground is level, around ground that is harder to cut, as chosen by a seed. Along it, each point records how confined the valley is there, from open lowland to a cut
    /// through high ground. All coordinates are vertex coordinates.
    /// </summary>
    internal sealed class ValleyLine
    {
        /// <summary>The valley follows the lie of the land, not every bump: the ground it reads is smoothed over this radius, in metres.</summary>
        public const float GroundSmoothing = 50f;

        // Spacing of the line's points, in tiles.
        private const float PointSpacing = 0.5f;
        // How far along its edge, as a share of the edge's length, the river may enter or leave: away from the corners.
        private const float LeastEdgePosition = 0.25f;
        private const float MostEdgePosition = 0.75f;
        // How strongly the valley avoids high ground: each metre of height above the lowest ground makes a step this
        // much more costly, as a share of its length, so 0.2 doubles the cost of a step 5 m up.
        private const float CostPerMetreUp = 0.2f;
        // How hard the ground is to cut varies from place to place, as rock does, so the valley bends even across level
        // ground: the cost of a step across level ground is scaled by up to this share either way, in patches about
        // CuttingVariationSize metres across, while climbing costs the same everywhere. Stylistic choices: enough that a
        // valley across level ground strays by 5 to 25% of a 1.28 km map, without sending it over hills.
        private const float CuttingVariation = 0.8f;
        private const float CuttingVariationSize = 200f;
        // Keeps the valley's bends independent of the terrain noise and the meanders while sharing the map's seed.
        private const ulong SeedSalt = 0x2545F4914F6CDD1DUL;
        // Smoothing of the route, in passes over a window of points to either side: takes out the grid's zigzags so the
        // valley bends in curves.
        private const int SmoothingPasses = 3;
        private const int SmoothingRadius = 4;
        // Height of the ground above the lowest along the valley at which the valley is fully confined, in metres.
        private const float ConfinedRelief = 20f;

        /// <summary>The line's points from entry to exit, PointSpacing apart.</summary>
        public IReadOnlyList<(float x, float y)> Points { get; }

        /// <summary>
        /// How confined the valley is at each point, from 0 where it crosses open lowland to 1 where it cuts through
        /// high ground.
        /// </summary>
        public IReadOnlyList<float> Confinement { get; }

        private ValleyLine(IReadOnlyList<(float x, float y)> points, IReadOnlyList<float> confinement)
        {
            Points = points;
            Confinement = confinement;
        }

        /// <summary>
        /// The valley line from the middle of entrySide to the middle of exitSide. It runs straight in from each edge
        /// for RiverPath.EdgeMargin tiles and keeps that far from the edges in between.
        /// </summary>
        /// <param name="elevation">Elevation at every vertex in metres; the map must be at least RiverPath.MinMapSize.</param>
        public static ValleyLine Generate(FloatMap elevation, CardinalDirection entrySide, CardinalDirection exitSide, ulong seed, GridScale scale)
        {
            int margin = RiverPath.EdgeMargin;
            var least = RiverPath.MinMapSize;
            if (!elevation.Size.AtLeast(least))
                throw new ArgumentException($"A river needs a map of at least {least.X} by {least.Y} tiles.", nameof(elevation));

            var ground = elevation.Blurred(Math.Max(1, (int)Math.Round(GroundSmoothing / scale.MetersPerTile)));
            var entry = LowestOn(entrySide, ground);
            var exit = LowestOn(exitSide, ground);

            // Straight in from each edge first, so the river leaves the edge at once and meets it only at its ends.
            var (inX, inY) = entrySide.Opposite().Step();
            var (outX, outY) = exitSide.Opposite().Step();
            var start = (x: entry.x + margin * inX, y: entry.y + margin * inY);
            var end = (x: exit.x + margin * outX, y: exit.y + margin * outY);

            var route = new List<(float x, float y)> { entry };
            foreach (var (x, y) in CheapestRoute(ground, start, end, new Noise(new SimRng(seed ^ SeedSalt).NextULong()), scale)) route.Add((x, y));
            route.Add(exit);
            var points = Polyline.Resampled(Polyline.Smoothed(route, SmoothingPasses, SmoothingRadius, held: 2), PointSpacing);

            float lowest = float.MaxValue;
            foreach (var (x, y) in points) lowest = Math.Min(lowest, ground.Sample(x, y));
            var confinement = new float[points.Count];
            for (int i = 0; i < points.Count; i++)
                confinement[i] = Math.Clamp((ground.Sample(points[i].x, points[i].y) - lowest) / ConfinedRelief, 0f, 1f);
            return new ValleyLine(points, confinement);
        }

        // The vertex with the lowest ground in the middle of the given edge; the first such vertex where several tie.
        private static (int x, int y) LowestOn(CardinalDirection side, FloatMap ground)
        {
            var size = ground.Size;
            int length = side == CardinalDirection.West || side == CardinalDirection.East ? size.Y : size.X;
            int first = (int)Math.Ceiling(LeastEdgePosition * length);
            int last = Math.Max(first, (int)Math.Floor(MostEdgePosition * length));
            (int x, int y) best = default;
            float bestHeight = float.MaxValue;
            for (int k = first; k <= last; k++)
            {
                (int x, int y) v;
                switch (side)
                {
                    case CardinalDirection.West: v = (0, k); break;
                    case CardinalDirection.East: v = (size.X, k); break;
                    case CardinalDirection.South: v = (k, 0); break;
                    default: v = (k, size.Y); break;
                }
                if (ground[v.x, v.y] < bestHeight)
                {
                    bestHeight = ground[v.x, v.y];
                    best = v;
                }
            }
            return best;
        }

        // The cheapest route from start to end that keeps EdgeMargin away from the map's edge, where a step costs more
        // the higher above the lowest ground it lands and the harder the ground there is to cut.
        private static List<(int x, int y)> CheapestRoute(FloatMap ground, (int x, int y) start, (int x, int y) end, Noise hardnessNoise, GridScale scale)
        {
            int margin = RiverPath.EdgeMargin;
            var size = ground.VertexSize;
            float lowest = float.MaxValue;
            foreach (float h in ground.Data) lowest = Math.Min(lowest, h);

            float CostPerTile((int x, int y) from, (int x, int y) to)
            {
                bool awayFromEdge = to.x >= margin && to.y >= margin && to.x <= size.X - 1 - margin && to.y <= size.Y - 1 - margin;
                if (!awayFromEdge && to != end) return float.PositiveInfinity;
                float patches = scale.MetersPerTile / CuttingVariationSize;
                float hardness = 1f + CuttingVariation * (2f * hardnessNoise.Value(to.x * patches, to.y * patches) - 1f);
                // Hardness varies only what crossing level ground costs; climbing costs the same everywhere.
                return hardness + CostPerMetreUp * (ground[to.x, to.y] - lowest);
            }

            // Start and end both lie EdgeMargin in from the edge, and every vertex that far in is allowed, so a route
            // always exists.
            return GridPaths.Cheapest(size, start, end, CostPerTile);
        }
    }
}
