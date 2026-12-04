# Polis

## Architecture

- The game has a world map (coarse, for climate and site selection; not built yet) and a city map (10 m tiles, 2 m height steps), see section 3.0 of `hydrology-city-builder-design.md`. Algorithms both maps use (terrain noise, erosion, pit filling, flow routing, flow accumulation, rivers, drainage basins, biome lookup) must not assume the city map's scale: they work in tiles and height steps, and anything needing metres takes a `GridScale` parameter instead of reading `CityScale` directly (`CityMapGenerator` passes `CityScale.Grid`).

- Two simulation assemblies keep that rule enforced by the compiler. `Polis.Sim` (`Assets/Polis.Sim`) holds everything either map can use and does not reference the city's. `Polis.Sim.City` (`Assets/Polis.Sim.City`, namespace `Polis.Sim.City`) holds what only the city map uses: its scale (`CityScale`), its pipeline (`CityMapGenerator`, `CityMapSettings`, `CityMapState`) and its tile surfaces (`TileShape`). Put code in `Polis.Sim` unless it needs the city's scale or settings.

- Tiles and vertices: a tile is one square of a map's grid, on either map: 10 m on the city map, far larger on the world map, with its size in metres given by `GridScale.MetersPerTile`. Shared code measures horizontal distance in tiles. Every field lives on the vertices at the tiles' corners, (X + 1) by (Y + 1) of them on a map of X by Y tiles, one tile apart; water moves between vertices along tile edges.

- Folders and namespaces match: `Assets/Polis.Sim/Grids/` is `Polis.Sim.Grids`. Each system has its own folder (`Grids`, `Terrain`, `Climate`; `Polis.Unity` has `Rendering`, `CameraControl`), and a new system gets a new one (e.g. `Hydrology/`). Shared basics (`SimRng`, `Noise`) stay in the root namespace. Under `Polis.Unity`, avoid namespaces named after Unity types (`Camera`, `Terrain`), which would shadow them.

## Shared code

- Before writing a helper that is not specific to the feature (grid indexing and bounds, sampling between vertices, geometry of points and lines, routes across the grid, directions and steps, randomness), search `Polis.Sim` and `Polis.Unity` for code that already computes it. Search for what it computes (e.g. `* VertexSize.X`, `Math.Sqrt(dx * dx`, `0x9E37`), not only for a name: the same logic hides under different names (`InBounds`, `InGrid`, `Lattice`).
- Give such a helper a home on the type whose data it works on, or in a shared class in `Grids`, not a private method of the first class that needs it: `MapSize.Index`/`Contains`/`OnEdge` for flat-array layout, bounds and the map's edge, `Copy()` on `FloatMap` and `HeightMap`, `FloatMap.Sample` for values between vertices, `GridScale` for converting tiles and height steps to metres, `Polyline` for lines of points, `GridPaths` for routes, `CardinalDirection`/`CompassDirection` extensions and `CardinalDirections` (`All`, `OfStep`) for directions and steps, `TileShape.AllOf` for every city tile's shape, `TerrainSpace` for world positions in `Polis.Unity`, `Noise.AtPoint` for a random value at a grid point and `SimRng` for random sequences. If no home fits, make one in `Grids` (or the root for basics like `Noise`) with its own tests. Keep a helper private only when it encodes the caller's own rule (e.g. how flow routing breaks ties), not a general operation.
- When a second caller needs logic that sits private in another class, move it to its shared home and have both call it; never copy it.
- Index flat arrays only through `MapSize.Index` (tiles: `Size`, vertices: `VertexSize`) and check bounds through `MapSize.Contains` or a grid's `InBounds`; never write `y * width + x` by hand. Mixing the tile and vertex widths shears a field without raising an error.

## Testing conventions

- Test files map one to one to the classes they test and mirror their folders: `Foo` in `Assets/Polis.Sim/<Area>/Foo.cs` (namespace `Polis.Sim.<Area>`) is tested by `FooTests` in `Assets/Tests/EditMode/Sim/<Area>/FooTests.cs` (namespace `Polis.Sim.Tests.<Area>`); classes in `Assets/Polis.Sim.City` likewise in `Assets/Tests/EditMode/City` (assembly and namespace `Polis.Sim.City.Tests`), and classes in `Assets/Polis.Unity` in `Assets/Tests/EditMode/Unity` (assembly `Polis.Unity.Tests`). Sim tests must not reference `Polis.Unity`, and `Polis.Sim.Tests` must not reference `Polis.Sim.City`.
- Do not put tests for one class in another class's test file.
- Fixtures that tests of several classes build the same way (level and rough maps, every river crossing) live in `GridFixtures` in `Assets/Tests/EditMode/Sim`; add to it instead of writing another private copy.
- Test properties and invariants, not the implementation's own formula: a test that recomputes the production expression (e.g. `1 - exp(-p / ref)`) passes whatever units or factors the code gets wrong. Prefer checks that would catch a wrong unit or scale, such as the same result for every direction, conserved totals, monotonicity, and known anchor values.
- Every algorithm that takes a `GridScale` has a test that the same ground in metres, on tiles of two sizes (or height steps of two sizes), gives the same result in metres. A unit mixed up inside it, or a scale read from anywhere but its parameter, then gives two different answers.
- Keep tests independent of generated noise: switch off the noise-driven inputs (or use a fixed, noiseless fixture) instead of relying on seeded values and small margins.
- The Unity editor usually holds the project open, which blocks batch-mode test runs, so build and test headlessly with the projects in `Tools/` (`Tools/README.md`): `dotnet test Tools/Headless/Headless.slnx` after every change to `Polis.Sim` or `Polis.Sim.City`, `dotnet build Tools/UnityCheck` after every change to `Polis.Unity`, and `Tools/Fingerprint` before and after a change that should leave generation alone. Tests that need UnityEngine still run only in the editor's Test Runner; say so when handing over.
- Before calling a new generator or simulation step done, also run it headlessly on the scene's generated map (start from `Tools/Probes/SceneMap`) (seed 1, 128 tiles) and check its output for the cases fixtures rarely build: flats, single-vertex hollows, diagonal neighbours, the map's edge, values that blow up. Tidy fixtures missed both a cycle in the water network and water drawn over lower ground across a diagonal; a probe on the real map found each at once. This checks the work; it does not replace noise-free tests.
- A change that rewrites the ground or the drainage (a player edit such as a dam or canal, or a change to pit filling, flow routing or the course's role) is checked by what it changes, not only by whether the result is valid: run the edit on the scene's map, diff the water before and after, and account for every vertex that became wet or changed discharge (it is the reservoir, the river or a stream feeding them, or it is a bug). Valid values (finite, non-negative, conserved) do not show a drainage route that should not exist: a dam once made the river's upstream course stop steering the water, and the flats beside the reservoir drained along a line of their own, a 1 L/s strip of stream beside the lake that no value check could flag. `Tools/Probes/DamSweep` does this for dams across the river (it exits non-zero when a dam is flagged); give each new kind of edit a sweep of its own, or extend it, and run it before calling the edit done.
- When a rendering or behaviour problem is reported from play mode, reproduce it headlessly from the player's own actions before looking for causes: every tool that changes the map logs its action's arguments (`DamPlacer` logs the dam's ends and crest; a new tool does the same), and the probe replays them on the scene's map. Ask for the coordinates and the season at once; do not guess placements, and when the first probe does not show the problem, stop probing and ask. Probes cannot see the render or the camera's orientation, so say so, and take screen positions from the player's numbers, not from the screenshot.

## Rendering

- Anything drawn on the terrain's surface (water, overlays) follows the terrain mesh's own surface: the corner heights of `TileShape` and its split `SplitsAlong00To11`, not raw vertex heights or a triangulation of its own. Two surfaces that are flat over the same triangles meet along known lines; otherwise they cross wherever their triangles disagree.
- When a mesh builder and a shader both need a value (such as how high the water stands at a dry corner), derive both from one rule in one place, as the shared-code rules ask; a C# copy and an HLSL copy of "the same" rule drift apart.
- Shaders must hold at every zoom: fade detail finer than a few pixels by pixels per tile; keep every transition (an edge, a band) at least about a pixel wide, using `fwidth`; bound any value before taking its screen derivatives, since one that runs to hundreds where it no longer matters makes them meaningless; and use no slope-scaled depth `Offset`, which grows as the camera zooms out. Check a shader change at the closest and the farthest zoom.

## Code comments

- Give every type and every non-private member a `///` summary, unless its name and signature already say everything (a constructor that only stores its arguments, `Index`, `X`). A summary states the contract: what it is or does, its units and valid range, what 0 or null means, and when it throws.
- Use `//` comments for private members and inside method bodies. They explain why: where a number comes from, that a value is a stylistic choice rather than a measurement, why an approach was chosen. Do not restate what the code plainly does.
- Fields shown in Unity's inspector get a `[Tooltip]`, unless their name already says everything (a key binding such as `ZoomInKey`): the inspector does not show `///` summaries. `Polis.Sim` has no `[Tooltip]`, so the settings structs it shows in the inspector rely on their names, as the naming rules ask.
- Do not leave comments about things that were removed or moved (e.g. "X now lives on Y; edit it there"). Comments describe the code as it is; put change history and pointers in the commit message or your reply, not the source.

## Member order

- Within a type: constants and static values (public before private, so the model's numbers are where readers look for them), then fields, properties, constructors, public and internal methods, then private methods, roughly in the order they are first used.
- Nested types that are part of a public signature (a generator's `Result`, a component's public enum) come first; private helper types come last.
- In Unity components: public nested types, serialized fields, then Unity's messages (`Awake`, `Start`, `OnValidate`, ...), public methods, private methods.

## Naming

- Name settings and other public fields for what a designer sees in the world, not for the algorithm behind them: say "air", "ridge", "rain", not "parcel", "lookahead", "knee" or "inertia". Someone who has never read the implementation should be able to tell what a setting does and which way to turn it from its name and summary alone.
- Elevation and height: "elevation" is continuous metres above sea level (a `FloatMap`, before the terrain is rounded); "height" is whole height steps above the map's lowest possible ground, which lies at the site elevation (a `HeightMap`). Convert between them only with the site elevation and `GridScale`, as `HeightSteps.Of` and `TemperatureGenerator` do. Plain "height" is fine for a vertical distance or difference when its unit is stated ("metres of height above the lowest ground"). Every comment on a value states its unit.
- Prefix the settings of one mechanism with a shared word (`AirRiseRate`, `AirSinkRate`) so they group together in the inspector.
- Water quantities have one word each, in names of members and parameters and in comments:
  - "Discharge": water on the move, in m³/s (`LocalDischarge`, `ChannelDischarge()`, `MinDischarge`). Water entering or leaving a map or a water body may instead be named by where it goes (`Inflow`, `Outflow`, `Spill`).
  - "Volume" or "Capacity": stored or released water, in m³.
  - "Flow": which way water goes (`FlowDirections`, `FlowAccumulation`), never how much.
  - "Rate": how fast a process happens (`AirRiseRate`), never a quantity of water or a limit on it.
  - A short-lived local, a private method's parameter or a private scratch field may be named for its role (`passing`, `share`, `_reaching`), with its unit in a comment where it is declared.
- Name a limit `Max...` or `Min...` after the quantity it limits (`MaxDischarge`, `MinDischarge`).
- Name a query for the state of one thing `...Of(thing)` (`VolumeOf`, `LevelOf`, `SpillOf`, `DischargeOf`), and a lookup by position or by another value `...At` (`ReleasedAt`, `LevelAt`, `DepthAt`).
- Something built to move water from one place to another is a `WaterTransfer` (`Gate`, `Channel`); use "transfer" where either will do, and the kind's name only where it matters.
- When one list or set is passed to several consumers that use it for different purposes (the river's course as pit filling's outlets and as flow routing's steering), give each purpose its own name at the call, so that a change for one purpose (a dam trimming the outlets) cannot silently change the other.

## Access modifiers

- Make a `Polis.Sim` type or member `public` only when `Polis.Unity` uses it or it appears in a public signature (e.g. a settings struct inside `CityMapSettings`); make pipeline internals such as generators and their helpers `internal`. The same goes for `Polis.Sim.City`. `Polis.Sim`'s internals are visible to `Polis.Sim.City` and to both test assemblies, and `Polis.Sim.City`'s to its tests, through `InternalsVisibleTo` in each assembly's `AssemblyInfo.cs`, so never widen access just for a test.
- Keep domain logic in production code even if only tests use it so far; move code into the tests only when it just builds fixtures or eases assertions.

## Design doc

- In `hydrology-city-builder-design.md`, split a bullet into a one-line lead and sub-bullets when it holds several separate points (the why, the numbers, the *Fix* or *Revisit*) that run together; a long bullet or paragraph that makes one connected argument can stay whole.
- Never follow a sub-list with an unbulleted indented line: Markdown joins it onto the last sub-bullet. Make it a bullet of its own, at the level it belongs to.

## Changing these conventions

- After adding or changing a rule in this file, check the code against the rule as finally worded, not against an earlier draft of it from the discussion: a check written for the draft can skip exactly what the final wording added. Fix what breaks the rule, or name the exceptions left.
- When widening a member's access (e.g. `private` to `public` so another class can share it), move it to where the member order puts it, not just change the keyword.
