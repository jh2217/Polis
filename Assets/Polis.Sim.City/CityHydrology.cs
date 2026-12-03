using System;
using System.Collections.Generic;
using Polis.Sim.Grids;
using Polis.Sim.Hydrology;

namespace Polis.Sim.City
{
    /// <summary>
    /// The city map's static hydrology from its ground: pit filling, flow routing and the discharge of every vertex. Map
    /// generation runs it on the generated terrain; the water reruns it on the effective ground (terrain plus the
    /// player's edits), so both follow the same rules.
    ///
    /// The major river's course drains as an outlet and its water follows the course. A dam across the course (a course
    /// vertex raised above the terrain by an edit) cuts it: only the course below the last cut still drains, and the
    /// ground above it is ordinary ground, where a reservoir can form. The whole course keeps steering the water, so the
    /// reservoir stays the river's own valley: the river runs down its course into it and level ground beside it still
    /// drains into the course instead of along routes of its own. While
    /// the course is cut, the valley where the river enters, on the map's edge, does not drain either, up to the height
    /// of the most upstream cut (a dam's crest): beyond the edge stands more of the same reservoir, so it cannot run out
    /// of the map there.
    /// </summary>
    internal static class CityHydrology
    {
        /// <summary>The hydrology of the ground.</summary>
        internal sealed class Result
        {
            /// <summary>The ground with every depression filled to its overflow level, in height steps.</summary>
            public HeightMap Filled { get; }

            /// <summary>The direction water flows from every vertex.</summary>
            public FlowDirections Flow { get; }

            /// <summary>The water flowing through every vertex, in m3/s: the local discharge gathered along the flow.</summary>
            public FloatMap Discharge { get; }

            public Result(HeightMap filled, FlowDirections flow, FloatMap discharge)
            {
                Filled = filled;
                Flow = flow;
                Discharge = discharge;
            }
        }

        /// <summary>The hydrology of the ground, at the city map's scale.</summary>
        /// <param name="terrain">The generated terrain, in height steps.</param>
        /// <param name="ground">The ground the water lies on (the effective ground), in height steps; the terrain when nothing is edited.</param>
        /// <param name="riverCourse">The major river's vertices from entry to exit, the entry on the map's edge; empty without one.</param>
        /// <param name="localDischarge">The water each vertex adds, in m3/s: its runoff, and the major river's inflow at its entry.</param>
        /// <exception cref="ArgumentException">The course's entry is not on the map's edge.</exception>
        public static Result Of(HeightMap terrain, HeightMap ground, IReadOnlyList<(int x, int y)> riverCourse, FloatMap localDischarge)
        {
            var (filled, closedEdge) = Filling(terrain, ground, riverCourse);
            // As steering (where flow follows the river and level ground beside it drains into it) the whole course counts,
            // cut or not: the reservoir is the river's valley, so the river runs down into it and the flats beside it drain
            // to it, instead of crossing them on routes of their own.
            var flow = FlowDirectionGenerator.Generate(filled, riverCourse, closedEdge);
            return new Result(filled, flow, FlowAccumulation.Accumulated(flow, localDischarge));
        }

        /// <summary>
        /// The pit filling alone, the first step of Of: the ground with every depression filled, in height steps, and the
        /// edge vertices water cannot leave by (null when the river's course is uncut). Takes Of's parameters and throws
        /// as it does.
        /// </summary>
        public static (HeightMap filled, IReadOnlyList<(int x, int y)> closedEdge) Filling(HeightMap terrain, HeightMap ground,
            IReadOnlyList<(int x, int y)> riverCourse)
        {
            if (riverCourse.Count > 0 && !ground.VertexSize.OnEdge(riverCourse[0].x, riverCourse[0].y))
                throw new ArgumentException("The major river's course must enter on the map's edge.", nameof(riverCourse));
            var (outlets, cutHeight) = DrainingCourse(terrain, ground, riverCourse);
            bool cut = outlets.Count < riverCourse.Count;
            var closedEdge = cut ? EntryValley(terrain, ground, riverCourse[0], cutHeight) : null;

            // The course has two roles, which a dam separates. As outlets (where pit filling lets water leave) only the
            // course below the last cut counts: water behind the dam must fill up, not drain out through its own valley.
            // Of steers the flow by the whole course.
            return (PitFilling.Filled(ground, outlets, closedEdge), closedEdge);
        }

        // The part of the river's course that still drains: everything below its last cut, where a course vertex is
        // raised above the terrain; the whole course if uncut. And the height in height steps of the most upstream cut
        // (a dam's crest), which holds back the water reaching the entry.
        private static (IReadOnlyList<(int x, int y)> draining, int cutHeight) DrainingCourse(HeightMap terrain, HeightMap ground,
            IReadOnlyList<(int x, int y)> course)
        {
            int first = 0;
            int? upstreamCut = null;
            for (int i = 0; i < course.Count; i++)
            {
                var (x, y) = course[i];
                if (ground[x, y] <= terrain[x, y]) continue;
                first = i + 1;
                upstreamCut = upstreamCut ?? ground[x, y];
            }
            if (first == 0) return (course, 0);
            var draining = new List<(int x, int y)>();
            for (int i = first; i < course.Count; i++) draining.Add(course[i]);
            return (draining, upstreamCut ?? 0);
        }

        // The valley on the edge where the river enters: its entry vertex, and the edge vertices either side of it out
        // to where the ground first rises above `height` steps, or more than a step above the entry (the channel lies a
        // step below the floodplain), whichever is higher, or first falls below the river's channel at the entry, which
        // is a valley of its own and stays a way out. Either side means every way along the edge from the entry: the
        // two ways along its side, or along both sides from a corner.
        private static List<(int x, int y)> EntryValley(HeightMap terrain, HeightMap ground, (int x, int y) entry, int height)
        {
            var vertices = ground.VertexSize;
            int highest = Math.Max(ground[entry.x, entry.y] + 1, height);
            int channel = terrain[entry.x, entry.y];
            var floor = new List<(int x, int y)> { entry };
            foreach (var direction in CardinalDirections.All)
            {
                var (dx, dy) = direction.Step();
                if (!vertices.Contains(entry.x + dx, entry.y + dy) || !vertices.OnEdge(entry.x + dx, entry.y + dy)) continue;
                int x = entry.x + dx, y = entry.y + dy;
                while (vertices.Contains(x, y) && ground[x, y] <= highest && ground[x, y] >= channel)
                {
                    floor.Add((x, y));
                    x += dx;
                    y += dy;
                }
            }
            return floor;
        }
    }
}
