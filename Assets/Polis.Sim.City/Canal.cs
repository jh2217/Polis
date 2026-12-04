using System;
using System.Collections.Generic;
using System.Linq;
using Polis.Sim.Grids;
using Polis.Sim.Hydrology;
using Polis.Sim.Water;

namespace Polis.Sim.City
{
    /// <summary>Why a canal cannot be built where asked, or None if it can.</summary>
    internal enum CanalProblem
    {
        /// <summary>Nothing is wrong.</summary>
        None,

        /// <summary>A point of the path lies outside the map.</summary>
        OutsideMap,

        /// <summary>The path has fewer than two points.</summary>
        TooShort,

        /// <summary>A step of the path is not along one tile side, or the path meets itself.</summary>
        NotConnected,

        /// <summary>A drop is at the intake or off the path, or is not downward by at least a step.</summary>
        BadDrop,

        /// <summary>The ground somewhere stands more than Canal.MaxCut above the bed.</summary>
        CutTooDeep,

        /// <summary>The path meets a dam.</summary>
        CrossesDam,

        /// <summary>The path meets another canal.</summary>
        CrossesCanal,

        /// <summary>The path meets the major river between its first and last points.</summary>
        CrossesMajorRiver,

        /// <summary>A lake stands across the path before its end.</summary>
        PassesThroughLake,

        /// <summary>A step of the path follows a stream's own course.</summary>
        FollowsStream,

        /// <summary>The water would come back to the canal's own intake.</summary>
        FlowsBackToIntake,
    }

    /// <summary>
    /// A canal the player built: a walled channel along a path, taking up to MaxDischarge from the stream, river or lake at its
    /// first point and letting it out at its last (CityWater.AddCanal). Its bed starts at the ground of the first point,
    /// holds its level, drops where the player asked, and never climbs. Ground above the bed is cut; where the bed is
    /// above the ground it is a raised section, which leaves the ground as it is.
    /// </summary>
    internal sealed class Canal
    {
        /// <summary>The deepest a canal may be cut below the ground, in height steps: 6 m, a stylistic limit.</summary>
        public const int MaxCut = 3;

        /// <summary>The highest a raised bed may stand above the ground, in height steps: 6 m, a stylistic limit. Where the ground falls further, the bed steps down.</summary>
        public const int MaxRaise = 3;

        /// <summary>The vertices from the intake to the end, each a tile side from the last.</summary>
        public IReadOnlyList<(int x, int y)> Path => Channel.Route;

        /// <summary>The drops asked for: at the path's point of that index, the bed steps down by that many height steps.</summary>
        public IReadOnlyList<(int point, int steps)> Drops { get; }

        /// <summary>The bed at every point of Path, in height steps; fixed when the canal is built.</summary>
        public IReadOnlyList<int> Beds => Channel.Beds;

        /// <summary>The most water the canal takes, in m3/s, a mean over the tick; 0 when shut. Takes effect from the next tick.</summary>
        /// <exception cref="ArgumentOutOfRangeException">Set below 0, infinite or not a number.</exception>
        public float MaxDischarge
        {
            get => Channel.MaxDischarge;
            set => Channel.MaxDischarge = value;
        }

        /// <summary>The channel the surface water carries the canal's water by.</summary>
        internal Channel Channel { get; }

        internal Canal(IReadOnlyList<(int x, int y)> path, IReadOnlyList<(int point, int steps)> drops, IReadOnlyList<int> beds, float maxDischarge)
        {
            Drops = drops?.ToArray() ?? new (int point, int steps)[0];
            Channel = new Channel(path.ToArray(), beds, maxDischarge);
        }

        /// <summary>
        /// The bed a canal along path would have at each of its points, in height steps: the ground of the first point,
        /// held level, less each drop from its point on, and stepping down wherever it would otherwise stand more than
        /// MaxRaise above the ground.
        /// </summary>
        /// <param name="ground">The ground the canal would be built on, in height steps; every point of path lies on it.</param>
        /// <param name="drops">The drops asked for; none if null.</param>
        public static int[] BedsFor(HeightMap ground, IReadOnlyList<(int x, int y)> path, IReadOnlyList<(int point, int steps)> drops = null)
        {
            var beds = new int[path.Count];
            int bed = ground[path[0].x, path[0].y];
            for (int i = 0; i < path.Count; i++)
            {
                if (drops != null)
                    foreach (var (point, steps) in drops)
                        if (point == i) bed -= steps;
                bed = Math.Min(bed, ground[path[i].x, path[i].y] + MaxRaise);
                beds[i] = bed;
            }
            return beds;
        }

        /// <summary>Whether a canal along path with the given drops can be built, and if not, the first reason why.</summary>
        /// <param name="ground">The ground the water drains over (no canals cut into it), in height steps.</param>
        /// <param name="drops">The drops asked for; none if null.</param>
        /// <param name="network">The surface water on that ground, with the map's gates and canals.</param>
        /// <param name="flow">The static flow directions on that ground.</param>
        /// <param name="discharge">The static discharge on that ground, in m3/s: where streams run.</param>
        /// <param name="riverCourse">The major river's vertices; empty without one.</param>
        public static CanalProblem Check(HeightMap ground, IReadOnlyList<(int x, int y)> path, IReadOnlyList<(int point, int steps)> drops,
            SurfaceWater network, FlowDirections flow, FloatMap discharge, IReadOnlyList<(int x, int y)> riverCourse,
            IReadOnlyList<Dam> dams, IReadOnlyList<Canal> canals)
        {
            if (path.Any(v => !ground.InBounds(v.x, v.y))) return CanalProblem.OutsideMap;
            if (path.Count < 2) return CanalProblem.TooShort;
            for (int i = 1; i < path.Count; i++)
                if (Math.Abs(path[i].x - path[i - 1].x) + Math.Abs(path[i].y - path[i - 1].y) != 1) return CanalProblem.NotConnected;
            var points = new HashSet<(int x, int y)>(path);
            if (points.Count != path.Count) return CanalProblem.NotConnected;
            if (drops != null && drops.Any(d => d.point < 1 || d.point >= path.Count || d.steps < 1)) return CanalProblem.BadDrop;

            var beds = BedsFor(ground, path, drops);
            for (int i = 0; i < path.Count; i++)
                if (ground[path[i].x, path[i].y] - beds[i] > MaxCut) return CanalProblem.CutTooDeep;
            if (dams.Any(d => d.Vertices.Any(points.Contains))) return CanalProblem.CrossesDam;
            if (canals.Any(c => c.Path.Any(points.Contains))) return CanalProblem.CrossesCanal;
            var river = new HashSet<(int x, int y)>(riverCourse);
            for (int i = 1; i < path.Count - 1; i++)
                if (river.Contains(path[i])) return CanalProblem.CrossesMajorRiver;

            // Beds below 0 only come with cuts too deep, refused above, so the channel can be made.
            var channel = new Channel(path, beds, 0f);
            if (channel.DeliveryIndex(network.Bodies) < path.Count - 1) return CanalProblem.PassesThroughLake;
            for (int i = 1; i < path.Count; i++)
                if (Follows(path[i - 1], path[i], flow, discharge) || Follows(path[i], path[i - 1], flow, discharge))
                    return CanalProblem.FollowsStream;
            return network.WouldCircle(channel) ? CanalProblem.FlowsBackToIntake : CanalProblem.None;
        }

        /// <summary>Cuts the canal's bed into the ground, changing it in place: lowers each vertex of its path that stands above the bed to it.</summary>
        public void CutInto(HeightMap ground)
        {
            for (int i = 0; i < Path.Count; i++)
            {
                var (x, y) = Path[i];
                ground[x, y] = Math.Min(ground[x, y], Beds[i]);
            }
        }

        // Whether a stream runs from `from` straight to `to`.
        private static bool Follows((int x, int y) from, (int x, int y) to, FlowDirections flow, FloatMap discharge) =>
            discharge[from.x, from.y] >= StreamChannel.MinDischarge && flow.Downstream(from.x, from.y) == to;
    }
}
