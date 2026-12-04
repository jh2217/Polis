# Tools

Builds, tests and probes that run outside Unity with the .NET SDK (8.0), straight from the sources in `Assets/`. Unity's
batch-mode test runs fail while the editor has the project open ("another Unity instance is running"), which is the
usual state; the simulation assemblies have no UnityEngine dependency, so they build and test here instead. Unity never
imports this folder (it is outside `Assets/`). Paths are relative to the repository (`Directory.Build.props`).

Run each command from this folder. `-c Release` makes the probes several times faster.

## Headless: build and test the simulation

```
dotnet test Headless/Headless.slnx
```

One project per Unity assembly, with the same assembly name, so each `AssemblyInfo.cs`'s `InternalsVisibleTo` works
and shared code reaching for city code fails to compile, as in Unity: `Polis.Sim`, `Polis.Sim.City` and their tests.
`Polis.Unity.PlainTests` runs the parts of `Polis.Unity` that use no Unity API, listed file by file (now `TickPacer`);
add a file there when it has no UnityEngine dependency. The rest of the Unity tests still run in the editor's Test
Runner.

## UnityCheck: compile Polis.Unity

```
dotnet build UnityCheck
```

Compiles `Polis.Unity` and its tests against the editor's DLLs and the project's own build of the Input System
(`Library/ScriptAssemblies/Unity.InputSystem.dll`, there once the editor has compiled the project). Compile errors only:
nothing runs. For another Unity version, pass `-p:UnityEditorDir=<editor>/Editor/`.

## Fingerprint: did generation change?

```
dotnet run -c Release --project Fingerprint > before.txt
(make the change)
dotnet run -c Release --project Fingerprint > after.txt
```

Hashes three generated maps' heights and discharge. Identical output means the change altered no generated map. To
fingerprint the committed code instead, stash the change first.

## WaterCheck: the surface water on the scene's map

```
dotnet run -c Release --project WaterCheck -- settled before.txt
dotnet run -c Release --project WaterCheck -- seasons 30
```

`settled` writes every lake's settled volume and spill (default and semi-arid climate), to compare before and after a
change that should not alter the settled water. `seasons` runs the water from empty with seasonal ticks against hourly
steps and reports the largest gap in any lake's level at a season's end (the design doc's "within 5 cm over 30
years"), whether any season made water, and the time per tick.

## Probes/SceneMap: a template for one-off questions

```
dotnet run -c Release --project Probes/SceneMap -- 2 empty out
python Render/water.py out
```

(`dotnet run --project` keeps the folder it is run from as the working folder, so `out` is `Tools/out`.)

Generates the scene's map (as `GenerationPreview` makes it in `SampleScene`: seed 1, 128 tiles, default settings),
runs its water for some seasons from empty or settled, prints a summary of the lakes and writes `heights.csv` and
`depth.csv`; `Render/water.py` draws them as a PNG (standard-library Python). The project compiles the Sim sources into
itself, so internals such as `SurfaceWater` are reachable. For a new question, copy the folder (give the copy a scratch
location unless it is worth keeping) and rewrite `Program.cs`; check its output for what fixtures rarely build (flats,
single-vertex hollows, the map's edge, values that blow up), as CLAUDE.md asks.

## Probes/DamSweep: what a dam does to the water

```
dotnet run -c Release --project Probes/DamSweep -- 30 empty list
```

Builds about 400 dams across the scene's river (both directions, two lengths, two heights), runs the water for the given
seasons after each (default 30, from `empty` or `settled`) and flags a dam that makes the water do what no edit to the
ground should: a stream wetting ground away from the river and the dam, a route the drainage says carries the river over
dry land that the live water does not carry, water lost on its way off the map, or a negative or non-finite discharge.
With 0 seasons it checks instead that the dam changed neither depth nor discharge, since the water follows an edit only at the next tick. It exits with code 1 if any dam is flagged; `list` prints every one instead of the first five. Run it after any change
to the drainage or to the edits; it flags 378 of the 419 dams if the river's course above a dam stops steering the
water. For a new kind of edit (a gate), copy it and rewrite what it builds.

## Probes/CanalSweep: what a canal does to the water

```
dotnet run -c Release --project Probes/CanalSweep
```

Builds canals from the scene map's river, streams and lakes and reports how often each refusal fires. It flags a canal
that changes the water anywhere but along itself and downstream of its intake and end, leaves invalid values, leaves a
trace when removed before a tick, or breaks when a dam is built after it, and exits with code 1. Run it after any change
to canals or to the drainage.

## Notes

- Unity's `Debug.Log` output does not reach `%LOCALAPPDATA%\Unity\Editor\Editor.log` on this machine, so play-mode logs
  are only in the editor's Console.
- Build output (`bin/`, `obj/`) and probe output (`out/`) are ignored by git.
