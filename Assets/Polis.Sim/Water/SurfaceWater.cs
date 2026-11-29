using System;
using Polis.Sim.Grids;
using Polis.Sim.Hydrology;

namespace Polis.Sim.Water
{
    /// <summary>
    /// The water on the ground, tick by tick: rivers and streams as discharge flowing along the drainage network, and
    /// standing water in water bodies that store it. Rivers carry nothing over from one tick to the next; each tick's
    /// water reaches the map's edge within the tick. A body takes in everything that flows into it, loses evaporation
    /// from its surface, and passes on only what overflows once it is full.
    /// </summary>
    internal sealed class SurfaceWater
    {
        /// <summary>
        /// The game time one water tick stands for, in seconds: an hour, a game-design choice. Water crosses a city
        /// map of a few km in less than that, which is what lets rivers carry nothing over between ticks.
        /// </summary>
        public const float TickSeconds = 3600f;

        private readonly HeightMap _ground;
        private readonly GridScale _scale;
        private readonly int _vertexCount;
        // The node each node passes its water to, or -1 off the map: one node per vertex, then one per body.
        private readonly int[] _downstream;
        private readonly int[] _order;
        // What each vertex adds each tick, in m3/s: its land's runoff, and inflow from beyond the map.
        private readonly float[] _sources;
        // Per body, by Id: the change in m3/s when its lowest k vertices are under water, their rain minus
        // open-water evaporation replacing their runoff, for k from 0 to its vertex count.
        private readonly double[][] _submergedChange;
        private readonly double[] _volume;
        private readonly float[] _spill;
        // Scratch for Tick: the water reaching each node this tick, in m3/s.
        private readonly float[] _reaching;

        /// <summary>The map's water bodies.</summary>
        public WaterBodies Bodies { get; }

        /// <summary>
        /// The water flowing through every vertex in the last tick, in m3/s; 0 at vertices inside a water body, whose
        /// water is the body's, and everywhere before the first tick.
        /// </summary>
        public FloatMap Discharge { get; }

        /// <summary>The water that left the map in the last tick, in m3/s; 0 before the first.</summary>
        public float OutflowLastTick { get; private set; }

        /// <summary>All the water standing in the map's bodies, in cubic metres.</summary>
        public double StoredVolume
        {
            get
            {
                double sum = 0;
                foreach (double v in _volume) sum += v;
                return sum;
            }
        }

        /// <summary>Every body empty, and nothing flowing until the first Tick (or StartAtBalance).</summary>
        /// <param name="ground">The ground's heights, in height steps.</param>
        /// <param name="filled">The ground with every depression filled (PitFilling), the same size.</param>
        /// <param name="flow">The flow directions over the filled heights (FlowDirectionGenerator).</param>
        /// <param name="localDischarge">What each vertex adds each tick in m3/s: its land's runoff (FlowAccumulation.LocalDischarge)
        /// and any inflow from beyond the map.</param>
        /// <param name="precipitation">Precipitation at every vertex in mm per year, which falls straight onto standing water.</param>
        /// <param name="temperature">Mean temperature at every vertex in degrees C, which sets how fast standing water
        /// evaporates (Runoff.EvaporatingPower).</param>
        /// <exception cref="ArgumentException">The maps differ in size, or are inconsistent as in WaterBodies.Find.</exception>
        public SurfaceWater(HeightMap ground, HeightMap filled, FlowDirections flow, FloatMap localDischarge, FloatMap precipitation, FloatMap temperature, GridScale scale)
        {
            var vertices = ground.VertexSize;
            if (!localDischarge.VertexSize.Equals(vertices) || !precipitation.VertexSize.Equals(vertices) || !temperature.VertexSize.Equals(vertices))
                throw new ArgumentException("The ground and the source maps are different sizes.");

            Bodies = WaterBodies.Find(ground, filled, flow, scale);
            _ground = ground;
            _scale = scale;
            _vertexCount = ground.Data.Length;
            int bodyCount = Bodies.All.Count;

            _downstream = new int[_vertexCount + bodyCount];
            Array.Copy(flow.DownstreamIndices(), _downstream, _vertexCount);
            for (int y = 0; y < vertices.Y; y++)
            for (int x = 0; x < vertices.X; x++)
            {
                var body = Bodies.At(x, y);
                if (body != null) _downstream[vertices.Index(x, y)] = _vertexCount + body.Id;
            }
            foreach (var body in Bodies.All)
                _downstream[_vertexCount + body.Id] = vertices.Index(body.SpillVertex.x, body.SpillVertex.y);
            _order = DrainageOrder.Of(_downstream);

            _sources = (float[])localDischarge.Data.Clone();
            var lakeSurface = new FloatMap(ground.Size);
            for (int i = 0; i < lakeSurface.Data.Length; i++)
                lakeSurface.Data[i] = precipitation.Data[i] - Runoff.EvaporatingPower(temperature.Data[i]);
            // The same conversion from mm per year over a tile to m3/s as the land's runoff.
            var lakeSurfaceDischarge = FlowAccumulation.LocalDischarge(lakeSurface, scale);

            _submergedChange = new double[bodyCount][];
            foreach (var body in Bodies.All)
            {
                var change = new double[body.Vertices.Count + 1];
                for (int k = 0; k < body.Vertices.Count; k++)
                {
                    var (x, y) = body.Vertices[k];
                    change[k + 1] = change[k] + lakeSurfaceDischarge[x, y] - localDischarge[x, y];
                }
                _submergedChange[body.Id] = change;
            }

            _volume = new double[bodyCount];
            _spill = new float[bodyCount];
            _reaching = new float[_downstream.Length];
            Discharge = new FloatMap(ground.Size);
        }

        /// <summary>The water the body holds, in cubic metres.</summary>
        public double VolumeOf(WaterBody body) => _volume[body.Id];

        /// <summary>The level of the body's surface in metres above height 0: its lowest ground when empty.</summary>
        public float LevelOf(WaterBody body) => body.LevelAt(_volume[body.Id]);

        /// <summary>The water the body passed on to its spill vertex in the last tick, in m3/s; 0 until it is full.</summary>
        public float SpillOf(WaterBody body) => _spill[body.Id];

        /// <summary>Sets the water the body holds, in cubic metres, from 0 to its capacity.</summary>
        /// <exception cref="ArgumentOutOfRangeException">cubicMetres is negative, more than the body's capacity, or not a number.</exception>
        public void SetVolume(WaterBody body, double cubicMetres)
        {
            if (!(cubicMetres >= 0) || cubicMetres > body.Capacity)
                throw new ArgumentOutOfRangeException(nameof(cubicMetres), cubicMetres, $"A volume from 0 to the body's capacity, {body.Capacity} m3.");
            _volume[body.Id] = cubicMetres;
        }

        /// <summary>
        /// Advances the water by TickSeconds. Every vertex passes its own source and everything reaching it from
        /// upstream on downstream, so Discharge is the flow accumulation of the sources. A body instead takes in all
        /// that reaches its vertices, with rain minus evaporation in place of the runoff of those under water; its
        /// volume changes by that over the tick, never below 0, and what exceeds its capacity flows on from its spill
        /// vertex. Water reaching a vertex that flows off the map leaves it (OutflowLastTick).
        /// </summary>
        public void Tick() => Route(TickBody);

        /// <summary>
        /// Puts every body at its balance level, where what reaches it equals what its surface loses, as if the
        /// water had run long enough to settle: full and spilling where even a full body takes in more than it loses,
        /// lower where the lake can spread until evaporation from its surface matches its inflow, and empty where even
        /// one tile of water loses more than reaches it. Bodies are settled from upstream down, so an upper body's
        /// overflow counts toward the one below. Discharge and OutflowLastTick then show that settled state.
        /// </summary>
        public void StartAtBalance() => Route(BalanceBody);

        /// <summary>
        /// The depth of the water at every vertex in metres, from the current state; 0 where the ground is dry.
        /// In a body, its level less the ground. On a stream (at least StreamChannel.MinDischarge), the depth for its
        /// discharge (StreamChannel), shared with the vertices across its width on the same height step,
        /// its channel's floor. Where both give water, the deeper.
        /// </summary>
        public FloatMap Depth()
        {
            var depth = new FloatMap(_ground.Size);
            var vertices = _ground.VertexSize;
            foreach (var body in Bodies.All)
            {
                float level = LevelOf(body);
                foreach (var (x, y) in body.Vertices)
                    depth[x, y] = Math.Max(0f, level - _ground[x, y] * _scale.MetersPerHeightStep);
            }

            for (int y = 0; y < vertices.Y; y++)
            for (int x = 0; x < vertices.X; x++)
            {
                float discharge = Discharge[x, y];
                float streamDepth = StreamChannel.DepthAt(discharge);
                if (streamDepth <= 0f) continue;
                // Half the stream's width, in tiles: the vertices it covers either side of its course.
                float reach = StreamChannel.WidthAt(discharge) / 2f / _scale.MetersPerTile;
                int r = (int)reach;
                for (int dy = -r; dy <= r; dy++)
                for (int dx = -r; dx <= r; dx++)
                {
                    int nx = x + dx, ny = y + dy;
                    if (dx * dx + dy * dy > reach * reach || !vertices.Contains(nx, ny) || _ground[nx, ny] != _ground[x, y]) continue;
                    if (streamDepth > depth[nx, ny]) depth[nx, ny] = streamDepth;
                }
            }
            return depth;
        }

        // Passes each tick's water down the network in drainage order, handing what reaches each body to `body`,
        // which returns what the body passes on, in m3/s.
        private void Route(Func<WaterBody, float, float> body)
        {
            Array.Copy(_sources, _reaching, _vertexCount);
            Array.Clear(_reaching, _vertexCount, _reaching.Length - _vertexCount);
            float outflow = 0f;

            foreach (int node in _order)
            {
                float passing;
                if (node < _vertexCount)
                {
                    passing = _reaching[node];
                    Discharge.Data[node] = _downstream[node] >= _vertexCount ? 0f : passing;
                }
                else
                {
                    passing = body(Bodies.All[node - _vertexCount], _reaching[node]);
                }

                int next = _downstream[node];
                if (next >= 0) _reaching[next] += passing;
                else outflow += passing;
            }
            OutflowLastTick = outflow;
        }

        // Adds a tick's water to the body; returns what it spills, in m3/s.
        private float TickBody(WaterBody body, float reaching)
        {
            int id = body.Id;
            double net = reaching + _submergedChange[id][body.SubmergedCount(LevelOf(body))];
            double volume = Math.Max(0, _volume[id] + net * TickSeconds);
            float spill = 0f;
            if (volume > body.Capacity)
            {
                spill = (float)((volume - body.Capacity) / TickSeconds);
                volume = body.Capacity;
            }
            _volume[id] = volume;
            _spill[id] = spill;
            return spill;
        }

        // Settles the body at its balance level for what reaches it; returns what it spills, in m3/s.
        private float BalanceBody(WaterBody body, float reaching)
        {
            int id = body.Id;
            var change = _submergedChange[id];
            // Net inflow only changes as the lake spreads over another vertex. With k vertices under water, it gains
            // reaching + change[k]: the level rises until the first k at which that is no longer positive, and stops at
            // the ground of the k-th vertex, the one it would have to cover.
            for (int k = 1; k <= body.Vertices.Count; k++)
            {
                if (reaching + change[k] > 0) continue;
                var (x, y) = body.Vertices[k - 1];
                _volume[id] = body.VolumeAt(_ground[x, y] * _scale.MetersPerHeightStep);
                _spill[id] = 0f;
                return 0f;
            }
            _volume[id] = body.Capacity;
            _spill[id] = (float)(reaching + change[body.Vertices.Count]);
            return _spill[id];
        }
    }
}
