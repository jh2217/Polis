# Hydrology-Focused City Builder: Design Notes and MVP Build Plan

*A self-contained summary of the design decisions, architecture, and build order for a tile-based city builder (Age of Empires scale) where water is the central system. Written for readers with no prior context.*

---

## 1. The idea in one paragraph

A tile-based city builder at roughly Age of Empires map scale (about 120×120 to 250×250 tiles) in which **hydrology is the core mechanic**. Streams, lakes, and underground water respond realistically to terrain elevation. Players irrigate with canals, build dams, dig wells, and live with the consequences: over-irrigating upstream starves downstream farms, over-pumping dries neighboring wells, and polluting upstream poisons downstream water. Most of the "interesting decisions" are meant to come from the water system rather than from art or content volume.

## 2. Scope decisions already made

| Question | Decision | Why |
|---|---|---|
| Rendering | 3D engine, constrained isometric-style camera | Free depth sorting, free camera rotation, lighting for free; the genre standard today |
| Terrain data | Heightmap (one elevation per tile), not voxels | Every algorithm in this plan assumes it; voxels are a much bigger project |
| Underground | 2–4 discrete 2D layers (aquifers), not a voxel underground | Gives real groundwater behavior at near-heightmap cost |
| Underground construction (pipes, tunnels, basements) | **Out of MVP, door left open** | Biggest scope item, most separable from the hydrology work |
| Major rivers too wide to cross the city map with land on both banks (Amazon scale) | **Out of MVP, door left open** | The major river crosses the map from edge to edge; past roughly 500 m³/s on a 1.28 km map its channel and floodplain fill most of the map. Riverside sites, with the river along one edge and the city on one bank, would bring them in |
| Sewage | Abstract: coverage-radius treatment plus a pollution field | Keeps "upstream pollution poisons downstream wells" without a pipe-network simulation |
| Surface water | Discharge on the static drainage network, plus water bodies (lakes, reservoirs) that store a volume; no per-vertex flow simulation | Every promise in section 1 is about how much water ends up where over seasons and years. A per-vertex simulation spends its cost on movements too fast to see at that scale: the prototype needed about 400,000 ticks to fill one river |
| Irrigation | Surface canals routed through the drainage network | Needs no underground construction |
| Engine | **Unity 6 with C#** (Godot 4 is a viable alternative) | Strong precedent for this genre, good simulation tooling |
| Architecture | Simulation lives in an engine-independent library | Headless testing and engine portability |
| Map scale | One tile is 10 m (one cottage with its plot); a height step is 2 m; a tile rising more than 10 m across is a cliff | A city map is a few km across; every slope is at least one 2 m step (a 20% grade), so it reads as a slope from the angled camera. Gentle real slopes become small terraces, which is the expected stylized look |
| Climate | Two maps: a coarse **world map** computes climate; the **city map** takes one regional climate from its site | At a few km, real climate barely varies (one region, about 1 °C across the relief); rain shadows and coast-to-interior gradients belong at world scale, as in Dwarf Fortress and RimWorld |

## 3. System design

### 3.0 World map and city map

The game has two maps. The **world map** is coarse (each tile stands for a large area) and exists to pick a site and give it a climate. The **city map** is where the player builds, at 10 m tiles. The world map is not built yet; the city map is built first and takes its regional climate as settings until then.

| Algorithm | World map | City map |
|---|---|---|
| Fractal noise, redistribution curve, flatness field (3.1) | Continents and mountain ranges | Hills and plains |
| Thermal and hydraulic erosion (3.1, 3.2) | Yes | Yes |
| Pit filling, D4 flow direction, flow accumulation, river extraction, drainage basins (3.2) | Major rivers | Streams, and rivers entering from the map edge |
| Validity check and reroll (3.2) | Is there a habitable site? | Is there a usable river and enough flat land? |
| Whittaker biome lookup (3.1) | From the computed climate fields | From the regional climate plus local wetness |
| Wind-sweep climate with rain shadows (`rainfall-simulation-sweep-design.md`), latitude, sea level and coastlines | Yes | No |
| Site selection, producing the city map's regional climate and river inflow | Yes | No |
| Surface water, groundwater, player water tools, irrigation, sewage, economy (3.3 to 3.7) | No | Yes |
| Camera, X-ray, overlays (3.8) | Simple top-down view | Yes |

**Shared algorithms do not assume the city's scale.** The algorithms in both columns work in tiles and height steps. Anything that needs metres (tile size, height step, a slope threshold) takes the scale as a parameter instead of reading the city map's scale directly, so the world map can reuse them.

**The world map feeds the city map.** The site's climate becomes the city map's regional climate settings, the site's elevation above sea level sets how high the city map's lowest ground lies (so a mountain valley is colder than a coastal plain with the same terrain), and a large river crossing the site enters the city map at an edge with a given flow, so city hydrology takes edge inflow as an input.

### 3.1 Terrain generation (runs once, at map creation)

The goal is varied land (mountains, plains, valleys, deserts, wetlands), not one uniform eroded mountain range.

**Elevation.** Multi-octave coherent noise (Perlin or Simplex, fractal Brownian motion) gives the base heightmap. A redistribution curve (a power function or custom spline) compresses the middle of the range so most land sits at a comfortable plains elevation with occasional peaks and basins.

**Plains.** Generate a second, low-frequency "flatness/roughness" noise field. Use it to scale down the high-frequency octaves where it is high. This is the same principle Minecraft 1.18 uses: a separate field controls how much detail is allowed through, rather than smoothing elevation after the fact. Thermal erosion (material slumping off slopes steeper than a threshold) can clean up leftover bumps.

**Rock hardness.** A third field records how hard the ground is to wear away, at every vertex. Real landscapes are shaped by it: soft rock wears down into valleys and hard rock stands up as ridges, cliffs and outcrops, and soil is thin on hard steep ground and deep where material settles. It comes in patches and, where rock lies in tilted layers, in bands worn into parallel ridges and valleys. Erosion, the major river's valley, soil depth and groundwater all read the same field, so they agree about where the rock is.

**Feature sizes in metres.** Hill spacing and plain size are given in metres, not per map width, so a larger map shows more land at the same scale instead of the same land stretched.

**Climate on the city map.** Temperature is the region's sea-level temperature cooled with height by the standard lapse rate (6.5 °C per km); there is no temperature noise, since real local differences at this scale come from terrain, water and vegetation. Precipitation is the region's annual amount (mm per year) everywhere on the map, and surface humidity is the region's air humidity read against each vertex's ground temperature. Biome indices use fixed scales, the same for every map.

**Biomes.** Do not derive biome from elevation alone. Classify biome with a Whittaker-style 2D lookup (temperature vs. moisture). On the world map, temperature and rainfall fields come from the climate model, including a rain-shadow pass that walks the prevailing wind and dries the leeward side of tall terrain, so deserts appear behind mountains for a physical reason (`rainfall-simulation-sweep-design.md`). On the city map the regional climate is one point on the diagram, and variety within the map comes from local wetness (river banks, floodplains, a shallow water table, marshes) and slope. Dwarf Fortress takes a similar multi-field approach (separate elevation, rainfall, temperature, drainage, and other fields), and rejects and regenerates worlds that fail the player's constraints.

### 3.2 Static hydrology (also at map creation)

0. **Major river.** A river fed from beyond the map: on the city map from the world map's site, until then a regional setting (its inflow in m³/s and the edges it enters and leaves by). It is laid out and carved before the terrain is rounded to height steps.
   - **Entry and exit:** at the lowest ground in the middle of the two edges.
   - **Valley line** (the course without its meanders): the cheapest route between entry and exit across the smoothed terrain. Each metre of height to cut through makes a step costlier, so the valley bends around hills and runs through low ground. How hard the ground is to cut also varies in patches about 200 m across, as rock does, so a valley bends even across level ground.
   - **Confinement:** each point of the valley line records how confined the valley is, from open lowland to a cut through high ground, by the smoothed ground's height above the lowest along the valley (fully confined at 20 m).
   - **Meanders:** the course swings left and right across the valley line in turn, with a wavelength of about 11 channel widths. No two bends are alike: each apex comes about half a wavelength after the last, give or take, so bends are 7 to 15 channel widths apart as in real rivers; each swings out by its own amount, anywhere up to the full swing, so the river runs almost straight for a stretch now and then; and the course curves smoothly from one apex to the next. It reaches its full swing within a quarter of a wavelength of the straight run in from each edge, and swings less where the valley is confined (by the share 1 − confinement², so only a fully confined river runs straight).
   - **Floodplain:** flat, and always wide enough to hold the meander belt. Broad where the valley is open (two channel widths beyond the belt on each side), narrowing to half a channel width beside the channel where it is confined. Both are stylistic choices, not measurements; a regional setting for how broad valleys are can come later.
   - **Channel:** winds along the meandering course, as wide as the river and one height step below the floodplain.
   - **Valley sides:** the ground itself cut down, lowered to the floodplain at its edge and less and less farther out, so nearby hills keep their shape. They flare out at the foot and round off at the top, averaging about 22° where the valley is confined and 7° where it is open (stylistic choices within what real valleys show). Each side reaches as far as the land beside it stands high; where a hill still rises faster than that, the cut settles to about 31°, the slope loose ground holds, so the carving adds no cliffs.
   - **Bed:** falls gently down the valley (about 0.5 m per km) and lies low enough that the floodplain is nowhere above the ground along the course, so the river cuts through high ground. Where the fall adds up to less than one height step across the map, the floodplain is placed in the middle of a step, so it rounds to one level instead of splitting at a straight line across the valley. The carving's depth does not yet depend on the river's discharge (see build step 17); erosion runs after the carving and can soften it.
   - **After rounding:** a river vertex left a step above the one before it is lowered, so the bed never rises toward the exit; the channel itself stays flat.
   - **Water:** pit filling treats the river's vertices as outlets, like the map edge, and flow routing sends the river's water along its course, and level ground beside it, such as the channel floor, into it.
1. **Pit filling.** Noise terrain has many tiny local minima where flow would stop. Fill them (priority-flood or similar) so every vertex drains somewhere. Heights are whole 2 m steps, so the terrain has large flats (terraces, and the filled pits themselves) with no downhill direction; resolve flow across flats (priority-flood with flat resolution, or a tiny epsilon gradient toward the flat's outlet) so water still leaves them.
2. **D4 flow direction.** Each vertex points to its lowest neighbor among the 4 straight ones (east, north, west, south); on a flat, to a neighbor one step closer to where the flat drops away. Ties between equally good neighbors are broken by a hash of the position, so water favors no direction across the map. Water moves between the same 4 neighbors in every step (pit filling, routing, the surface water network), so a river is always connected along tile sides; a diagonal gap between two high vertices does not let water through.
3. **Flow accumulation.** Add up the discharge (m³/s) draining through each vertex (process in topological order, not recursively). Each vertex contributes the runoff of one tile of land around it: precipitation minus evaporation, from Turc's formula with the vertex's temperature, so a dry or hot region gathers little water and a wet or cold one a lot. A major river entering at a map edge adds its inflow at the entry vertex, so it and the local streams share one discharge field. A stream runs where discharge reaches that of a brook flowing all year (about 1 L/s, a fixed physical threshold); its width grows with the square root of discharge (about 5 m at 1 m³/s).
4. **Erosion.** Droplet-based hydraulic erosion (droplets pick up sediment when fast and deposit it when slow) carves valleys along the flow paths. Re-run flow routing afterward.
5. **Drainage basin IDs.** Flood-fill backward from each river mouth so every tile knows which watershed it belongs to.
6. **Validity check.** Reject and reroll seeds without a usable river, enough flat land, or a reasonable biome mix.

### 3.3 Surface water (runs every water tick)

Rivers and streams are discharge flowing along the static drainage network (3.2); standing water lives in water bodies that store a volume. Nothing moves water between individual vertices tick by tick.

- **Water tick:** a season of game time, a quarter of a year.
  - What the player decides (building a dam, opening a gate, digging a canal) plays out over seasons and years, and so does what matters to a pre-industrial economy: spring floods, summer low water, irrigation, frozen mills. A tick is cheap at any length (on the scene's map, about 0.1 ms whether it stands for an hour or a season), so the season is chosen for gameplay, not cost.
  - Everything fast settles well within a season: water crosses a city map of a few km in minutes, a reservoir on the major river fills in hours (about 5 h for 340,000 m³ at 20 m³/s), and a small hollow in days to weeks. So the rivers carry no water over from one tick to the next, and all water passes within the tick in drainage order, including what bodies spill and gates release.
  - Only water bodies (and groundwater, 3.4) store water between ticks, and only the slow ones change visibly from season to season: the larger lakes take decades to fill from their catchments, and dry basins never fill.
  - Each season can later carry its own weather (step 57); until then, all four use the annual means.
- **The network:** the flow directions from 3.2 lead every vertex to the map's edge or the major river. Discharge at each vertex is flow accumulation (3.2) of the tick's sources: each vertex's runoff (scaled by the current weather, see build step 57) and the major river's inflow at its entry. Groundwater exchange (3.4) adds to or takes from it. Mass is conserved because each vertex passes all of its water to exactly one downstream neighbor, or into a water body.
- **Water bodies:** every closed hollow that pit filling finds, and every reservoir a dam creates (3.5), is a water body. It has:
  - its vertices (the ground below its spill level);
  - its spill point (where it overflows);
  - a curve from stored volume to water level, from the ground beneath it.
- **Each water tick,** a body's volume at the season's end is solved for, not stepped forward:
  - The end volume is the one at which what the body started with, plus the season's inflow, less the season's evaporation from the area it covers *at that volume* (the open-water rate times that area) and what its gates pass (3.5), comes out the same. Evaporation only grows as the lake spreads, so that volume is unique. The net inflow only changes where the water reaches another vertex's ground or a gate's floor, so walking up those volumes finds it exactly, without iterating. Its level follows from the curve.
  - If even a full body would gain, it ends the season full, and the excess flows out at its spill point into the network within the tick.
  - A body that fills within a season ends it at its steady state; one that takes years moves the right way each season, without overshooting, however long the tick. Stepping the volume forward instead (the season's inflow less the evaporation over the area at its start) overshoots a lake whose area changes much within the step: on the scene's map, 10 of 60 bodies swung up and down instead of settling, and 31 in a semi-arid climate.
  - Until a body is full nothing passes downstream, so a reservoir that takes years to fill starves the river below it meanwhile; one on the major river fills within its first season.
  - Smaller hollows inside a larger one share its single level, a simplification.
- **Water depth at every vertex,** for gameplay and rendering:
  - in a water body, its level minus the ground;
  - on a stream or river, a depth that grows with discharge (a rating curve: about 0.3 m × Q^0.4, so 1 m at 20 m³/s, matching the stream width in 3.2 to a flow speed typical of real rivers), shared across the stream's width on its channel's floor;
  - elsewhere, dry.
- **Water per tile:** gameplay that works per tile (flooding, buildings, farms, wells) reads a tile's water from its four corners through one shared helper, for example the corners' mean depth, or flooded where any corner is wet.
  - The helper sorts water into depth classes, with their thresholds set where the first gameplay that reads them is built: dry; wet (standing water a few cm deep: puddled, waterlogged ground, but no open water); shallow (wadeable); deep (stops carts and people, at about 0.5–1 m); navigable (boats, fishing and mills, at about 1 m and more).
  - The wet class matters because the ground comes in flat 2 m steps: a model terrace under millimetres of water stands for a real flat that is partly puddled and partly just above the water. The water balance counts it as lake, and rightly: its wide surface evaporates, which slows the lake's rise while it crosses the terrace.
  - These classes describe the water standing there this season, not the land. Marsh is a state of the land, from how often and how long the ground has been wet over recent years (3.6), not from one season's depth.
  - The views draw from the same classes, so what is drawn and what is played agree: the wet class as dark, wet ground (a tint on the terrain), only the deeper classes as water, with a shoreline and foam; and marsh as land cover, from 3.6.
- **Floods:** when discharge exceeds what the channel holds, the river's level from its rating curve rises above the floodplain. The flood covers the ground below that level that is connected to the channel. At its usual discharge the major river stays below its banks (about 1 m deep in a channel one 2 m step deep), so floods come with the flood events of build step 57.
- **Changes:** when the ground changes (a dam, a canal, terraforming, 3.5), flow directions, water bodies and accumulation are recomputed. The whole map takes milliseconds, so recompute all of it; limit it to the area downstream of the change only if profiling asks.
- **What this model does not do:**
  - Water has no travel time or momentum: there is no flood wave running down the valley, no dam-break surge, and no water spreading over land outside channels and water bodies.
  - Nothing faster than a season shows: a reservoir that fills in hours shows full at the next season, and a flood is a season's peak (step 57), not a wave. Checked against an hourly tick on the scene's map, from empty over 30 years in the default and a semi-arid climate: every lake's level at every season's end came within 5 cm (17 cm with yearly ticks).
- **Optional upgrade:** a dynamic shallow-water simulation (a discharge per link with inertia and bed friction, as in the local inertial scheme of Bates et al. 2010), run only around a flood or dam break while it lasts.

### 3.4 Groundwater (slow tick)

- Model the **water table as an elevation field**, like terrain but underground. Initialize it as a heavily smoothed copy of the terrain, offset downward.
- Update it slowly, by diffusion or relaxation: once per water tick (a season), in several shorter steps within it if the diffusion needs them to stay stable.
- **Recharge:** rain and surface water raise it. **Extraction:** wells lower it, creating a local drawdown that refills over time.
- **Surface interaction** comes from comparing three heights: where the table meets the surface you get springs, waterlogged ground (one input to marsh, 3.6), and gaining streams; where river water sits above the table the river is losing water into the aquifer. Both are sources and sinks on the surface water network (3.3): a gaining stream's discharge grows, and a losing one's shrinks.
- Use 2–4 layers (for example topsoil, shallow aquifer, bedrock, deep aquifer) with a vertical permeability value between layers.

### 3.5 Player interaction with water

All of these are edits to what the simulation already reads, not new systems.

**The edit layer.** The generated terrain is never changed. The player's changes to the ground are kept apart from it, each remembering what it is and where. The water's drainage reads the **effective ground**, the generated terrain plus the dams; canal beds are cut into the ground that is drawn, but not into the ground the water drains over. To the hydrology a dam is ground, but the game still knows it as a dam: it can be undone, saved and replayed (build step 32), and destroyed by removing or lowering its edit, without the terrain itself ever having to wear away. Gates do not change the ground: each is an outlet of a water body (below), so opening, closing or adjusting one needs no recompute.

- **Dam/weir:** raises a row of vertices to its crest, in whole height steps.
  - Pit filling and routing need nothing new: the ground behind it becomes a water body (a reservoir) that fills to the crest and spills over its lowest point, and the water meets it like any bank. A weir is a low dam that is meant to spill.
  - A dam rising far above the ground beside it has cliff sides, drawn as the terrain's cliff walls, which suits an earth dam.
  - A dam across the major river cuts its course: only the course below the cut still drains, so the ground above becomes a reservoir. The whole course keeps steering the water, so the reservoir stays the river's own valley: the river runs down its course into it, and level ground beside it drains into the course (otherwise its runoff crossed the flats in a line of its own, showing as a detached strip of stream beside the lake). While the course is cut, the valley where the river enters stops draining off the map up to the height of the most upstream cut, since beyond the edge stands more of the same reservoir.
  - An edit changes the ground at once and the water at the next tick. Between them the water is exactly as the last tick left it: the dam stands in the river, and the river, its lakes and every depth and discharge are unchanged, so a player who places a dam and takes it down again in the same step, as in build mode, which holds the clock, has changed nothing. At the next tick the water moves onto the new ground (standing water goes into the new body that holds its vertex, or runs off where none does) and the reservoir fills like any lake, within that tick if the river brings enough, over the seasons that follow if not, with the river below it carrying only what spills. This needs no rule about how fast a reservoir fills.
- **Canal:** a walled channel along a path the player chooses, each point a tile side from the last. Water enters only at its *intake*, the first point, and leaves only at its end; natural water, streams and rain take no notice of it.
  - *Why walled, not lowered ground:* a plain cut would drain a lake whose rim it opened and capture the streams beside it, so no limit at the intake would mean anything. Draining land with real lowered ground is a separate tool for later.
  - **Intake:** in a river, stream or lake. It takes up to the canal's maximum discharge (m³/s, a mean over the season): of a stream, what is passing; of a lake, only the water above the intake's ground, as a gate does. A maximum at or above a stream's discharge takes all of it, which is intended: upstream use starves downstream.
  - **Bed:** starts at the intake's ground, holds its level and never climbs. The player can drop it by whole steps at chosen points.
  - **Cuts and raised sections:** ground above the bed is cut, at most 3 height steps (6 m). A bed above the ground is a raised section, a structure rather than raised ground, at most 3 steps high; where the ground falls further, the bed steps down on its own.
  - **End:** anywhere, even while cut. The water carries on over the natural ground from the last point, or joins the lake there.
  - **Crossings:** a canal crossing a stream does not mix with it.
  - **Refused:** a path that cuts too deep, meets a dam or another canal, runs along the major river or a stream, passes through a lake (ending in one is fine), or whose water would come back to its own intake. A dam cannot be built across a canal.
  - **Time:** as for a dam, the ground changes at once and the water at the next tick. A reservoir that later reaches a canal takes its water from there.
- **Gate/sluice:** a passage through or around a dam, from its *inlet*, a vertex in a water body, to its *outlet*, a vertex outside that body, with a sill height (whole height steps) and a maximum discharge (m³/s).
  - The pair of vertices gives the gate its direction, and lets it pass through a dam several vertices thick; a gate in a dam one vertex thick has its inlet and outlet on the dam vertex's two sides.
  - Over each water tick the gate passes up to its maximum discharge over the season, but never more than the water standing above both its sill and the water at its outlet (the level of the body holding the outlet, or else the outlet's ground), so it never pushes water uphill; that water enters the network at the outlet within the same tick. Water passes one way only, from inlet to outlet. Closing a gate sets its rate to 0.
  - The maximum discharge is a mean over the season, the player's allocation for it. It is fixed, not one that grows with the water's depth over the sill: the player can predict and set it, and a depth-dependent one can come later without changing the gate.
  - Together with the dam's own ground this gives three structures: an *uncontrolled spillway* is a notch in the dam lower than its crest, which the body spills over at its spill point with no limit; a *controlled spillway* is a gate with its sill below the crest; a *bottom outlet*, for steady releases downstream, is a gate with its sill at the bed. When the inflow is more than the gates pass, the level still rises to the crest and overtops the dam, so an undersized spillway shows (and, post-MVP, can bring a dam down).
  - A gate whose inlet lies in no water body passes nothing, and one whose water would drain back into its own body does nothing useful: the gate tool refuses both. A canal is throttled by its intake share, not a gate.
- **Destruction (post-MVP):** a dam fails by having its edit removed, at once, or lowered over several ticks as a widening breach. The reservoir's water above its new spill level then leaves within the season, and the flood it causes below is a flood event (build step 57) with a peak worked out from the released volume and how fast the breach widens, not simulated as a pulse. A flood front travelling down the valley needs the dynamic shallow-water upgrade (3.3).
- **Conservation of mass** means a canal draws real water from its source: discharge at the intake is split, never copied. Upstream over-use therefore causes downstream scarcity without hand-scripting.

### 3.6 Wet ground, irrigation and fertility

How wet the land is, and so what grows on it and what can be built there, is a *read* of fields that already exist:

- **Flooding history:** each tile keeps the share of recent seasons, over a few years, in which it stood under water (3.3) or had the water table at its surface (3.4). From it, the land is:
  - dry, where it is seldom wet;
  - floodplain, where it floods for a season or so in most years: fertile (below);
  - marsh, where it is wet for much of most years: reeds, rushes and sedges;
  - water, where it stands under water all year.
- **Marsh grows in and dies back over years,** with the history: one wet season drowns what grows there rather than making marsh. Real lakeside marshes form where the level rises and falls year after year: high water kills back the plants of drier ground, and the low years that follow let wetland plants regrow from seed on the exposed shore (Keddy and Reznicek, 1986). The gentler the shore, the wider the band. A level swinging too far or too long instead leaves bare ground: in the Three Gorges reservoir, which swings 30 m, the original vegetation of the drawdown zone almost disappeared. So a reservoir the player holds steady loses the marsh around it, one swung hard leaves bare ground, and a natural lake's seasonal swing (step 57) keeps its marsh.
- **In play:** marsh is buildable only at a cost (soft, waterlogged ground), good for reeds and rice and bad for most crops, and a source of disease (malaria, step 56), as the Pontine Marshes were for Rome.
- **Draining** marsh is a project of its own, with canals and outlets that lower the water or the water table (3.5), as at Lake Copais, where Bronze Age dykes, channels and polders reclaimed a seasonal lake (their date and purpose still debated), and Lake Fucinus, where Claudius had a tunnel of about 5.6–6 km cut to control its level (41–52 AD).
- **Views:** marsh is drawn as land cover, a tint on the terrain; water as water (3.3).

Farmland fertility reads the same fields:

- **Rain-fed:** baseline from local rainfall.
- **Flood-plain:** a bonus where the flooding history makes the ground floodplain, and near rivers and water bodies.
- **Sub-irrigation:** a smaller bonus where the water table is shallow.
- **Canal-irrigated:** the highest yield, at the cost of building and maintaining the canal.

### 3.7 Sewage and pollution (abstract, v1)

Buildings generate waste in proportion to population. A treatment building covers a radius. Untreated waste adds a pollution load (kg/s) to the water at its vertex. The load is carried down the surface water network like discharge. A river's concentration is load divided by discharge, so dilution comes free; a water body's is its stored pollution divided by its volume. Groundwater carries pollution more slowly, so downstream wells are really affected. A real pipe network can be added later as a more efficient way to achieve the same coverage effect.

### 3.8 Rendering and camera

- **Terrain:** one continuous deformable mesh with splat-mapped textures (4–6 biome textures blended by the biome weights from worldgen, plus a slope-based rock rule). No hand-authored tile sets.
- **Water:** one material driven by the water depth at each vertex (3.3) (color and opacity by depth, scrolling normals, foam at the shoreline), reused for rivers, lakes, canals, and floods.
- **Buildings obstructing buildings:** correct sort order comes free with a 3D engine. Camera rotation is the primary answer; translucent "X-ray" of occluders around the selection is a supplement.
- **Valleys** block the view from two sides at once, so rotation alone is not enough. The combined fix is: pitch that steepens as the camera zooms out, optional axis-aware view suggestions, a display-only vertical-exaggeration slider (simulation elevation is unchanged), terrain X-ray on the focused selection, and information overlays and a minimap that never depend on the 3D view being clear.
- **Underground information** (the water table) is shown as a toggleable heatmap overlay on the normal view, not as geometry.

## 4. MVP art budget

Because terrain and water are shader- and data-driven, the art list is short.

| Category | Count |
|---|---|
| Terrain textures | 4–6 |
| Water material | 1 |
| Buildings and structures | 10–12 (town center, 1–3 houses, well, storehouse, market, one production chain of 2, dam) |
| Rigged characters | 2 (one worker, one hauling unit) |
| Scatter props | 5–8 |
| UI icons | about 30 |

Farm fields and roads can be ground-texture overlays rather than meshes. If you want to validate gameplay first, **grey-box every building** (labeled primitives at the right footprint) and put real effort only into the terrain shader and water material.

## 5. Technology

**Engine:** Unity 6 with C#. Reasons: precedent for this genre (Cities: Skylines is a Unity game), the Job System and Burst compiler for parallel simulation, and mature shader and terrain tooling. Godot 4 is a capable open-source alternative with a thinner 3D ecosystem. Unreal is more than this project needs. Check current Unity licensing terms before committing, since they have changed in the past.

**Architecture:** keep all simulation (noise, erosion, flow routing, surface water, groundwater, economy) in a standalone C# library with no engine dependency. The engine layer only renders and handles input. This lets you unit-test the simulation headlessly and swap engines later if needed.

## 6. MVP build order

### Phase 0: Foundations
1. Simulation library skeleton plus a test project. Use flat arrays and an `Index(x,y)` helper.
2. Deterministic seeded RNG passed into every generator.
3. Debug visualizer: render any float field as a heatmap, with a field selector.
4. Minimal engine shell: heightmap to mesh, orthographic camera, pan and zoom.

*Done when:* a seeded heightmap appears as a mesh and a heatmap.

### Phase 1: Static terrain
5. Noise library (Simplex or Perlin, fractal octaves).
6. Elevation generator with redistribution curve.
7. Flatness/roughness field gating the high octaves.
8. City map climate: temperature cooled with elevation above sea level (the site's elevation plus the height above the map's lowest ground), the region's precipitation, surface humidity. (The world map's climate, with rain shadows, comes with the world map.)
9. Biome classifier (Whittaker lookup) producing IDs and splat weights. On the city map, best done after Phase 2, once local wetness exists.
10. Splat-map terrain shader.

*Done when:* different seeds give visibly distinct mountains, plains, and biomes.

### Phase 2: Static hydrology
11. Pit filling.
12. D4 flow direction.
    - **Follow-up, straight streams across flats:** water now crosses a flat by the shortest way to where it drops away, so a stream crossing a wide flat, such as a tributary over the major river's floodplain, runs in a dead-straight line. Resolve flats toward lower ground and also away from higher ground (Barnes, Lehman and Mulla, 2014), so such streams run along the middle of the flat and bend with it, as real floodplain tributaries do.
13. Flow accumulation.
14. River extraction, and the major river: settings, meandering course, valley carving, riverbed repair after rounding, inflow at the entry.
    - **Follow-up, asymmetric valley sides:** steeper valley sides where the course swings toward them, as a river undercuts the outside of its bends, and gentler ones opposite, where it builds up the inside.
    - **Follow-up, looping meanders:** the course is the valley line moved sideways, so it can never curl back into the tight, rounded loops of a highly sinuous river. Vary the course's direction along its length instead (the sine-generated curve, Langbein and Leopold, 1966), and cut a loop off where its neck narrows to about a channel width, as floods do. Only worth it if the current river should loop tightly; oxbow lakes do not need it (next item).
    - **Follow-up, past courses and oxbow lakes:** most oxbow lakes and meander scars on a floodplain are where the river ran before, not cut-offs of its current loops. Generate a few earlier courses across the open floodplain with the same meander code and other seeds, carve short curved stretches of them a little below the floodplain, and seal their ends so pit filling makes them lakes. Not in confined reaches, where real rivers leave none. Gameplay: fertile ground, fishing, stagnant water.
    - **Design decision, how many streams:** with the default climate (800 mm of rain at 15 °C, about 200 mm of runoff a year), a stream flowing all year (1 L/s) needs about 15 ha draining into it, so a 1.28 km map shows only one or two besides the major river. That is roughly right for streams that flow all year; if maps should read as better watered, add a second, lower threshold for streams that run only after rain (shown dry most of the time, and flowing when the weather's rain raises their discharge) rather than lowering the perennial one.
15. Rock hardness: a field from 0 (soft) to 1 (hard) at every vertex, generated with the terrain and shared by both maps, in patches about 200 m across. The major river's valley line already reads it, routing around harder ground where the land is level.
    - **Shape it, judged by renders:** patches broader than the river's meander wavelength (about 500 m instead of 200 m), so the valley bends more gently than the river meanders and the two no longer stack; and bands as well as patches, from noise stretched along one direction, for tilted layers worn into parallel ridges. A regional setting can choose the style (massive granite, layered sandstone, limestone) once there is more than one.
    - **Erosion reads it:** thermal erosion (step 16) lets hard rock stand steeper than loose ground, giving outcrops and cliffs where it is hard; hydraulic erosion (step 17) wears soft ground faster, so ridges form on hard rock and valleys on soft rock by themselves, rather than only through the valley line's routing.
    - **Later uses:** soil depth, from hardness, slope and where material settles (thin on steep hard ground, deep at the foot of slopes and on floodplains whatever the rock beneath), for biomes and splat weights (steps 9 and 10), farming, foundations and quarries; and how readily water soaks into the ground, for groundwater (Phase 5).
    - **Only worth its full form with erosion:** hydraulic erosion is the first cut if scope grows. Without it, leave the field as it is.
16. Thermal erosion.
17. Hydraulic (droplet) erosion, then re-run flow routing.
    - **Cutting that depends on discharge:** how deep the major river can cut through high ground, and how strongly its valley line avoids it, should grow with its power (discharge times slope), so a small river winds around hills or pools behind them instead of cutting through. Today the depth does not depend on the inflow at all: on the scene's map a 1 L/s inflow lowers about a quarter of the map and cuts 42 m deep, almost as much as a 20 m³/s river.
    - **Drops on a steeper bed:** a steeper bed may fall several height steps across the map. Put those drops where the valley is most confined, as rapids, keeping the open floodplain flat between them, not where a steady slope happens to cross a rounding boundary: a straight step across a wide floodplain has no natural counterpart. Today the bed falls less than a step on any map shorter than about 4 km, and the carving keeps such a floodplain to one level.
    - **Closed hollows:** erosion should also drain most of the noise terrain's closed hollows. On the scene's map, pit filling finds about 15 of them, covering 8% of the map and up to 18 m deep, where land shaped by running water has few (glacial and limestone country aside). Count them before and after.
18. Drainage basin IDs.
19. Map validity check and reroll.
    - Include a limit on how much of the map lies in closed hollows (lakes once they fill), in case erosion leaves many.

*Done when:* valleys and rivers line up, and about 20 seeds look sensible by eye.

### Phase 3: Surface water
20. Water bodies: every closed hollow from pit filling, with its vertices, spill point and curve from volume to level.
21. Network discharge: each tick's sources accumulated along the flow directions; water bodies take in what reaches them and pass on only what spills.
22. Water tick: a season of game time. Each water body's volume at the season's end is solved implicitly (3.3): its inflow, less open-water evaporation over the area it then covers and what its gates pass, with the excess spilled; spills and gate releases flow on within the tick, in drainage order.
23. Water depth at every vertex: water bodies from their level; streams and rivers from discharge (rating curve), across their width.
24. Initial state: rivers at their generated discharge.
    - Closed hollows start at their balance level: where what flows in (the catchment's runoff, upstream bodies' overflow, and rain on the lake) equals open-water evaporation from the lake's surface, capped at the spill level. Work the bodies out from upstream to downstream, so an upper lake's overflow counts toward the one below. This is the tick's own solve with no limit on its length, so gates count toward it as they do in a tick. In wet climates nearly every hollow starts full and overflowing; in dry ones, terminal lakes and dry basins appear. Starting empty would take years of game time: on the scene's map, the larger lakes need 5 to 27 years to fill.
25. Recompute after changes to the effective ground (the edit layer, 3.5): pit filling, flow directions and accumulation for the whole map at once, and at the next tick the water bodies, carrying the water stored in the old ones over to the new ones (the water itself does not change until then). Generation and recompute share one function, so they follow the same rules, including cutting the major river's course at a dam (3.5). Water standing where no body holds it any more, or beyond what its new body holds, runs off within the next tick, so a removed dam's reservoir empties within that season (its flood below is an event, 3.5).
26. Water shader.
27. Headless tests:
    - water is conserved each tick: sources equal the outflow at the map's edge, plus the change in storage, plus evaporation;
    - a water body fills at the rate its catchment supplies, then spills at its spill level;
    - a lake filled at seasonal ticks reaches the levels of the same lake filled at much shorter ticks, and never overshoots its balance level;
    - the result is deterministic;
    - recomputing after an edit gives the same state as generating that ground from scratch.

*Done when:* a river-fed map's discharge matches its static hydrology, a closed hollow fills and then overflows at the rate its catchment allows, and a water tick over the whole map takes a few milliseconds.

### Phase 4: Player terraforming of water
28. The edit layer and effective ground (3.5).
29. Dam/weir: an edit raising a row of vertices to its crest, which makes the ground behind it a reservoir water body that spills over the crest.
    - A dam runs along one row or column (`DamProblem.NotStraight`), because water is drawn in tiles and a diagonal block would not match it. `GridPaths.Line` and `DamBlock` stay general for dams of several straight segments.
    - While a dam is aimed, the tool shows what it would flood (`CityWater.PreviewDam`), since build mode holds the clock and water moves only at a tick.
      - It is the ground whose pit-filled level the dam would raise: what the reservoir can hold, not what has run into it by a given season.
      - It uses the same pit filling as building the dam, and skips flow routing and accumulation.
      - It disappears once the dam is built; the Depressions view still shows the reservoir.
    - `DamPlacer` owns its own key bindings, build mode and cancel handling (Esc, right-click), as `CameraControl` does. Right-click removes a dam only because no other tool uses it.
    - *Revisit* when the second tool arrives (step 30 or 31): add a tool-mode layer (one active tool, one shared cancel step, tools receiving only the pointer vertex, click and cancel), then move the bindings into an Input System `InputActionAsset`.
30. Canal tool: walled canals (3.5), in slices.
    - Slice 1: canals in the simulation, headless (done).
    - Slice 2: `Tools/Probes/CanalSweep` (done with slice 1).
    - Slice 3: a tool-mode layer and `InputActionAsset`, the dam tool behaving as before.
    - Slice 4: the tool and its view: a key to drop the bed while drawing; a preview of bed height, cuts, raised sections, forced drops, refusals and the discharge left below the intake (warning when none); drawing canals, raised sections and crossings; logging path and drops. The Depressions view must ignore canal cuts.
      - *To settle:* `Discharge()` and `StreamWidth()` include a canal's discharge under raised sections too, while `Depth()` is zero there (the ground is dry). Either leave raised points out of both, or keep them and say that discharge includes water carried overhead.
    - *Later canal work:*
      - Costs for length, cut depth, raised height and crossings, with the economy.
      - Seepage raising the water table (Phase 5).
      - Water wheels at drops (step 52).
      - A minimum flow to leave below an intake; weirs needed to take a whole stream, with leakage past open intakes.
      - Editing a built canal's drops; choosing the intake height; share-based dividers; capacity from width; evaporation.
      - Aqueducts as their own structure (taller than 3 steps, or over the major river); tunnels; breaches and washed-out crossings.
      - A ditch tool (real lowered ground) for draining.
31. Gate/sluice: a passage from an inlet in a water body to an outlet outside it, with a sill height and a maximum discharge, for controlled spillways and bottom outlets (3.5); closing or adjusting it needs no recompute.
32. Command layer: every player action is a command object (enables undo, save/load, replay).

*Done when:* you can dam a river, watch a lake fill, divert it down a canal, and close the gate.

### Phase 5: Groundwater
33. Aquifer layer data model with vertical permeability.
34. Initial water table (smoothed, offset terrain).
35. Slow-tick diffusion.
36. Recharge, including losing-river behavior, as sources and sinks on the surface water network.
37. Springs, and waterlogged ground where the table meets the surface (an input to marsh, 3.6).
38. Wells with local drawdown and refill.
39. Water-table heatmap overlay.

*Done when:* a new canal visibly raises the nearby water table and heavy pumping makes neighboring wells fail.

### Phase 6: Camera and readability
40. Camera rig: 4-direction rotation, zoom-linked pitch, bounds.
41. Display-only vertical exaggeration.
42. Terrain X-ray on focused selection.
43. Axis-aware focus suggestion (optional).
44. General overlay toggle framework.

### Phase 7: Economy loop
45. Grid occupancy and footprint placement rules.
46. Data-driven building definitions and placement tool (grey-box prefabs).
47. Resource and inventory model.
48. A* pathfinding with terrain and water costs.
49. Worker agents and a job system (haul, work, eat/drink).
50. Fertility model reading rainfall, surface water, and water table.
51. Farms.
52. One production chain.
    - A vertical drop in a canal, chosen or forced, can power a water wheel, from the drop's height and the water passing it.
53. Population: housing, water and food needs, growth and decline.

*Done when:* a settlement can survive or fail depending on its water decisions.

### Phase 8: Consequences
54. Pollution field and coverage-radius treatment building.
55. Pollution carried down the surface water network, mixed in water bodies, and through groundwater.
56. Health effects from contaminated water.
57. Seasonal weather, and drought and flood events through rainfall modifiers, which scale each season's runoff; floods where a season's peak discharge (a multiple of its mean, from the weather) exceeds the channel, spreading as in 3.3; and each tile's flooding history, with the floodplain and marsh it gives (3.6).

### Phase 9: Shipping the MVP
58. Time controls and tick rates (surface water and groundwater each season; the economy's own rate set here).
59. Save/load (seed plus command log or state arrays, plus tick counters). Save the water's stored volumes as they are; never settle a loaded map again (step 24), which would lose a reservoir still filling.
60. Minimal UI: build menu, resource bar, overlay toggles, tile inspector tooltips.
61. Tutorial prompts.
62. Profiling pass (recompute time after edits, per-tick budget, worldgen time).

## 7. Priorities, risks, and cut lines

- **Phases 3–5 are the real MVP.** If water behaves convincingly on grey boxes, the project works. Phases 7–9 turn it into a game.
- **Do not skip** the debug visualizer (3), the headless tests (27), the command layer (32), or the map validity check (19). They are cheap early and expensive to retrofit.
- **The risky parts are early on purpose.** The surface water network, its water bodies and their coupling to groundwater decide whether the concept works; the economy is conventional.
- **First cuts if scope grows:** hydraulic erosion (noise plus thermal erosion is enough), the world map (the city map works with a hand-picked regional climate), terrain X-ray, gates, and the whole pollution phase.
- **World map:** terrain and static hydrology at world scale with the shared algorithms, the wind-sweep climate, then site selection feeding the city map's regional climate and river inflow.
- **Future doors left open:** underground construction (qanats as underground irrigation tunnels are a natural first use), pumps and water-lifting wheels as the historically honest way to move water uphill (unlike the water wheels of step 52, which a canal's drop turns), a real sewage pipe network, destructible dams (3.5), and a dynamic shallow-water simulation for flood waves and dam breaks (3.3).

### Known limitations

Shortcuts the code takes on purpose, each with where it stops being right and when it needs fixing. Remove an entry when it is fixed.

- **Canals are idealised.** They lose nothing to evaporation or seepage, their crossings carry any flow, and a built canal's drops cannot be changed: remove it and build it again. *Fix* as the later canal work (step 30) is taken up.
- **Entry valley closed by a guess.** While a dam cuts the major river's course (3.5), the edge vertices around the river's entry stop draining off the map.
  - They are found by walking along the edge from the entry until the ground rises above the dam's crest, or more than one step above the entry (assuming the generated channel lies one step below its floodplain), whichever is higher, or until the ground falls below the river's channel at the entry. A lower valley beside the river's is a way out of its own, so the walk leaves it open.
  - On a low, flat edge the walk can take in other streams' outlets too, which then also stop draining. Defensible, since the reservoir would cover them, but it is a guess about ground beyond the map.
  - *Revisit* if generation changes the channel's depth below its floodplain, or a map shows a stream wrongly held back at the edge.
- **The rest of the map's edge always drains.** Away from the entry valley, a reservoir whose rim reaches the edge below the crest spills off the map there, like a natural spillway: in an earlier sweep of 160 dammed maps of 128 tiles (40 seeds, each side as the entry), three reservoirs stopped one step short of the crest at a saddle elsewhere on the edge (a later sweep after 30 seasons, with the walk stopping at lower valleys, found all 160 full to the crest). Plausible, but it assumes the ground beyond the edge falls away there, which the city map cannot know. *Revisit* when the world map supplies the ground beyond the edge.
- **The course above a cut is not forced.** Above a dam the major river's course is ordinary ground, and its water follows the slope rather than the generated course. This never shows today: the generated channel lies level along its whole length (one bed height on every map probed), so even a weir one step high floods the whole course above it back to the entry. *Fix* (keep the course above a reservoir forced) if generation ever gives the channel a gradient.
- **Bad gates are skipped silently, or not caught at all.** A gate whose inlet lies in no water body, or whose outlet lies in the same body, passes nothing, without any error. One whose water drains back into its own body by way of the rivers is not detected, and only pumps water round in a circle. *Fix* in the gate tool (step 31): refuse all three.
- **A gate between two lakes can overshoot.** The water at a gate's outlet is read as it stands when the gate's own body is solved: for an outlet lake further down the drainage order, its level at the season's start.
  - So in one season a large gate can draw the upper lake down to the lower lake's old level while the lower one rises above it, by as much as that season's inflow raises it.
  - Where gates send water round in a circle (a gate whose water drains back into its own body, or two lakes gated into each other), no order puts every outlet after its gate's body, and a gate whose outlet comes first sends its water on a season late.
  - The circles are only among the gates that *could* pass water. A gate never passes water below its cutoff and natural flow runs downhill, so the water actually flowing at any moment runs strictly from higher water to lower, and can never come back round: two gates between the same lakes never both pass, and nor does a gate against the natural flow while the water it would pump against is spilling.
  - *Fix* in the gate tool (step 31): link in the drainage order only the gates that can pass at the season's start (their lake above their cutoff), which leaves no circles. A gate's water is then late only when its lake reaches its cutoff, or two lakes' levels cross, during the season.
  - *Revisit* if gates between lakes become common: solve the two lakes together, as one node in the drainage order, which removes both the overshoot and the late water. Model the gates between them as one connection with a maximum discharge, from the higher lake to the lower; with a discharge f between them, each lake is the single-lake solve, and bisection on f finds where their levels meet, or the full maximum if they never do. Chains of more than two lakes need nested solves or iteration.
- **Thin water over a terrace draws as patchy shoreline.** A lake rising across a flat terrace covers all of it at once, at whatever depth the season's end leaves: on the scene's map from empty, one lake (body 8) put 43 vertices under 3 mm of water in its second season, and 41 cm the next. All water is drawn as water, and a sheet that thin along the terrace's edges is nearly all shoreline, so it shows as many small pools with faded, foamed, noisy edges, with the ground showing through.
  - It lasts about a season each time a filling lake crosses a terrace. Sheets under 1 cm turn up only when the level lands that close to a terrace (54 vertices in that season, none after the second year); sheets of 1–5 cm, a few dozen vertices a season in the early years.
  - Rounding the shown depth to the centimetre would hide sheets under 5 mm, but the view would then disagree with gameplay that counts them as wet ground. Rounding inside the simulation would lose water every tick and stall lakes rising less than half a centimetre a season.
  - *Fix* with the depth classes of the per-tile helper (3.3), when the first gameplay reads them: draw the wet class, water a few cm deep, as wet ground, not as water. *Until then*, if the look gets in the way, fade the shader's foam and noise where the water is only a few centimetres deep.

## 8. Reference material

Terrain and noise
- Red Blob Games, "Making maps with noise functions": https://www.redblobgames.com/maps/terrain-from-noise/
- Red Blob Games, "Noise Functions and Map Generation": https://www.redblobgames.com/articles/noise/introduction.html
- mapgen4 (island generator with simulated river flow): https://github.com/redblobgames/mapgen4

Dwarf Fortress worldgen
- DF Wiki, Advanced world generation: https://dwarffortresswiki.org/index.php/Advanced_world_generation
- Game Developer, Q&A with Tarn Adams: https://www.gamedeveloper.com/design/q-a-dissecting-the-development-of-i-dwarf-fortress-i-with-creator-tarn-adams

Erosion implementations
- SebLague/Hydraulic-Erosion (C#/Unity, droplet-based): https://github.com/SebLague/Hydraulic-Erosion
- csaddison/Hydraulic-Erosion-Sim (simpler, easier to read end to end): https://github.com/csaddison/Hydraulic-Erosion-Sim

Water simulation
- Bates, Horritt and Fewtrell (2010), "A simple inertial formulation of the shallow water equations for efficient two-dimensional flood inundation modelling", Journal of Hydrology 387: the optional flood upgrade (3.3).

Wetlands and drainage
- Keddy and Reznicek (1986), "Great Lakes vegetation dynamics: the role of fluctuating water levels and buried seeds", Journal of Great Lakes Research 12(1): 25–36: why lakeside marsh needs a level that swings (3.6).
- Vegetation of the Three Gorges reservoir's water-level fluctuation zone, Environmental Sciences Europe (2020): https://link.springer.com/10.1186/s12302-020-00355-0
- Kountouri et al. (2013), "The Mycenaean drainage works of north Kopais, Greece: a new project": https://www.itia.ntua.gr/en/getfile/1360/2/documents/2013WST_WS_MycenaeanDrainage_pp1.pdf

Other procedural generation techniques mentioned
- RogueBasin, cellular automata caves: https://www.roguebasin.com/index.php/Cellular_Automata_Method_for_Generating_Random_Cave-Like_Levels
- Wave Function Collapse (original implementation): https://github.com/mxgmn/WaveFunctionCollapse
- Minecraft Wiki, World generation: https://minecraft.wiki/w/World_generation

## 9. Glossary

- **Tile, vertex:** a tile is one square of a map's grid, on either map (10 m on the city map, where it is the square the player builds on; far larger on the world map), and the unit of horizontal distance in the shared algorithms. Vertices sit at the tiles' corners, one tile apart: a map of X by Y tiles has (X + 1) by (Y + 1) of them. Every generated field (heights, climate, discharge, flow directions) has a value at each vertex, and water moves between vertices along tile edges.
- **Heightmap:** a grid with one elevation value per vertex.
- **fBm (fractal Brownian motion):** summing noise at several frequencies and amplitudes (octaves) to get natural-looking detail.
- **Whittaker diagram:** an ecology chart classifying biomes by temperature and precipitation; used as a 2D lookup table in worldgen.
- **D4 flow routing:** each vertex drains to its lowest neighbor among the 4 straight ones (east, north, west, south).
- **Flow accumulation:** for each vertex, the water from upstream draining through it.
- **Hydraulic erosion:** simulated water carving terrain by picking up and depositing sediment.
- **Thermal erosion:** material sliding off slopes steeper than a stability threshold.
- **Edit layer, effective ground:** the player's changes to the ground's height (dams), kept apart from the generated terrain; the effective ground is the two added together, which is what the water drains over (3.5). Canal beds are cut only into the drawn ground.
- **Link:** the connection between two neighbouring vertices along a tile side, which water flows along.
- **Water body:** standing water that stores a volume between water ticks: a lake in a closed hollow, or a reservoir behind a dam. It overflows at its spill point once its level reaches its spill level.
- **Water transfer:** something built to move water from an inlet to an outlet, taking up to its maximum discharge: a gate or a canal's channel.
- **Gate, spillway:** a passage from an inlet in a water body to an outlet beyond it, letting the body's water out at up to a set maximum discharge once its level stands above the gate's sill and the water at its outlet (3.5). An uncontrolled spillway is a notch in a dam, the body's spill point.
- **Rating curve:** how a river's depth and width grow with its discharge.
- **Water table:** the underground elevation at which soil becomes saturated.
- **Gaining / losing stream:** a stream the water table feeds, versus one that leaks into the aquifer.
- **Splat mapping:** blending several terrain textures by per-tile weights.
- **Qanat:** a historical gravity-fed underground irrigation tunnel.
