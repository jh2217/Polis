using System;
using System.Collections.Generic;
using System.Linq;
using Polis.Sim.Edits;
using Polis.Sim.Grids;
using Polis.Sim.Hydrology;
using Polis.Sim.Water;

namespace Polis.Sim.City
{
    /// <summary>
    /// The water on a city map: its rivers, streams and lakes, at the city's scale. Starts settled, with every lake
    /// at its balance level and the rivers carrying their discharge, or with every lake empty; each Tick advances it by
    /// a season of game time (SurfaceWater.TickSeconds). The ground is the generated terrain with the player's edits
    /// (Edits) applied; after changing them, Recompute. An edit changes the ground at once but not the water: it stays as
    /// the last Tick left it, and follows the new ground at the next Tick. So nothing about the water changes while time
    /// stands still, and an edit taken back before the next Tick leaves no trace. Water transfers (Transfers) are what the player builds to move water: gates let it out of the
    /// lakes; changes to them take effect from the next Tick, with no Recompute. Canals (Canal) are walled channels: their
    /// beds are cut into Ground but not into the ground the water drains over, and their water follows the same rule of
    /// ground at once, water at the next Tick.
    /// </summary>
    public sealed class CityWater
    {
        private readonly List<Dam> _dams = new List<Dam>();
        private readonly List<Canal> _canals = new List<Canal>();
        private SurfaceWater _water;
        // Ground as of the last Tick, which the water is drawn on.
        private HeightMap _waterGround;
        // The ground the water drains over as of the last Recompute (the terrain with the dams; canals are not cut into
        // it), and the one _water was built on.
        private HeightMap _drainageGround;
        private HeightMap _waterDrainageGround;
        // The static drainage of _drainageGround.
        private FlowDirections _flow;
        private FloatMap _drainageDischarge;
        // The drainage of _drainageGround, when it is not yet the ground of _water; null when it is.
        private CityHydrology.Result _pending;

        /// <summary>The map the water lies on.</summary>
        public CityMapState Map { get; }

        /// <summary>The ground as of the last Recompute, in height steps: the terrain with the edits applied and the canals' beds cut. The water lies on it from the next Tick (WaterGround).</summary>
        public HeightMap Ground { get; private set; }

        /// <summary>The ground the water lies on, in height steps: Ground as of the last Tick, so it differs from Ground between an edit and the next Tick. Draw the water on this.</summary>
        public HeightMap WaterGround => _waterGround;

        /// <summary>
        /// The ground the water drains over (Ground without the canals' cuts) with every depression filled to the level at
        /// which it overflows, as of the last Recompute, in height steps. Where it is above Ground, away from canals, a
        /// lake could stand.
        /// </summary>
        public HeightMap Filled { get; private set; }

        /// <summary>The highest vertex of Ground, in height steps above the map's lowest possible ground; 0 on flat ground at the bottom.</summary>
        public int MaxHeight { get; private set; }

        /// <summary>Raised at the end of Recompute, when Ground, Filled and the drainage may have changed.</summary>
        public event Action Recomputed;

        /// <summary>The player's changes to the ground's height; the water sees them after Recompute.</summary>
        internal GroundEdits Edits { get; } = new GroundEdits();

        /// <summary>The map's gates and canal channels; the water follows changes to them from the next Tick, with no Recompute.</summary>
        internal WaterTransfers Transfers { get; }

        /// <summary>The canals built, oldest first.</summary>
        internal IReadOnlyList<Canal> Canals => _canals;

        /// <summary>The surface water itself, as of the last Tick (it lies on WaterGround).</summary>
        internal SurfaceWater Surface => _water;

        /// <summary>
        /// The water of a newly generated map. Settled, every lake stands at its balance level, as if the water had
        /// run long enough to settle; otherwise every lake starts empty, and the rivers flow at once but stop at the
        /// first lake on their way, which fills over the seasons that follow.
        /// </summary>
        /// <exception cref="ArgumentNullException">map is null.</exception>
        public CityWater(CityMapState map, bool settled = true)
        {
            Map = map ?? throw new ArgumentNullException(nameof(map));
            Transfers = new WaterTransfers(map.Size);
            Ground = map.Heights;
            _waterGround = map.Heights;
            _drainageGround = map.Heights;
            _waterDrainageGround = map.Heights;
            _flow = map.Flow;
            _drainageDischarge = map.Discharge;
            Filled = map.FilledHeights;
            MaxHeight = map.MaxHeight;
            _water = WaterOn(map.Heights, map.FilledHeights, map.Flow);
            if (settled) _water.StartAtBalance();
            else _water.UpdateDischarge();
        }

        /// <summary>
        /// Advances the water by a season of game time (SurfaceWater.TickSeconds). If the ground has been edited since the
        /// last Tick, the water first moves onto the new ground: water standing at a vertex goes into the new body that
        /// holds that vertex, however much that body can hold, so a body that holds less than before (a dam lowered) spills
        /// the rest within the tick; water at a vertex no body holds any more flows on from there during it. No water is lost
        /// or made. The reservoir of a dam then fills during this tick like any lake, and the rivers carry what it spills.
        /// </summary>
        public void Tick()
        {
            if (_pending != null) FollowEdits();
            _waterGround = Ground;
            _water.Tick();
        }

        /// <summary>The dams built, oldest first.</summary>
        public IReadOnlyList<Dam> Dams => _dams;

        /// <summary>Whether a dam from start to end with the given crest can be built on the ground now, and if not, why.</summary>
        public DamProblem CheckDam((int x, int y) start, (int x, int y) end, int crest)
        {
            var problem = Dam.Check(_drainageGround, start, end, crest);
            if (problem != DamProblem.None) return problem;
            var line = new HashSet<(int x, int y)>(GridPaths.Line(start, end));
            return _canals.Any(c => c.Path.Any(line.Contains)) ? DamProblem.CrossesCanal : DamProblem.None;
        }

        /// <summary>
        /// What a dam from start to end with the given crest would flood, without building it: where its building would
        /// raise Filled above the ground. Changes nothing. The same pit filling as building it, so the two agree.
        /// </summary>
        /// <exception cref="ArgumentException">The dam cannot be built there (CheckDam); the message says why.</exception>
        public DamFlood PreviewDam((int x, int y) start, (int x, int y) end, int crest)
        {
            RequireBuildable(start, end, crest);
            var ground = _drainageGround.Copy();
            new Dam(start, end, crest).Edit.ApplyTo(ground);
            var filled = CityHydrology.Filling(Map.Heights, ground, Map.RiverCourse).filled;

            var surface = new FloatMap(Map.Size);
            var depth = new FloatMap(Map.Size);
            bool floods = false;
            for (int i = 0; i < surface.Data.Length; i++)
            {
                // Only where the level rises: lakes the dam leaves as they were are not its doing.
                bool flooded = filled.Data[i] > Filled.Data[i] && filled.Data[i] > ground.Data[i];
                floods |= flooded;
                surface.Data[i] = flooded ? filled.Data[i] : ground.Data[i];
                depth.Data[i] = flooded ? (filled.Data[i] - ground.Data[i]) * CityScale.MetersPerHeightStep : 0f;
            }
            return new DamFlood(ground, surface, depth, floods);
        }

        /// <summary>
        /// Builds a dam: raises the line of vertices from start to end to `crest` height steps where it is lower
        /// (Recompute); the water follows at the next Tick.
        /// </summary>
        /// <exception cref="ArgumentException">The dam cannot be built there (CheckDam); the message says why.</exception>
        public Dam AddDam((int x, int y) start, (int x, int y) end, int crest)
        {
            RequireBuildable(start, end, crest);
            var dam = new Dam(start, end, crest);
            Edits.Add(dam.Edit);
            _dams.Add(dam);
            Recompute();
            return dam;
        }

        /// <summary>Takes a dam down, bringing the ground back as it would be without it (Recompute); before the next Tick this leaves the water exactly as it was. False, and nothing changes, if it is not standing.</summary>
        public bool RemoveDam(Dam dam)
        {
            if (!_dams.Remove(dam)) return false;
            Edits.Remove(dam.Edit);
            Recompute();
            return true;
        }

        /// <summary>Whether a canal along path with the given drops can be built now, and if not, why (Canal.Check).</summary>
        internal CanalProblem CheckCanal(IReadOnlyList<(int x, int y)> path, IReadOnlyList<(int point, int steps)> drops = null)
        {
            // The lakes as they will be at the next Tick, which is when the canal first carries water.
            var network = _pending != null ? WaterOn(_drainageGround, _pending.Filled, _pending.Flow) : _water;
            return Canal.Check(_drainageGround, path, drops, network, _flow, _drainageDischarge, Map.RiverCourse, _dams, _canals);
        }

        /// <summary>
        /// Builds a canal along path, its bed dropping where drops says, taking up to maxDischarge m3/s: cuts its bed into Ground
        /// (Recompute); it carries water from the next Tick.
        /// </summary>
        /// <exception cref="ArgumentException">The canal cannot be built there (CheckCanal); the message says why.</exception>
        /// <exception cref="ArgumentOutOfRangeException">maxDischarge is negative, infinite or not a number.</exception>
        internal Canal AddCanal(IReadOnlyList<(int x, int y)> path, float maxDischarge, IReadOnlyList<(int point, int steps)> drops = null)
        {
            var problem = CheckCanal(path, drops);
            if (problem != CanalProblem.None) throw new ArgumentException($"A canal cannot be built there: {problem}.");
            var canal = new Canal(path, drops, Canal.BedsFor(_drainageGround, path, drops), maxDischarge);
            Transfers.Add(canal.Channel);
            _canals.Add(canal);
            Recompute();
            return canal;
        }

        /// <summary>Fills a canal in (Recompute); before the next Tick this leaves the water exactly as it was. False, and nothing changes, if it is not there.</summary>
        internal bool RemoveCanal(Canal canal)
        {
            if (!_canals.Remove(canal)) return false;
            Transfers.Remove(canal.Channel);
            Recompute();
            return true;
        }

        /// <summary>
        /// The water flowing through every vertex in cubic metres per second as of the last Tick: the
        /// sources gathered along the drainage, with each lake passing on only what spills. An edit to the ground does not
        /// change it until the next Tick. It includes what canals carry along their routes. The map may be the water's own,
        /// rewritten by every Tick, so read it at once or copy it.
        /// </summary>
        public FloatMap Discharge()
        {
            var channels = _water.ChannelDischarge();
            if (channels.Data.All(q => q == 0f)) return _water.Discharge;
            for (int i = 0; i < channels.Data.Length; i++) channels.Data[i] += _water.Discharge.Data[i];
            return channels;
        }

        /// <summary>The width in metres of the stream, river or canal's water at every vertex, or 0 where none runs; follows Discharge.</summary>
        public FloatMap StreamWidth() => StreamChannel.WidthOf(Discharge());

        /// <summary>
        /// Brings Ground, Filled and MaxHeight up to date with Edits and the canals: works the pit filling and drainage out
        /// again on the new effective ground (CityHydrology), and cuts the canals' beds into Ground. The water itself does not change until the next Tick (Tick), so that nothing about
        /// it moves while time stands still; if the ground is back to what the water lies on, there is nothing left to follow.
        /// </summary>
        internal void Recompute()
        {
            _drainageGround = Edits.Applied(Map.Heights);
            var hydrology = CityHydrology.Of(Map.Heights, _drainageGround, Map.RiverCourse, Map.LocalDischarge);
            Filled = hydrology.Filled;
            _flow = hydrology.Flow;
            _drainageDischarge = hydrology.Discharge;
            var ground = _drainageGround.Copy();
            foreach (var canal in _canals) canal.CutInto(ground);
            Ground = ground;
            MaxHeight = Ground.Data.Max();
            _pending = _drainageGround.Data.SequenceEqual(_waterDrainageGround.Data) ? null : hydrology;
            Recomputed?.Invoke();
        }

        /// <summary>The depth of the water at every vertex in metres; 0 where the ground is dry, as of the last Tick.</summary>
        public FloatMap Depth() => _water.Depth();

        /// <summary>
        /// The height of the water's surface at every vertex, in height steps (CityScale.MetersPerHeightStep) above the
        /// map's lowest possible ground, with a fraction for the depth: the height of WaterGround where it is dry. In a
        /// lake the depth stands on the lake's own ground, even where a canal's bed is cut into WaterGround.
        /// </summary>
        public FloatMap SurfaceHeight()
        {
            var depth = _water.Depth();
            var surface = new FloatMap(Map.Size);
            var vertices = _waterGround.VertexSize;
            for (int y = 0; y < vertices.Y; y++)
            for (int x = 0; x < vertices.X; x++)
            {
                var ground = _water.Bodies.At(x, y) != null && depth[x, y] > 0f ? _waterDrainageGround : _waterGround;
                surface[x, y] = ground[x, y] + depth[x, y] / CityScale.MetersPerHeightStep;
            }
            return surface;
        }

        private void RequireBuildable((int x, int y) start, (int x, int y) end, int crest)
        {
            var problem = CheckDam(start, end, crest);
            if (problem != DamProblem.None) throw new ArgumentException($"A dam cannot be built there: {problem}.");
        }

        // Moves the water onto the new drainage ground, the one Recompute last worked out (_pending): new bodies on it, and the water
        // standing in the old bodies poured into them.
        private void FollowEdits()
        {
            var old = _water;
            var oldGround = _waterDrainageGround;
            var hydrology = _pending;
            var water = WaterOn(_drainageGround, hydrology.Filled, hydrology.Flow);

            foreach (var body in old.Bodies.All)
            {
                // The water the body holds, shared among its vertices by how deep each stands under its level, so the
                // shares add up to exactly the volume; anything held beyond the capacity, waiting to spill, spills.
                double volume = old.VolumeOf(body);
                double within = Math.Min(volume, body.Capacity);
                float level = old.LevelOf(body);
                double totalDepth = 0;
                foreach (var (x, y) in body.Vertices)
                    totalDepth += Math.Max(0f, level - oldGround[x, y] * CityScale.MetersPerHeightStep);
                if (totalDepth > 0)
                    foreach (var (x, y) in body.Vertices)
                    {
                        double share = within * Math.Max(0f, level - oldGround[x, y] * CityScale.MetersPerHeightStep) / totalDepth;
                        if (share <= 0) continue;
                        var holder = water.Bodies.At(x, y);
                        if (holder != null) water.PourIn(holder, share);
                        else water.Release(x, y, share);
                    }
                else if (within > 0)
                {
                    var (lx, ly) = body.Vertices[0];
                    var holder = water.Bodies.At(lx, ly);
                    if (holder != null) water.PourIn(holder, within);
                    else water.Release(lx, ly, within);
                }
                if (volume > within) water.Release(body.SpillVertex.x, body.SpillVertex.y, volume - within);
            }
            var vertices = _drainageGround.VertexSize;
            for (int y = 0; y < vertices.Y; y++)
            for (int x = 0; x < vertices.X; x++)
            {
                double released = old.ReleasedAt(x, y);
                if (released > 0) water.Release(x, y, released);
            }

            _water = water;
            _waterDrainageGround = _drainageGround;
            _pending = null;
        }

        // New, empty surface water on the given ground and its drainage. Everything else it takes (the map's sources,
        // its climate, the city's scale and the water transfers) is the same for every ground, so it is set in this one place.
        private SurfaceWater WaterOn(HeightMap ground, HeightMap filled, FlowDirections flow) =>
            new SurfaceWater(ground, filled, flow, Map.LocalDischarge, Map.Precipitation, Map.Temperature, CityScale.Grid, Transfers);
    }
}
