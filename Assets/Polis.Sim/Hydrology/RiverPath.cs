using System;
using System.Collections.Generic;
using Polis.Sim.Grids;

namespace Polis.Sim.Hydrology
{
    /// <summary>
    /// The course of a major river across the map: its valley line (see ValleyLine) with the confinement along it,
    /// the smooth centreline that meanders across the valley line (see Meanders), and the chain of vertices along the
    /// centreline, each a straight step (east, north, west or south) from the last, that the water follows. The chain
    /// touches the map's edge only where the river enters and leaves. All coordinates are vertex coordinates.
    /// </summary>
    internal sealed class RiverPath
    {
        /// <summary>How far from the edge, in tiles, the river stays between where it enters and leaves.</summary>
        public const int EdgeMargin = 2;

        /// <summary>The smooth course of the river, from where it enters to where it leaves.</summary>
        public IReadOnlyList<(float x, float y)> Centreline { get; }

        /// <summary>The vertices the river's water runs through, from entry to exit, each a straight step from the last, none twice.</summary>
        public IReadOnlyList<(int x, int y)> Vertices { get; }

        /// <summary>The vertex where the river enters the map, on the edge.</summary>
        public (int x, int y) Entry => Vertices[0];

        /// <summary>The vertex where the river leaves the map, on the edge.</summary>
        public (int x, int y) Exit => Vertices[Vertices.Count - 1];

        /// <summary>The line down the middle of the river's valley, from entry to exit: the course without its meanders.</summary>
        public IReadOnlyList<(float x, float y)> Valley { get; }

        /// <summary>
        /// How confined the valley is at each point of the valley line, from 0 where it crosses open lowland to 1 where
        /// it cuts through high ground. A confined valley has a narrow floodplain and a river that barely meanders.
        /// </summary>
        public IReadOnlyList<float> Confinement { get; }

        /// <summary>The farthest the centreline swings to either side of the valley line where the valley is open, in metres.</summary>
        public float MeanderSwing { get; }

        /// <param name="centreline">The river's course, at least one point.</param>
        /// <param name="valley">The middle of its valley, from entry to exit; the centreline itself if null.</param>
        /// <param name="meanderSwing">The farthest the centreline lies from the valley line where the valley is open, in metres.</param>
        /// <param name="confinement">The confinement at each valley point; open everywhere if null.</param>
        public RiverPath(IReadOnlyList<(float x, float y)> centreline, IReadOnlyList<(float x, float y)> valley = null,
            float meanderSwing = 0f, IReadOnlyList<float> confinement = null)
        {
            if (centreline == null || centreline.Count == 0) throw new ArgumentException("A river needs at least one point.", nameof(centreline));
            if (valley != null && valley.Count == 0) throw new ArgumentException("A valley needs at least one point.", nameof(valley));
            Centreline = centreline;
            Vertices = ChainAlong(centreline);
            Valley = valley ?? centreline;
            if (confinement != null && confinement.Count != Valley.Count)
                throw new ArgumentException("Confinement needs one value per valley point.", nameof(confinement));
            Confinement = confinement ?? new float[Valley.Count];
            MeanderSwing = Math.Max(0f, meanderSwing);
        }

        /// <summary>
        /// The smallest map, in tiles each way, that a river can cross: room for the straight run in from each edge. Says
        /// nothing about whether a wide river leaves land beside it.
        /// </summary>
        public static readonly MapSize MinMapSize = new MapSize(2 * EdgeMargin, 2 * EdgeMargin);

        /// <summary>
        /// A course along the valley line from the lowest ground in the middle of entrySide to the lowest in the middle
        /// of exitSide, meandering as chosen by seed.
        /// </summary>
        /// <param name="elevation">Elevation at every vertex in metres; the map must be at least MinMapSize.</param>
        /// <param name="hardness">How hard the ground is at every vertex, from 0 (soft) to 1 (hard); the same size as elevation.</param>
        /// <param name="channelWidth">The river's width in metres, which sets how widely it meanders.</param>
        public static RiverPath Generate(FloatMap elevation, FloatMap hardness, CardinalDirection entrySide, CardinalDirection exitSide, float channelWidth, ulong seed, GridScale scale)
        {
            var valley = ValleyLine.Generate(elevation, hardness, entrySide, exitSide, scale);
            var centreline = Meanders.Course(valley.Points, valley.Confinement, channelWidth, seed, scale, elevation.Size);
            return new RiverPath(centreline, valley.Points, Meanders.Swing(channelWidth, scale), valley.Confinement);
        }

        // The vertices nearest the centreline, joined by straight steps. Where the chain comes back to a vertex it
        // already passed, the loop in between is cut out, as a river cuts off a meander.
        private static List<(int x, int y)> ChainAlong(IReadOnlyList<(float x, float y)> centreline)
        {
            var chain = new List<(int x, int y)>();
            var position = new Dictionary<(int x, int y), int>();

            void Visit((int x, int y) vertex)
            {
                if (position.TryGetValue(vertex, out int earlier))
                {
                    for (int k = earlier + 1; k < chain.Count; k++) position.Remove(chain[k]);
                    chain.RemoveRange(earlier + 1, chain.Count - earlier - 1);
                    return;
                }
                position[vertex] = chain.Count;
                chain.Add(vertex);
            }

            var at = Nearest(centreline[0]);
            Visit(at);
            for (int i = 1; i < centreline.Count; i++)
            {
                var target = Nearest(centreline[i]);
                while (at != target)
                {
                    int dx = target.x - at.x;
                    int dy = target.y - at.y;
                    at = Math.Abs(dx) >= Math.Abs(dy) ? (at.x + Math.Sign(dx), at.y) : (at.x, at.y + Math.Sign(dy));
                    Visit(at);
                }
            }
            return chain;
        }

        private static (int x, int y) Nearest((float x, float y) point) => ((int)Math.Round(point.x), (int)Math.Round(point.y));
    }
}
