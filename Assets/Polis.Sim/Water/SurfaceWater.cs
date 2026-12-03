using System;
using System.Collections.Generic;
using Polis.Sim.Grids;
using Polis.Sim.Hydrology;

namespace Polis.Sim.Water
{
    /// <summary>
    /// The water on the ground, a season at a time: rivers and streams as discharge flowing along the drainage
    /// network, and standing water in water bodies that store it. Rivers carry nothing over from one tick to the next;
    /// each tick's water, including what bodies spill and gates let out, reaches the map's edge within the tick. A body
    /// takes in everything that flows into it, loses evaporation from its surface, lets water out through its gates,
    /// and passes on only what overflows once it is full; its volume at the tick's end is solved for, so it never
    /// overshoots however long the tick.
    /// </summary>
    internal sealed class SurfaceWater
    {
        /// <summary>
        /// The game time one water tick stands for, in seconds: a season, a quarter of a year, a game-design choice.
        /// Water crosses a city map in minutes and a reservoir on a river fills in hours to weeks, so all of that
        /// settles within a tick, and only the slow filling of the larger lakes shows from season to season.
        /// </summary>
        public const float TickSeconds = 365.25f * 24f * 3600f / 4f;

        /// <summary>
        /// The share of a tick that a body filling within it counts as already full when the water is brought up to date
        /// without time passing (SettleQuickBodies): a hundredth, 22 hours of a season. A stylistic choice: far enough from
        /// a season that the water has plainly filled the body by its end, and long enough to take in a reservoir of a
        /// river of any size.
        /// </summary>
        public const float QuickFillShare = 0.01f;

        // Where the water stands against a gate's cutoff (GateCutoff) in SolveBody: below it, so the gate passes
        // nothing; at it, so the gate passes only the water still arriving there; or above it, so it passes its rate.
        private const byte Dry = 0, AtCutoff = 1, Flowing = 2;

        private readonly HeightMap _ground;
        private readonly GridScale _scale;
        private readonly int _vertexCount;
        // The node each node passes its water to, or -1 off the map: one node per vertex, then one per body.
        private readonly int[] _downstream;
        // The order to route the nodes in with no gates open, and each node's position in it.
        // _orderPosition[_order[k]] == k and _order[_orderPosition[n]] == n
        private readonly int[] _order;
        private readonly int[] _orderPosition;
        // What each vertex adds each tick, in m3/s: its land's runoff, and inflow from beyond the map.
        private readonly float[] _sources;
        // Per body, by Id: the change in m3/s when its lowest k vertices are under water, their rain minus
        // open-water evaporation replacing their runoff, for k from 0 to its vertex count.
        private readonly double[][] _submergedChange;
        // Per body, by Id: the volume in m3 at which the water reaches each of its vertices' ground, in the order of
        // its Vertices (lowest first, so the first is 0).
        private readonly double[][] _groundVolume;
        private readonly double[] _volume;
        private readonly float[] _spill;
        // Water at each vertex, in m3, to flow on from it in the next tick (see Release).
        private readonly double[] _released;
        // The map's gates, read afresh every tick; none if null.
        private readonly Gates _gates;
        // What each gate passed in the last tick, in m3/s; gates absent passed nothing.
        private readonly Dictionary<Gate, float> _gateFlow = new Dictionary<Gate, float>();
        // Scratch for Route: the open gates draining each body, by Id, in the order of Gates.All, and the links from
        // each body's node to its gates' outlets.
        private readonly List<Gate>[] _bodyGates;
        private readonly List<(int from, int to)> _gateLinks = new List<(int from, int to)>();
        // Scratch for Route: the water reaching each node this tick, in m3/s.
        private readonly float[] _reaching;
        // Scratch for SolveBody: each of a body's gates' cutoff as the body's volume in m3, and where the water stands
        // against it.
        private double[] _cutoffVolume = new double[4];
        private byte[] _gateState = new byte[4];
        // The route in progress: the node being routed, the seconds it advances by, whether it advances the water,
        // and whether gates make water go round in a circle, so the order leaves out their links.
        private int _routingNode;
        private double _routeSeconds;
        private bool _advancing;
        private bool _gatesCircle;

        /// <summary>The map's water bodies.</summary>
        public WaterBodies Bodies { get; }

        /// <summary>
        /// The water flowing through every vertex in the last tick, in m3/s, a mean over the tick; 0 at vertices inside
        /// a water body, whose water is the body's, and everywhere before the first tick.
        /// </summary>
        public FloatMap Discharge { get; }

        /// <summary>The water that left the map in the last tick, in m3/s, a mean over the tick; 0 before the first.</summary>
        public float OutflowLastTick { get; private set; }

        /// <summary>The water released at vertices (Release) that has not yet flowed on, in cubic metres.</summary>
        public double ReleasedVolume
        {
            get
            {
                double sum = 0;
                foreach (double v in _released) sum += v;
                return sum;
            }
        }

        /// <summary>All the water standing in the map's bodies, in cubic metres; a body may hold more than its capacity
        /// after PourIn, until the next tick spills it.</summary>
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
        /// <param name="localDischarge">What each vertex adds in m3/s: its land's runoff (FlowAccumulation.LocalDischarge
        /// of Runoff from precipitation and temperature) and any inflow from beyond the map. Under water, the runoff
        /// gives way to rain minus evaporation; the rest keeps flowing.</param>
        /// <param name="precipitation">Precipitation at every vertex in mm per year, which falls straight onto standing water.</param>
        /// <param name="temperature">Mean temperature at every vertex in degrees C, which sets how fast standing water
        /// evaporates (Runoff.EvaporatingPower).</param>
        /// <param name="gates">The map's gates, read afresh every tick, so changes to them need no new SurfaceWater; none if null.</param>
        /// <exception cref="ArgumentException">The maps differ in size, or are inconsistent as in WaterBodies.Find.</exception>
        public SurfaceWater(HeightMap ground, HeightMap filled, FlowDirections flow, FloatMap localDischarge, FloatMap precipitation, FloatMap temperature, GridScale scale, Gates gates = null)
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
            _orderPosition = new int[_order.Length];
            for (int k = 0; k < _order.Length; k++) _orderPosition[_order[k]] = k;

            _sources = (float[])localDischarge.Data.Clone();
            var lakeSurface = new FloatMap(ground.Size);
            for (int i = 0; i < lakeSurface.Data.Length; i++)
                lakeSurface.Data[i] = precipitation.Data[i] - Runoff.EvaporatingPower(temperature.Data[i]);
            // The same conversion from mm per year over a tile to m3/s as the land's runoff. Under water, a vertex's
            // own runoff (from its precipitation and temperature) gives way to rain minus evaporation, but any other
            // water it adds, such as a river coming in from beyond the map, keeps flowing.
            var lakeSurfaceDischarge = FlowAccumulation.LocalDischarge(lakeSurface, scale);
            var runoffDischarge = FlowAccumulation.LocalDischarge(Runoff.Of(precipitation, temperature), scale);

            _submergedChange = new double[bodyCount][];
            _groundVolume = new double[bodyCount][];
            foreach (var body in Bodies.All)
            {
                var change = new double[body.Vertices.Count + 1];
                var groundVolume = new double[body.Vertices.Count];
                for (int k = 0; k < body.Vertices.Count; k++)
                {
                    var (x, y) = body.Vertices[k];
                    change[k + 1] = change[k] + lakeSurfaceDischarge[x, y] - runoffDischarge[x, y];
                    groundVolume[k] = body.VolumeAt(ground[x, y] * scale.MetersPerHeightStep);
                }
                _submergedChange[body.Id] = change;
                _groundVolume[body.Id] = groundVolume;
            }

            _volume = new double[bodyCount];
            _spill = new float[bodyCount];
            _released = new double[_vertexCount];
            _gates = gates;
            _bodyGates = new List<Gate>[bodyCount];
            for (int i = 0; i < bodyCount; i++) _bodyGates[i] = new List<Gate>();
            _reaching = new float[_downstream.Length];
            Discharge = new FloatMap(ground.Size);
        }

        /// <summary>The water the body holds, in cubic metres.</summary>
        public double VolumeOf(WaterBody body) => _volume[body.Id];

        /// <summary>The level of the body's surface in metres above height 0: its lowest ground when empty, its spill
        /// level when full (or holding more, until the next tick spills it).</summary>
        public float LevelOf(WaterBody body) => body.LevelAt(Math.Min(_volume[body.Id], body.Capacity));

        /// <summary>The water the body passed on to its spill vertex in the last tick, in m3/s, a mean over the tick;
        /// 0 if it was not full at the tick's end.</summary>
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
        /// Adds water to the body, in cubic metres, however much it already holds: what it cannot hold spills from its
        /// spill vertex in the next tick. How water standing in a body before a change to the ground reaches the body
        /// that holds it after.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">cubicMetres is negative, infinite or not a number.</exception>
        public void PourIn(WaterBody body, double cubicMetres)
        {
            if (!(cubicMetres >= 0) || double.IsInfinity(cubicMetres))
                throw new ArgumentOutOfRangeException(nameof(cubicMetres), cubicMetres, "A finite volume of at least 0 m3.");
            _volume[body.Id] += cubicMetres;
        }

        /// <summary>
        /// Lets water flow on from vertex (vx, vy) over the next tick, in cubic metres, on top of its own source: how
        /// water that stood where no body holds it after a change to the ground runs off. Water released at a vertex in
        /// a body goes into the body.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">cubicMetres is negative, infinite or not a number.</exception>
        public void Release(int vx, int vy, double cubicMetres)
        {
            if (!(cubicMetres >= 0) || double.IsInfinity(cubicMetres))
                throw new ArgumentOutOfRangeException(nameof(cubicMetres), cubicMetres, "A finite volume of at least 0 m3.");
            _released[_ground.Index(vx, vy)] += cubicMetres;
        }

        /// <summary>The water released at vertex (vx, vy) that has not yet flowed on, in cubic metres.</summary>
        public double ReleasedAt(int vx, int vy) => _released[_ground.Index(vx, vy)];

        /// <summary>The water the gate passed in the last tick, in m3/s, a mean over the tick; 0 for a gate that passed
        /// none or is not on the map.</summary>
        public float GateFlowOf(Gate gate) => _gateFlow.TryGetValue(gate, out float flow) ? flow : 0f;

        /// <summary>
        /// Works out Discharge and OutflowLastTick for the water as it stands, without advancing it: every body keeps
        /// its volume, a full one passes on what reaches it less what its surface loses and its gates draw, each gate
        /// whose cutoff is below its body's level lets out its rate, and released water shows flowing at the rate it
        /// will flow in the next tick, though it stays waiting for that tick. So the rivers show at once after a change
        /// to the ground, before time moves on.
        /// </summary>
        public void UpdateDischarge() => Route(PassingBody, TickSeconds, false);

        /// <summary>
        /// UpdateDischarge, but a body that the water reaching it fills within QuickFillShare of a tick is filled first, to
        /// its capacity, and passes on what then overflows: a reservoir across a river is full, and the river runs on over
        /// it, at once after the change to the ground that made it, as it would be within the first day of the next tick.
        /// Bodies that fill more slowly keep their volume. The water the filled bodies take in is made, up to their
        /// capacity, not drawn from anything: the tick that follows starts them full, as if the river had filled them
        /// before it.
        /// </summary>
        public void SettleQuickBodies()
        {
            _gateFlow.Clear();
            Route((body, reaching) => FillsQuickly(body, reaching) ? SolveBody(body, reaching, double.PositiveInfinity) : PassingBody(body, reaching),
                TickSeconds, false);
        }

        /// <summary>Advances the water by TickSeconds, a season: Advance(TickSeconds).</summary>
        public void Tick() => Advance(TickSeconds);

        /// <summary>
        /// Advances the water by the given game time, in seconds; Tick advances it by a season, and shorter steps
        /// serve to check that against. Every vertex passes its own source and everything reaching it from upstream on
        /// downstream, so Discharge is the flow accumulation of the sources. A body instead takes in all that reaches
        /// its vertices, with rain minus evaporation in place of the runoff of those under water, and its gates
        /// (Gate) let out up to their rate, never the water below their sill or the water at their outlet. Its volume
        /// at the end is the one at which all that, over the area it then covers, balances, never below 0; what still
        /// exceeds its capacity flows on from its spill vertex. Gates' water flows on from their outlets within the
        /// same step, unless gates make water go round in a circle; then a gate whose outlet comes before its body in
        /// the drainage order sends its water on in the next. Water reaching a vertex that flows off the map leaves it
        /// (OutflowLastTick).
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">seconds is not more than 0, infinite or not a number.</exception>
        public void Advance(double seconds)
        {
            if (!(seconds > 0) || double.IsInfinity(seconds))
                throw new ArgumentOutOfRangeException(nameof(seconds), seconds, "A finite time of more than 0 s.");
            _gateFlow.Clear();
            Route((body, reaching) => SolveBody(body, reaching, seconds), seconds, true);
        }

        /// <summary>
        /// Puts every body at its balance level, where what reaches it equals what its surface loses and its gates
        /// draw, as if the water had run long enough to settle: the tick's own solve with no limit on its length. Full
        /// and spilling where even a full body takes in more than it loses, lower where the lake can spread until
        /// evaporation from its surface (or a gate) takes all its inflow, and empty where even one tile of water loses
        /// more than reaches it. Bodies are settled from upstream down, so an upper body's overflow and its gates'
        /// water count toward the ones below. Discharge, OutflowLastTick and GateFlowOf then show that settled state.
        /// </summary>
        public void StartAtBalance()
        {
            _gateFlow.Clear();
            Route((body, reaching) => SolveBody(body, reaching, double.PositiveInfinity), TickSeconds, false);
        }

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

        // Passes the water down the network over `seconds`, in drainage order with each open gate's outlet after its
        // body, handing what reaches each body to `body`, which returns what the body passes on, in m3/s. The released
        // water flows in this pass, spread over `seconds`; when advancing it is gone after it, otherwise it still waits
        // for the next tick.
        private void Route(Func<WaterBody, float, float> body, double seconds, bool advancing)
        {
            Array.Copy(_sources, _reaching, _vertexCount);
            Array.Clear(_reaching, _vertexCount, _reaching.Length - _vertexCount);
            for (int i = 0; i < _vertexCount; i++)
            {
                if (_released[i] == 0) continue;
                _reaching[i] += (float)(_released[i] / seconds);
                if (advancing) _released[i] = 0;
            }
            GroupGates();
            _routeSeconds = seconds;
            _advancing = advancing;
            _gatesCircle = false;
            int[] order = _order;
            if (_gateLinks.Count > 0 && !DrainageOrder.TryOf(_downstream, _gateLinks, out order))
            {
                order = _order;
                _gatesCircle = true;
            }
            float outflow = 0f;

            foreach (int node in order)
            {
                float passing;
                if (node < _vertexCount)
                {
                    passing = _reaching[node];
                    Discharge.Data[node] = _downstream[node] >= _vertexCount ? 0f : passing;
                }
                else
                {
                    _routingNode = node;
                    passing = body(Bodies.All[node - _vertexCount], _reaching[node]);
                }

                int next = _downstream[node];
                if (next >= 0) _reaching[next] += passing;
                else outflow += passing;
            }
            OutflowLastTick = outflow;
        }

        // Sorts the open gates by the body their inlet lies in, and links each body's node to its gates' outlets,
        // leaving out a closed gate, one whose inlet lies in no body, and one whose outlet lies in the same body,
        // where its water would only come straight back.
        private void GroupGates()
        {
            foreach (var list in _bodyGates) list.Clear();
            _gateLinks.Clear();
            if (_gates == null) return;
            foreach (var gate in _gates.All)
            {
                if (gate.Rate <= 0f) continue;
                var body = Bodies.At(gate.Inlet.x, gate.Inlet.y);
                if (body == null || Bodies.At(gate.Outlet.x, gate.Outlet.y) == body) continue;
                _bodyGates[body.Id].Add(gate);
                _gateLinks.Add((_vertexCount + body.Id, _ground.Index(gate.Outlet.x, gate.Outlet.y)));
            }
        }

        // The gate's cutoff: the level in metres, above height 0, below which it passes nothing, the higher of its sill
        // and the water at its outlet (the level of the body holding the outlet, or else the outlet's ground).
        private float GateCutoff(Gate gate)
        {
            var (x, y) = gate.Outlet;
            var below = Bodies.At(x, y);
            float outletWater = below != null ? LevelOf(below) : _ground[x, y] * _scale.MetersPerHeightStep;
            return Math.Max(gate.Sill * _scale.MetersPerHeightStep, outletWater);
        }

        // Sends what a gate passes, in m3/s, on from its outlet in the route under way: at once when the outlet comes
        // after the gate's body in the order, as it always does unless gates make water go round in a circle;
        // otherwise, when advancing, as water released there to flow in the next tick. With `record`, GateFlowOf
        // shows it.
        private void PassGate(Gate gate, double flow, bool record = true)
        {
            if (record) _gateFlow[gate] = (float)flow;
            if (flow <= 0) return;
            int outlet = _ground.Index(gate.Outlet.x, gate.Outlet.y);
            if (!_gatesCircle || _orderPosition[outlet] > _orderPosition[_routingNode]) _reaching[outlet] += (float)flow;
            else if (_advancing) _released[outlet] += flow * _routeSeconds;
        }

        // Solves for the body's volume after `seconds` (infinite to settle it) with `reaching` m3/s flowing in; lets its
        // gates' water out and returns what it spills, in m3/s.
        private float SolveBody(WaterBody body, float reaching, double seconds)
        {
            // Along the body's volume, its net inflow is constant between breakpoints: the volumes at which the water
            // reaches another vertex's ground (which then evaporates) or a gate's cutoff (which then draws). On each
            // stretch (low, high] the end volume, v0 + net * seconds, either lies within it or not, and since the net
            // inflow only falls as the volume rises, the first stretch whose end volume is not above it holds the
            // answer: within it, or at its low end when the water reaching that breakpoint is used up there. The volume
            // can never overshoot that balance, however long the step. A full step solves this exactly, without
            // iterating; settling is the same with no limit on the step's length.
            int id = body.Id;
            double v0 = _volume[id], capacity = body.Capacity;
            var change = _submergedChange[id];
            var groundVolume = _groundVolume[id];
            var gates = _bodyGates[id];
            bool settle = double.IsPositiveInfinity(seconds);
            // The rate in m3/s that, added to the net inflow over the step, ends it at volume x: the volume ends at or
            // below x when net + Toward(x) <= 0. With no limit on the step's length, any rate goes on until it is 0.
            double Toward(double x) => settle ? 0 : (v0 - x) / seconds;
            SetCutoffs(body, gates);

            double low = 0, below = reaching, drawn = 0;
            int k = 0;
            double volume, share;
            byte sharing;
            while (true)
            {
                // Bring in the vertices and gates the water covers just above `low`.
                while (k < groundVolume.Length && groundVolume[k] <= low) k++;
                for (int g = 0; g < gates.Count; g++)
                {
                    if (_gateState[g] == AtCutoff) _gateState[g] = Flowing;
                    if (_gateState[g] == Dry && _cutoffVolume[g] <= low && _cutoffVolume[g] < capacity)
                    {
                        _gateState[g] = AtCutoff;
                        drawn += gates[g].Rate;
                    }
                }
                double net = reaching + change[k] - drawn;
                double high = k < groundVolume.Length ? Math.Min(capacity, groundVolume[k]) : capacity;
                for (int g = 0; g < gates.Count; g++)
                    if (_gateState[g] == Dry && _cutoffVolume[g] < high) high = _cutoffVolume[g];

                if (net + Toward(low) <= 0)
                {
                    // It stops at `low`: the water still arriving there goes to the gates whose cutoff is at this
                    // level, and what they leave evaporates from the ground it would have to cover next.
                    volume = low;
                    sharing = AtCutoff;
                    share = below + Toward(low);
                    break;
                }
                if (net + Toward(high) <= 0)
                {
                    volume = v0 + net * seconds;
                    sharing = Dry;
                    share = 0;
                    break;
                }
                if (high >= capacity)
                {
                    // Full: what it takes in beyond that goes first to the gates whose cutoff is at or above the spill
                    // level, then over the spill point.
                    volume = capacity;
                    sharing = Dry;
                    share = net + Toward(capacity);
                    break;
                }
                below = net;
                low = high;
            }

            double left = LetOut(gates, sharing, share);
            _volume[id] = volume;
            _spill[id] = volume >= capacity ? (float)Math.Max(0, left) : 0f;
            return _spill[id];
        }

        // Works out each of the body's gates' cutoff as the body's volume (_cutoffVolume), and marks every gate Dry.
        private void SetCutoffs(WaterBody body, List<Gate> gates)
        {
            if (_cutoffVolume.Length < gates.Count)
            {
                _cutoffVolume = new double[gates.Count];
                _gateState = new byte[gates.Count];
            }
            for (int g = 0; g < gates.Count; g++)
            {
                // VolumeAt runs on past the capacity, so a cutoff above the spill level counts as the spill level: such
                // a gate draws only on the overflow.
                _cutoffVolume[g] = body.VolumeAt(Math.Min(GateCutoff(gates[g]), body.SpillLevelMeters));
                _gateState[g] = Dry;
            }
        }

        // Lets the body's gates' water out, by where the water stands against each (_gateState): a gate it stands above
        // passes its rate and one it stands below nothing, except that the gates in state `sharing` share `share` m3/s,
        // each up to its rate, in the order of Gates.All. Returns what is left of `share`.
        private double LetOut(List<Gate> gates, byte sharing, double share)
        {
            for (int g = 0; g < gates.Count; g++)
            {
                double flow;
                if (_gateState[g] == sharing)
                {
                    flow = Math.Max(0, Math.Min(gates[g].Rate, share));
                    share -= flow;
                }
                else flow = _gateState[g] == Dry ? 0 : gates[g].Rate;
                PassGate(gates[g], flow);
            }
            return share;
        }

        // Whether `reaching` m3/s fills the body within QuickFillShare of a tick, whatever its surface then loses and its
        // gates draw: it ends full if the net inflow at its capacity, the lowest along the way, is above 0 and fills it
        // from its volume in that time.
        private bool FillsQuickly(WaterBody body, float reaching)
        {
            int id = body.Id;
            double net = reaching + _submergedChange[id][body.Vertices.Count];
            foreach (var gate in _bodyGates[id]) net -= gate.Rate;
            return net > 0 && (body.Capacity - _volume[id]) / net <= QuickFillShare * TickSeconds;
        }

        // What the body passes on while it keeps its volume: what reaches it less what its surface loses and its
        // gates draw, once full. Each gate whose cutoff is below the body's level lets out its rate.
        private float PassingBody(WaterBody body, float reaching)
        {
            int id = body.Id;
            float level = LevelOf(body);
            double net = reaching + _submergedChange[id][body.SubmergedCount(level)];
            foreach (var gate in _bodyGates[id])
            {
                if (GateCutoff(gate) >= level) continue;
                net -= gate.Rate;
                PassGate(gate, gate.Rate, false);
            }
            if (_volume[id] < body.Capacity) return 0f;
            return (float)Math.Max(0, net);
        }
    }
}
