using System;
using System.Collections.Generic;
using Polis.Sim.Grids;
using Polis.Sim.Hydrology;

namespace Polis.Sim.Water
{
    /// <summary>
    /// The water on the ground, a season at a time: rivers and streams as discharge flowing along the drainage
    /// network, and standing water in water bodies that store it. Rivers carry nothing over from one tick to the next;
    /// each tick's water, including what bodies spill and transfers let out, reaches the map's edge within the tick. A body
    /// takes in everything that flows into it, loses evaporation from its surface, lets water out through its transfers,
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

        // Where the water stands against a transfer's cutoff (TransferCutoff) in SolveBody: below it, so the transfer passes
        // nothing; at it, so the transfer passes only the water still arriving there; or above it, so it passes its MaxDischarge.
        private const byte Dry = 0, AtCutoff = 1, Above = 2;

        private readonly HeightMap _ground;
        private readonly GridScale _scale;
        private readonly int _vertexCount;
        // The node each node passes its water to, or -1 off the map: one node per vertex, then one per body.
        private readonly int[] _downstream;
        // The order to route the nodes in with no transfers open, and each node's position in it.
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
        // The map's transfers, read afresh every tick; none if null.
        private readonly WaterTransfers _transfers;
        // What each transfer passed in the last tick, in m3/s; transfers absent passed nothing.
        private readonly Dictionary<WaterTransfer, float> _transferDischarge = new Dictionary<WaterTransfer, float>();
        // Scratch for Route: the open transfers draining each body, by Id, in the order of WaterTransfers.All, and the links from
        // each body's node to its transfers' outlets.
        private readonly List<WaterTransfer>[] _bodyTransfers;
        private readonly List<(int from, int to)> _transferLinks = new List<(int from, int to)>();
        // Scratch for Route: the open channels taking from a stream, by their inlet's vertex index.
        private readonly Dictionary<int, List<WaterTransfer>> _diversions = new Dictionary<int, List<WaterTransfer>>();
        // What each channel took in the last route, in m3/s, and how far along its route the water went.
        private readonly List<(Channel channel, float discharge, int delivery)> _channelDischarges = new List<(Channel, float, int)>();
        // Scratch for Route: the water reaching each node this tick, in m3/s.
        private readonly float[] _reaching;
        // Scratch for SolveBody: each of a body's transfers' cutoff as the body's volume in m3, and where the water stands
        // against it.
        private double[] _cutoffVolume = new double[4];
        private byte[] _transferState = new byte[4];
        // The route in progress: the node being routed, the seconds it advances by, whether it advances the water,
        // and whether transfers make water go round in a circle, so the order leaves out their links.
        private int _routingNode;
        private double _routeSeconds;
        private bool _advancing;
        private bool _transfersCircle;

        /// <summary>The map's water bodies.</summary>
        public WaterBodies Bodies { get; }

        /// <summary>
        /// The water flowing through every vertex in the last tick, in m3/s, a mean over the tick; 0 at vertices inside
        /// a water body, whose water is the body's, and everywhere before the first tick.
        /// </summary>
        public FloatMap Discharge { get; }

        /// <summary>
        /// The water carried by channels (Channel) through each vertex along their routes in the last tick, in m3/s,
        /// apart from Discharge: between inlet and delivery, both excluded, since the water there is the stream's or lake's.
        /// </summary>
        public FloatMap ChannelDischarge()
        {
            var carried = new FloatMap(_ground.Size);
            foreach (var (channel, discharge, delivery) in _channelDischarges)
                for (int i = 1; i < delivery; i++)
                    carried[channel.Route[i].x, channel.Route[i].y] += discharge;
            return carried;
        }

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
        /// <param name="transfers">The map's water transfers (transfers and channels), read afresh every tick, so changes to them need no new SurfaceWater; none if null.</param>
        /// <exception cref="ArgumentException">The maps differ in size, or are inconsistent as in WaterBodies.Find.</exception>
        public SurfaceWater(HeightMap ground, HeightMap filled, FlowDirections flow, FloatMap localDischarge, FloatMap precipitation, FloatMap temperature, GridScale scale, WaterTransfers transfers = null)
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
            _transfers = transfers;
            _bodyTransfers = new List<WaterTransfer>[bodyCount];
            for (int i = 0; i < bodyCount; i++) _bodyTransfers[i] = new List<WaterTransfer>();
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
        /// <exception cref="ArgumentOutOfRangeException">volume is negative, more than the body's capacity, or not a number.</exception>
        public void SetVolume(WaterBody body, double volume)
        {
            if (!(volume >= 0) || volume > body.Capacity)
                throw new ArgumentOutOfRangeException(nameof(volume), volume, $"A volume from 0 to the body's capacity, {body.Capacity} m3.");
            _volume[body.Id] = volume;
        }

        /// <summary>
        /// Adds water to the body, in cubic metres, however much it already holds: what it cannot hold spills from its
        /// spill vertex in the next tick. How water standing in a body before a change to the ground reaches the body
        /// that holds it after.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">volume is negative, infinite or not a number.</exception>
        public void PourIn(WaterBody body, double volume)
        {
            if (!(volume >= 0) || double.IsInfinity(volume))
                throw new ArgumentOutOfRangeException(nameof(volume), volume, "A finite volume of at least 0 m3.");
            _volume[body.Id] += volume;
        }

        /// <summary>
        /// Lets water flow on from vertex (vx, vy) over the next tick, in cubic metres, on top of its own source: how
        /// water that stood where no body holds it after a change to the ground runs off. Water released at a vertex in
        /// a body goes into the body.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">volume is negative, infinite or not a number.</exception>
        public void Release(int vx, int vy, double volume)
        {
            if (!(volume >= 0) || double.IsInfinity(volume))
                throw new ArgumentOutOfRangeException(nameof(volume), volume, "A finite volume of at least 0 m3.");
            _released[_ground.Index(vx, vy)] += volume;
        }

        /// <summary>The water released at vertex (vx, vy) that has not yet flowed on, in cubic metres.</summary>
        public double ReleasedAt(int vx, int vy) => _released[_ground.Index(vx, vy)];

        /// <summary>The water the transfer passed in the last tick, in m3/s, a mean over the tick; 0 for a transfer that passed
        /// none or is not on the map.</summary>
        public float DischargeOf(WaterTransfer transfer) => _transferDischarge.TryGetValue(transfer, out float discharge) ? discharge : 0f;

        /// <summary>
        /// Works out Discharge and OutflowLastTick for the water as it stands, without advancing it: every body keeps
        /// its volume, a full one passes on what reaches it less what its surface loses and its transfers draw, each transfer
        /// whose cutoff is below its body's level lets out its MaxDischarge, and released water shows with the discharge it
        /// will have in the next tick, though it stays waiting for that tick. So the rivers show at once after a change
        /// to the ground, before time moves on.
        /// </summary>
        public void UpdateDischarge() => Route(PassingBody, TickSeconds, false);

        /// <summary>Advances the water by TickSeconds, a season: Advance(TickSeconds).</summary>
        public void Tick() => Advance(TickSeconds);

        /// <summary>
        /// Advances the water by the given game time, in seconds; Tick advances it by a season, and shorter steps
        /// serve to check that against. Every vertex passes its own source and everything reaching it from upstream on
        /// downstream, so Discharge is the flow accumulation of the sources. A body instead takes in all that reaches
        /// its vertices, with rain minus evaporation in place of the runoff of those under water, and its transfers
        /// (WaterTransfer) let out up to their MaxDischarge, never the water below their sill or the water at their outlet. Its volume
        /// at the end is the one at which all that, over the area it then covers, balances, never below 0; what still
        /// exceeds its capacity flows on from its spill vertex. Transferred water flows on from their outlets within the
        /// same step, unless transfers make water go round in a circle; then a transfer whose outlet comes before its body in
        /// the drainage order sends its water on in the next. Water reaching a vertex that flows off the map leaves it
        /// (OutflowLastTick).
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">seconds is not more than 0, infinite or not a number.</exception>
        public void Advance(double seconds)
        {
            if (!(seconds > 0) || double.IsInfinity(seconds))
                throw new ArgumentOutOfRangeException(nameof(seconds), seconds, "A finite time of more than 0 s.");
            _transferDischarge.Clear();
            Route((body, reaching) => SolveBody(body, reaching, seconds), seconds, true);
        }

        /// <summary>
        /// Puts every body at its balance level, where what reaches it equals what its surface loses and its transfers
        /// draw, as if the water had run long enough to settle: the tick's own solve with no limit on its length. Full
        /// and spilling where even a full body takes in more than it loses, lower where the lake can spread until
        /// evaporation from its surface (or a transfer) takes all its inflow, and empty where even one tile of water loses
        /// more than reaches it. Bodies are settled from upstream down, so an upper body's overflow and its transfers'
        /// water count toward the ones below. Discharge, OutflowLastTick and DischargeOf then show that settled state.
        /// </summary>
        public void StartAtBalance()
        {
            _transferDischarge.Clear();
            Route((body, reaching) => SolveBody(body, reaching, double.PositiveInfinity), TickSeconds, false);
        }

        /// <summary>
        /// The depth of the water at every vertex in metres, from the current state; 0 where the ground is dry.
        /// In a body, its level less the ground. On a stream (at least StreamChannel.MinDischarge), the depth for its
        /// discharge (StreamChannel), shared with the vertices across its width on the same height step,
        /// its channel's floor. In a channel (Channel) whose bed is at or below the ground, the depth for what it
        /// carries, on its own vertices only; the ground under a raised bed stays dry. Where several give water, the deepest.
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

            foreach (var (channel, discharge, delivery) in _channelDischarges)
                for (int i = 1; i < delivery; i++)
                {
                    var (x, y) = channel.Route[i];
                    if (channel.Beds[i] > _ground[x, y]) continue;
                    depth[x, y] = Math.Max(depth[x, y], StreamChannel.DepthAt(discharge));
                }
            return depth;
        }

        /// <summary>
        /// Whether, with this transfer added to the map's transfers, water would go round in a circle: back to where the transfer took
        /// it.
        /// </summary>
        public bool WouldCircle(WaterTransfer transfer)
        {
            var links = new List<(int from, int to)>();
            if (_transfers != null)
                foreach (var other in _transfers.All)
                    if (TryLink(other, out var link)) links.Add(link);
            // A lake transferring into itself makes no link, but its water only comes straight back.
            if (!TryLink(transfer, out var added)) return Bodies.At(transfer.Inlet.x, transfer.Inlet.y) != null;
            links.Add(added);
            return !DrainageOrder.TryOf(_downstream, links, out _);
        }

        // Passes the water down the network over `seconds`, in drainage order with each open transfer's outlet after its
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
            GroupTransfers();
            _channelDischarges.Clear();
            _routeSeconds = seconds;
            _advancing = advancing;
            _transfersCircle = false;
            int[] order = _order;
            if (_transferLinks.Count > 0 && !DrainageOrder.TryOf(_downstream, _transferLinks, out order))
            {
                order = _order;
                _transfersCircle = true;
            }
            float outflow = 0f;

            foreach (int node in order)
            {
                float passing;
                if (node < _vertexCount)
                {
                    passing = _reaching[node];
                    if (_diversions.TryGetValue(node, out var channels)) passing = Divert(node, channels, passing);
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

        // Sorts the open transfers by the body their inlet lies in, or for a channel on a stream by its inlet's vertex, and
        // links each of those nodes to the transfers' outlets.
        private void GroupTransfers()
        {
            foreach (var list in _bodyTransfers) list.Clear();
            _diversions.Clear();
            _transferLinks.Clear();
            if (_transfers == null) return;
            foreach (var transfer in _transfers.All)
            {
                if (transfer.MaxDischarge <= 0f || !TryLink(transfer, out var link)) continue;
                _transferLinks.Add(link);
                var body = Bodies.At(transfer.Inlet.x, transfer.Inlet.y);
                if (body != null) _bodyTransfers[body.Id].Add(transfer);
                else
                {
                    if (!_diversions.TryGetValue(link.from, out var channels)) _diversions[link.from] = channels = new List<WaterTransfer>();
                    channels.Add(transfer);
                }
            }
        }

        // The link a transfer makes in the network, from the node it takes from to its outlet's vertex; false for one that
        // cannot pass water: a gate whose inlet lies in no body, or any whose outlet lies in the body it draws on, where
        // its water would only come straight back.
        private bool TryLink(WaterTransfer transfer, out (int from, int to) link)
        {
            var body = Bodies.At(transfer.Inlet.x, transfer.Inlet.y);
            var (x, y) = transfer.OutletAmong(Bodies);
            link = (body != null ? _vertexCount + body.Id : _ground.Index(transfer.Inlet.x, transfer.Inlet.y), _ground.Index(x, y));
            if (body == null) return transfer.DrawsFromStreams;
            return Bodies.At(x, y) != body;
        }

        // Takes each channel's share of what is passing a stream's vertex, in the order of WaterTransfers.All, and returns
        // what goes on down the stream. A lake at a channel's outlet standing above its sill lets nothing in.
        private float Divert(int node, List<WaterTransfer> channels, float passing)
        {
            _routingNode = node;
            foreach (var transfer in channels)
            {
                bool heldBack = TransferCutoff(transfer) > transfer.Sill * _scale.MetersPerHeightStep;
                float discharge = heldBack ? 0f : Math.Min(transfer.MaxDischarge, passing);
                passing -= discharge;
                Pass(transfer, discharge);
            }
            return passing;
        }

        // The transfer's cutoff: the level in metres, above height 0, below which it passes nothing, the higher of its sill
        // and the water at its outlet (the level of the body holding the outlet, or else the outlet's ground, if the
        // ground there holds this transfer back).
        private float TransferCutoff(WaterTransfer transfer)
        {
            var (x, y) = transfer.OutletAmong(Bodies);
            var below = Bodies.At(x, y);
            float outletWater = below != null ? LevelOf(below) : transfer.HeldBackByGround ? _ground[x, y] * _scale.MetersPerHeightStep : 0f;
            return Math.Max(transfer.Sill * _scale.MetersPerHeightStep, outletWater);
        }

        // Sends what a transfer passes, in m3/s, on from its outlet in the route under way: at once when the outlet comes
        // after the transfer's body in the order, as it always does unless transfers make water go round in a circle;
        // otherwise, when advancing, as water released there to flow in the next tick. With `record`, DischargeOf
        // shows it.
        private void Pass(WaterTransfer transfer, double discharge, bool record = true)
        {
            if (record) _transferDischarge[transfer] = (float)discharge;
            if (discharge <= 0) return;
            if (transfer is Channel channel) _channelDischarges.Add((channel, (float)discharge, channel.DeliveryIndex(Bodies)));
            var (x, y) = transfer.OutletAmong(Bodies);
            int outlet = _ground.Index(x, y);
            if (!_transfersCircle || _orderPosition[outlet] > _orderPosition[_routingNode]) _reaching[outlet] += (float)discharge;
            else if (_advancing) _released[outlet] += discharge * _routeSeconds;
        }

        // Solves for the body's volume after `seconds` (infinite to settle it) with `reaching` m3/s flowing in; lets its
        // transfers' water out and returns what it spills, in m3/s.
        private float SolveBody(WaterBody body, float reaching, double seconds)
        {
            // Along the body's volume, its net inflow is constant between breakpoints: the volumes at which the water
            // reaches another vertex's ground (which then evaporates) or a transfer's cutoff (which then draws). On each
            // stretch (low, high] the end volume, v0 + net * seconds, either lies within it or not, and since the net
            // inflow only falls as the volume rises, the first stretch whose end volume is not above it holds the
            // answer: within it, or at its low end when the water reaching that breakpoint is used up there. The volume
            // can never overshoot that balance, however long the step. A full step solves this exactly, without
            // iterating; settling is the same with no limit on the step's length.
            int id = body.Id;
            double v0 = _volume[id], capacity = body.Capacity;
            var change = _submergedChange[id];
            var groundVolume = _groundVolume[id];
            var transfers = _bodyTransfers[id];
            bool settle = double.IsPositiveInfinity(seconds);
            // The discharge in m3/s that, added to the net inflow over the step, ends it at volume x: the volume ends at or
            // below x when net + Toward(x) <= 0. With no limit on the step's length, any discharge goes on until it is 0.
            double Toward(double x) => settle ? 0 : (v0 - x) / seconds;
            SetCutoffs(body, transfers);

            double low = 0, below = reaching, drawn = 0;
            int k = 0;
            double volume, share;
            byte sharing;
            while (true)
            {
                // Bring in the vertices and transfers the water covers just above `low`.
                while (k < groundVolume.Length && groundVolume[k] <= low) k++;
                for (int g = 0; g < transfers.Count; g++)
                {
                    if (_transferState[g] == AtCutoff) _transferState[g] = Above;
                    if (_transferState[g] == Dry && _cutoffVolume[g] <= low && _cutoffVolume[g] < capacity)
                    {
                        _transferState[g] = AtCutoff;
                        drawn += transfers[g].MaxDischarge;
                    }
                }
                double net = reaching + change[k] - drawn;
                double high = k < groundVolume.Length ? Math.Min(capacity, groundVolume[k]) : capacity;
                for (int g = 0; g < transfers.Count; g++)
                    if (_transferState[g] == Dry && _cutoffVolume[g] < high) high = _cutoffVolume[g];

                if (net + Toward(low) <= 0)
                {
                    // It stops at `low`: the water still arriving there goes to the transfers whose cutoff is at this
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
                    // Full: what it takes in beyond that goes first to the transfers whose cutoff is at or above the spill
                    // level, then over the spill point.
                    volume = capacity;
                    sharing = Dry;
                    share = net + Toward(capacity);
                    break;
                }
                below = net;
                low = high;
            }

            double left = LetOut(transfers, sharing, share);
            _volume[id] = volume;
            _spill[id] = volume >= capacity ? (float)Math.Max(0, left) : 0f;
            return _spill[id];
        }

        // Works out each of the body's transfers' cutoff as the body's volume (_cutoffVolume), and marks every transfer Dry.
        private void SetCutoffs(WaterBody body, List<WaterTransfer> transfers)
        {
            if (_cutoffVolume.Length < transfers.Count)
            {
                _cutoffVolume = new double[transfers.Count];
                _transferState = new byte[transfers.Count];
            }
            for (int g = 0; g < transfers.Count; g++)
            {
                // VolumeAt runs on past the capacity, so a cutoff above the spill level counts as the spill level: such
                // a transfer draws only on the overflow.
                _cutoffVolume[g] = body.VolumeAt(Math.Min(TransferCutoff(transfers[g]), body.SpillLevelMeters));
                _transferState[g] = Dry;
            }
        }

        // Lets the body's transfers' water out, by where the water stands against each (_transferState): a transfer it stands above
        // passes its MaxDischarge and one it stands below nothing, except that the transfers in state `sharing` share `share` m3/s,
        // each up to its MaxDischarge, in the order of WaterTransfers.All. Returns what is left of `share`.
        private double LetOut(List<WaterTransfer> transfers, byte sharing, double share)
        {
            for (int g = 0; g < transfers.Count; g++)
            {
                double discharge;
                if (_transferState[g] == sharing)
                {
                    discharge = Math.Max(0, Math.Min(transfers[g].MaxDischarge, share));
                    share -= discharge;
                }
                else discharge = _transferState[g] == Dry ? 0 : transfers[g].MaxDischarge;
                Pass(transfers[g], discharge);
            }
            return share;
        }

        // What the body passes on while it keeps its volume: what reaches it less what its surface loses and its
        // transfers draw, once full. Each transfer whose cutoff is below the body's level lets out its MaxDischarge.
        private float PassingBody(WaterBody body, float reaching)
        {
            int id = body.Id;
            float level = LevelOf(body);
            double net = reaching + _submergedChange[id][body.SubmergedCount(level)];
            foreach (var transfer in _bodyTransfers[id])
            {
                if (TransferCutoff(transfer) >= level) continue;
                net -= transfer.MaxDischarge;
                Pass(transfer, transfer.MaxDischarge, false);
            }
            if (_volume[id] < body.Capacity) return 0f;
            return (float)Math.Max(0, net);
        }
    }
}
