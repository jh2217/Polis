using System;
using System.Collections.Generic;
using Polis.Sim.Grids;
using Polis.Sim.Hydrology;

namespace Polis.Sim.Water
{
    /// <summary>Every water body on a map, and which one, if any, lies at each vertex.</summary>
    internal sealed class WaterBodies
    {
        // The Id of the body at each vertex, or -1; the same layout as the ground.
        private readonly int[] _bodyAt;
        private readonly MapSize _vertices;

        /// <summary>The bodies, each at the position of its Id.</summary>
        public IReadOnlyList<WaterBody> All { get; }

        private WaterBodies(IReadOnlyList<WaterBody> all, int[] bodyAt, MapSize vertices)
        {
            All = all;
            _bodyAt = bodyAt;
            _vertices = vertices;
        }

        /// <summary>
        /// Finds the closed hollows: each set of vertices, connected along tile sides, where the filled heights stand
        /// above the ground. A hollow inside a larger one is part of it. Its overflow runs on from its vertex with the
        /// fewest flow steps to where water leaves the map, to the next vertex along the flow (see WaterBody.SpillVertex).
        /// </summary>
        /// <param name="ground">The ground's heights, in height steps.</param>
        /// <param name="filled">The ground with every depression filled (PitFilling), the same size.</param>
        /// <param name="flow">The flow directions over the filled heights (FlowDirectionGenerator).</param>
        /// <exception cref="ArgumentException">The maps differ in size, or filled stands below the ground somewhere.</exception>
        public static WaterBodies Find(HeightMap ground, HeightMap filled, FlowDirections flow, GridScale scale)
        {
            var vertices = ground.VertexSize;
            if (!filled.VertexSize.Equals(vertices) || !flow.VertexSize.Equals(vertices))
                throw new ArgumentException("The ground, filled heights and flow directions are different sizes.");

            var bodyAt = new int[ground.Data.Length];
            for (int i = 0; i < bodyAt.Length; i++)
            {
                if (filled.Data[i] < ground.Data[i])
                    throw new ArgumentException("The filled heights stand below the ground.", nameof(filled));
                bodyAt[i] = -1;
            }

            var stepsToLeave = StepsToLeave(flow);
            var bodies = new List<WaterBody>();
            var members = new List<(int x, int y)>();
            var queue = new Queue<(int x, int y)>();
            for (int y = 0; y < vertices.Y; y++)
            for (int x = 0; x < vertices.X; x++)
            {
                int start = vertices.Index(x, y);
                if (bodyAt[start] >= 0 || filled.Data[start] == ground.Data[start]) continue;

                int id = bodies.Count;
                members.Clear();
                bodyAt[start] = id;
                queue.Enqueue((x, y));
                while (queue.Count > 0)
                {
                    var (cx, cy) = queue.Dequeue();
                    members.Add((cx, cy));
                    foreach (var direction in CardinalDirections.All)
                    {
                        var (dx, dy) = direction.Step();
                        int nx = cx + dx, ny = cy + dy;
                        if (!vertices.Contains(nx, ny)) continue;
                        int n = vertices.Index(nx, ny);
                        if (bodyAt[n] >= 0 || filled.Data[n] == ground.Data[n]) continue;
                        bodyAt[n] = id;
                        queue.Enqueue((nx, ny));
                    }
                }

                // A filled depression is one flat, so every member shares the spill level.
                int spillLevel = filled.Data[start];
                var exit = members[0];
                foreach (var m in members)
                    if (stepsToLeave[vertices.Index(m.x, m.y)] < stepsToLeave[vertices.Index(exit.x, exit.y)]) exit = m;
                // Pit filling only fills hollows away from every outlet, so no member is where water leaves the map.
                var spillVertex = flow.Downstream(exit.x, exit.y)
                    ?? throw new ArgumentException($"Water leaves the map from ({exit.x}, {exit.y}), inside a closed hollow.", nameof(flow));
                bodies.Add(new WaterBody(id, members, ground, spillLevel, spillVertex, scale));
            }
            return new WaterBodies(bodies, bodyAt, vertices);
        }

        /// <summary>The body at vertex (vx, vy), or null where there is none.</summary>
        public WaterBody At(int vx, int vy)
        {
            int id = _bodyAt[_vertices.Index(vx, vy)];
            return id < 0 ? null : All[id];
        }

        // How many flow steps each vertex is from where water leaves the map. One fewer at every step along the flow,
        // so a path never returns to a vertex with as many or more: a body's overflow, leaving from its vertex with the
        // fewest, can never come back into it, nor run in a circle through other bodies back to it.
        private static int[] StepsToLeave(FlowDirections flow)
        {
            var downstream = flow.DownstreamIndices();
            var order = DrainageOrder.Of(downstream);
            var steps = new int[downstream.Length];
            for (int k = order.Length - 1; k >= 0; k--)
            {
                int i = order[k];
                steps[i] = downstream[i] < 0 ? 0 : steps[downstream[i]] + 1;
            }
            return steps;
        }
    }
}
