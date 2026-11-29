# Phase 1 spike internals

Part of the [package internals](README.md). Code: `Runtime/Rendering/Spike` (namespace `GaiaGames.Scatter.Rendering.Spike`) and `Shaders/Spike`. Scene: `Assets/Scenes/Spike_Draw.unity` of the prototype.

**Temporary code.** The spike answered the questions of Phase 1 and 1b of the prototype: does BRG draw indirect commands from our own GPU buffers, which draw command type suits blades and objects, and what each cost lever saves (design 6.3, 10.1). Phase 2 replaces it with the real pipeline. `BladeMeshFactory` and `ScatterHudSection` stay.

What it draws: up to 4M grass blades (no generation: test instances spread evenly over a 150 m square) and 16k small rocks (the Object layer), culled every frame on the GPU and drawn in all five URP passes, by BRG or by the `Graphics.Render*Indirect` baseline.

Unity APIs used, explained in [UnityConcepts.md](UnityConcepts.md): command buffers, compute shaders, graphics buffers, indirect draws, BatchRendererGroup, profiling markers, AsyncGPUReadback, shader globals.

Contents: [The main objects](#the-main-objects) · [Startup](#startup) · [One frame](#one-frame) · [The GPU cull](#the-gpu-cull) · [Buffers](#buffers) · [Draws](#draws) · [K blades per instance](#k-blades-per-instance) · [How a vertex finds its blade](#how-a-vertex-finds-its-blade) · [Cost levers (Phase 1b)](#cost-levers-phase-1b) · [Controls](#controls) · [Benchmark](#benchmark) · [Classes](#classes)

## The main objects

```mermaid
flowchart TB
    SP["ScatterSpike<br/>MonoBehaviour: settings, keys, HUD"] --> SYS["ScatterSpikeSystem<br/>owns everything below"]
    SYS --> CUL["SpikeCuller<br/>visible list, counters, draw arguments<br/>records the cull kernels"]
    SYS --> INST["SpikeInstanceSet x2<br/>blade and rock instances"]
    SYS --> BRG["SpikeBrgRenderer<br/>BRG backend"]
    SYS --> IND["SpikeIndirectRenderer<br/>Graphics.Render*Indirect backend"]
    SYS --> MAT["7 materials, blade meshes,<br/>K-blade index buffers"]
    BRG --> CUL
    IND --> CUL
```

`ScatterSpike` creates the system in `OnEnable` and disposes it in `OnDisable`. Everything is allocated in the `ScatterSpikeSystem` constructor; the frame allocates nothing.

## Startup

The constructor of `ScatterSpikeSystem`, steps as in its code:

1. Clamp the settings (`ScatterSpikeConfig`).
2. Create the `SpikeCuller`: the visible list with its three **regions** (blade LOD0, blade LOD1, rocks), each large enough for every instance of its layer, the counters and the draw arguments.
3. Create the instance buffers and record the placement kernel for both, then execute: the GPU fills them before the first frame. The CPU never sees the positions.
4. Create the two backends. BRG registers its culling callback with Unity here: from now on Unity calls it in every frame.
5. Build the blade meshes (LOD0 = 7 vertices, LOD1 = 5) and the K-blade index buffers (`BladeMeshFactory`).
6. Create the **7 draws**, each with its material, in both backends, and give their descriptors to the culler.
7. Enable the draws of the selected backend and blade draw type; set the shadow casters; create the debug counter arrays.

## One frame

Unity runs all `Update`s, then all `LateUpdate`s, then renders. The spike works in `LateUpdate`, after the camera moved, and leaves the drawing to Unity's rendering.

```mermaid
sequenceDiagram
    participant U as Unity
    participant S as ScatterSpike
    participant Y as ScatterSpikeSystem
    participant C as SpikeCuller
    participant B as SpikeBrgRenderer
    participant G as GPU
    U->>S: LateUpdate
    S->>Y: Tick(cull camera, readStats)
    Y->>C: SetView(position, frustum planes)
    Y->>C: RecordReset, RecordCull (blades), RecordCull (rocks), RecordFinalize
    Note over Y,C: commands go into the command buffer, nothing runs yet
    Y->>G: Graphics.ExecuteCommandBuffer
    Note over C,G: Reset counters, Cull blades, Cull rocks, Finalize args:<br/>visible list and draw arguments of this frame
    Y-->>G: AsyncGPUReadback of the counters (4 times per second: StatsRefreshSeconds, independent of the HUD refresh rate)
    S->>S: timings and status for its HUD section
    U->>B: OnPerformCulling (camera view)
    B-->>U: draw commands: region, draw arguments, split mask
    U->>B: OnPerformCulling (main light: one split per shadow cascade)
    B-->>U: draw commands of the shadow casters
    U->>G: URP passes: shadows, depth normals, opaque, motion vectors
    Note over C,G: each draw reads its instance count from the draw arguments,<br/>then the vertex shader reads the visible list, then the instance
```

Step by step (the numbers are those of the code comments).

**`ScatterSpike.LateUpdate`**
1. Keys: settings changes go to the system at once (see [Controls](#controls)).
2. What to measure: the cull GPU time (`CullTimingEnabled`) while the HUD shows or records the scatter section, or a benchmark runs; the debug counters 4 times per second (`StatsRefreshSeconds`, independent of the HUD refresh rate), while the HUD is visible or a benchmark forces it.
3. `ScatterSpikeSystem.Tick` (below).
4. Timings: CPU time of `Tick` and GPU time of the cull (`Scatter Cull` marker, NaN while not measured), for the HUD section and the benchmark. GPU times are a few frames late.
5. HUD section (`ScatterHudSection`, [Diagnostics.md](Diagnostics.md)): the timings and the tier of the current quality level every frame; the status text only when the counters were asked for and the HUD is visible (it allocates a string).

**`ScatterSpikeSystem.Tick`**
1. Take the CPU time the BRG callbacks spent during the previous frame's rendering. Stop here if the scatter is off.
2. Give the cull camera to the culler: position and the six frustum planes.
3. Set the blade shader globals: density curve and cull camera position. Every pass, the shadow pass included, builds the same blade from them (widening, Phase 1b).
4. **Record the cull** into the command buffer, inside a `ProfilingScope` named `Scatter Cull` ([Profiling markers](UnityConcepts.md#profiling-markers)): reset the counters, cull the blades, cull the rocks (if enabled), write the draw arguments. Nothing runs yet.
5. **Execute** the command buffer: the commands are queued for the GPU now. Unity queues the frame's rendering later, so the draws read this frame's visible list and arguments.
6. **Submit the draws.** Indirect backend: queue the `Graphics.Render*Indirect` calls now. BRG: nothing to do here; Unity calls `OnPerformCulling` during rendering.
7. If asked, request the counters without waiting (`AsyncGPUReadback`); `GetCounter` returns them a few frames later.
8. Store the CPU time of `Tick`.

**During Unity's rendering (BRG backend):** `SpikeBrgRenderer.OnPerformCulling` runs once per view: the camera, and the main light with one split per shadow cascade. `WriteDrawCommands`:
1. ignores the other views;
2. counts the enabled draws visible in this view and allocates the command arrays (unmanaged memory that Unity frees);
3. writes one command per draw: region of the visible list (`visibleOffset`), offset of its draw arguments, split mask (the camera: one split; the light: the cascades it casts into, [Cost levers](#cost-levers-phase-1b));
4. writes one draw range per command type.

URP then draws these commands in its passes; the GPU reads each draw's instance count from the draw arguments.

## The GPU cull

`SpikeCull.compute`, recorded by `SpikeCuller`. The kernels run in this order every frame; each sees what the previous one wrote.

| Kernel | Threads | Does |
|---|---|---|
| `ResetSpikeCounters` | one per counter | Sets the region counters and the overflow counter to 0 (design 6.2 step 0) |
| `CullSpikeInstances` | one per instance, run once per layer | See below |
| `FinalizeSpikeArgs` | one per draw | Instance count of each draw from its region counter; for K-blade draws, divides by K (rounded up) and pads the last instance with empty entries |
| `PlaceSpikeInstances` | one per instance, at startup only | Even spread over the area (R2 sequence), random yaw |

`CullSpikeInstances`, per instance (design 6.2 steps 1 to 3; the real cull of Phase 2 works per cluster):
1. Keep the instance if it is closer than the maximum distance, inside the frustum (sphere test), and, with density falloff, if its rank is below the density at its distance. Its LOD is 0 or 1 by distance. Each kept instance takes a slot in its LOD in group shared memory.
2. One thread per LOD adds the group's count to the region counter (one atomic add per group, not per instance), which reserves a block of entries.
3. Each kept instance writes its index into its entry of the visible list. If the region is full, it is counted as overflow and not written: never a buffer overrun.

## Buffers

| Buffer | Content | Written by | Read by |
|---|---|---|---|
| Instances (blades, rocks) | `float4` per instance: xyz position, w yaw. 4M and 16k | `PlaceSpikeInstances`, at startup | The cull, the vertex shaders |
| Visible list (raw) | 4-byte instance indices, three regions back to back | The cull; padding by `FinalizeSpikeArgs` | The vertex shaders: bound by BRG, or through the material for the Indirect backend |
| Regions | Per region: first entry, capacity | CPU, at startup | The cull, `FinalizeSpikeArgs` |
| Counters | Per region: entries requested this frame; last: entries skipped by overflow | Reset, cull | `FinalizeSpikeArgs`; the HUD through `AsyncGPUReadback` |
| Draw descriptors | Per draw: region, draw type, indices or vertices per instance, K (16 bytes, mirrored in HLSL) | CPU, on a settings change | `FinalizeSpikeArgs` |
| Draw arguments | 5 uints per draw, 20 uints apart ([Indirect draws](UnityConcepts.md#indirect-draws)) | `FinalizeSpikeArgs` | The indirect draws of both backends |
| K-blade index buffers | Per LOD: the template's triangles repeated 64 times, 8 vertex IDs apart | CPU, at startup | Procedural indexed draws |
| BRG batch buffer | 16 uints, unused | CPU, at startup | BRG (a batch needs a buffer) |

Every buffer has a name starting with "Scatter Spike", visible in RenderDoc and PIX.

## Draws

| Draw | Command type | LOD | Region | Geometry |
|---|---|---|---|---|
| 0, 1 | Mesh indirect | 0, 1 | blade LOD0, LOD1 | Blade mesh, one blade per instance |
| 2, 3 | Procedural indirect | 0, 1 | blade LOD0, LOD1 | No mesh: vertices built from `SV_VertexID`, one blade per instance |
| 4, 5 | Procedural indexed indirect | 0, 1 | blade LOD0, LOD1 | K-blade index buffer: K blades per instance (K = 16 by default) |
| 6 | Mesh indirect | 0 | rocks | Rock mesh |

Draw index of a blade draw = draw type x 2 + LOD (`GetDrawIndex`). The three blade draw types share the two blade regions: the cull does not depend on the selection, and only the selected type's draws are enabled. Phase 1 chose the procedural indexed draws (K = 16) for blades and mesh indirect for objects (design 6.3).

## K blades per instance

The key idea of the blade draws, kept for the real pipeline (design 6.3, `BladeMeshFactory`).

**The problem.** A blade has very few vertices: 7 at LOD0 (3 segments), 5 at LOD1. Drawn the usual way, one instance per blade, a frame has millions of tiny instances, and GPUs handle that badly. The likely reasons: the vertex work of one instance is too small to fill the GPU's vertex hardware, and each instance has a fixed cost. Phase 1 measured the result: one mesh instance per blade costs about 19% more GPU time than K blades per instance.

**The idea.** One instance draws **K blades** instead of one (K = 16 by default). The GPU then sees K times fewer instances, each K times larger. There is no mesh: the vertex shader builds each blade from its vertex ID.

**How one instance draws K blades.** A procedural indexed draw has an index buffer and no vertex buffer. The index buffer (built once by `BladeMeshFactory.CreateMultiBladeIndexBuffer`) holds the triangles of one blade template, repeated for blades 0 to K - 1, with the vertex IDs of blade `b` starting at `b x 8`:

| | Blade 0 | Blade 1 | Blade 2 | ... |
|---|---|---|---|---|
| Vertex IDs used (LOD0, 7 vertices) | 0 to 6 | 8 to 14 | 16 to 22 | ... |
| Indices (5 triangles = 15 indices per blade) | 15 | 15 | 15 | ... |

- 8, not 7: a power of two, so the shader splits `SV_VertexID` with a shift and a mask, `b = id >> 3` and template vertex `= id & 7`, instead of an integer division. ID 7, 15, 23... are never used.
- Indexed, not a plain vertex list: the GPU runs the vertex shader once per vertex ID and reuses the result for the triangles that share it. 7 vertex shader runs per LOD0 blade instead of 15 for a non-indexed draw (3 per triangle). That is why non-indexed procedural draws were the slowest in Phase 1.
- The buffer is built for the largest K (64); a draw with a smaller K uses only its first `15 x K` indices.

**What the cull writes.** The visible list does not change: one entry per visible blade, in the region of its LOD. Only the draw arguments differ (`FinalizeSpikeArgs`):
- index count per instance = 15 x K (LOD0) or 9 x K (LOD1);
- instance count = visible blades / K, rounded up;
- the last instance may have fewer than K blades: the cull writes an **empty entry** (`0xFFFFFFFF`) in the free places after the last blade. The vertex shader collapses an empty blade to a point, so no triangle is drawn. Region capacities are multiples of 64, the largest K, so the padding always stays inside its region.

**What the vertex shader reads.** Instance `i`, blade `b` of the instance, reads visible entry `region start + i x K + b` (`SpikeLoadVisibleEntry`), then the instance it points to. With BRG, the shader takes the region start from `GetDOTSIndirectVisibleIndex()` and reads the entry with `LoadDOTSIndirectInstanceIndex` ([BatchRendererGroup](UnityConcepts.md#batchrenderergroup)).

**Why K = 16** (Phase 1 S3, BRG, 4M blades, frame GPU time): K = 2: 16.7 ms, 4: 15.3, 8: 13.9, **16: 11.9**, 32: 12.0, 64: 12.0. The gain stops at 16. Against one mesh instance per blade (14.7 ms) it is about 19% faster, mostly in the shadow pass (-28%), where the cost is vertex work only. Change K with F6 to see it.

## How a vertex finds its blade

Shaders: `SpikeBladeMesh`, `SpikeBladeProcedural`, `SpikeObject`, each with the five passes of `SpikePasses.hlsl`.

1. **Which blade of the instance.** Procedural indexed draws: the index buffer gives vertex IDs `b x 8 + template vertex`, so `b = SV_VertexID >> 3` and the template vertex is `SV_VertexID & 7` ([K blades per instance](#k-blades-per-instance)). Other draws: one blade per instance.
2. **Visible entry** (`SpikeVisibleEntry.hlsl`): the entry `region start + instance x K + b` of the visible list. With BRG the region start is the command's `visibleOffset` and BRG binds the list; with the Indirect backend both come from the material. An empty entry (padding) collapses the blade to a point: no triangle is drawn.
3. **Instance:** the entry is an index into the instance buffer: position and yaw.
4. **Blade** (`SpikeBladeInput.hlsl`): height and width varied by a hash of the index, widened at distance (Phase 1b), turned by the yaw, curved, and placed. Objects: `SpikeObjectInput.hlsl`.
5. **Pass:** transform for the shadow map, the depth prepass, the colour pass or motion vectors.

## Cost levers (Phase 1b)

| Lever | How it works | Where |
|---|---|---|
| Density falloff (design 5.2, 5.3) | The cull keeps a blade when its rank (instance index / active blade count, the R2 order, so any prefix is evenly spread) is below the density at its distance: 1 up to 30 m, linear to 0.25 at 80 m and 0.06 at 200 m. Blades only, not the rocks. | `SpikeDensityCurve` (C#), `SpikeDensity.hlsl`, `CullSpikeInstances` |
| Widening (design 10.1) | With `OnWiden`, the vertex shader multiplies the blade width by 1/sqrt(density), at most `WidenMaxFactor` (3). The distance is measured to the cull camera (global `_SpikeCullCameraPosition`), not `_WorldSpaceCameraPos`, which is the light in the shadow pass: every pass builds the same blade. | `SpikeBladeInput.hlsl`, globals set in `Tick` step 3 |
| Shadow caster presets (design 6.2) | `SpikeShadowCasters`: all LODs in every cascade, LOD0 in every cascade, LOD0 in the first 2, LOD0 in the first, none. BRG: split mask per blade draw (`SpikeShadowCasterMask`); a draw with an empty mask is not sent. The Indirect backend can only cast a LOD in every cascade or not at all. Rocks always cast in every cascade. | `SpikeShadowCasterMask`, `SpikeBrgRenderer.ShadowCasters`, `SpikeIndirectRenderer.SetDrawCastShadows` |

## Controls

The spike shows its state in the HUD's Scatter group, after the spike CPU time and the cull GPU time, with the counters read back from the GPU: visible entries per region and entries skipped by overflow (red when > 0). The URP pass times are in the HUD's own URP passes group.

| Key | Action |
|---|---|
| F3 | Blade draw type: mesh indirect, procedural indirect, procedural indexed indirect |
| F4 | Region offset mode (BRG only): `visibleOffset` (works), window in bytes or in entries (rejected by BRG on D3D12 and Vulkan: nothing drawn) |
| F5 | Blade count: 256k, 1M, 2M, 4M |
| F6 | K, blades per instance of the procedural indexed draws: 2 to 64 |
| F7 | Rocks on or off |
| F8 | Debug view (`SpikeDebugView`, global `_ScatterDebugView`, design 12.2): off; colour per draw (red, green, blue for the three blade draw types, lighter for LOD1, rocks white); main light only; ambient only; main light shadow only; diffuse term only |
| F9 | Backend: BRG or the Graphics.Render*Indirect baseline |
| F10 | Starts the full benchmark |
| F11 | Density falloff: off, on, on with widening |
| F12 | Blade shadow caster preset |

## Benchmark

`SpikeBenchmark` (in the spike scene) runs a list of cases from fixed camera views and writes one CSV row per case to `persistentDataPath/ScatterLogs/spike_benchmark_<mode>_<date>.csv`. It runs before `ScatterSpike` each frame (execution order -100), so a case's settings and view apply to the same frame's cull. For each case, `SpikeBenchmarkRunner` applies the settings and the view, waits 60 frames (GPU timings arrive late), records 300 frames, and keeps the median and 99th percentile of each metric. Render scale and shadow map changes are undone at the end, on disable and on quit; if the player quits early, the finished cases are written to a `_partial` file. While a run is in progress it owns a `UrpPassTimings` (the GPU time of URP's passes) and makes the spike measure the cull GPU time (`ForceStatsReadback`); both stop at the end of the run.

| Flag (development player of `Spike_Draw`) | Cases |
|---|---|
| `-spikeBenchmark` (or F10) | Per view: scatter off (baseline), every backend x blade draw type x blade count (1M, 2M, 4M, K = 16), then the K sweep (2 to 64 at 4M) for each backend |
| `-spikeBenchmarkQuick` | A 30-second check: the same plan at 1M blades and K = 16 only, 30 + 60 frames per case |
| `-spikeBenchmarkResolution` | Per view, render scale {1, 0.5, 0.25} x shadow map {2048, 512}: baseline, BRG procedural indexed K16 at 1M and 4M blades |
| `-spikeBenchmarkLevers` | Per view: baseline, then BRG procedural indexed K16 at 4M blades, falloff {off, on, on with widening} x 5 caster presets |
| `-spikeBenchmarkNoObjects` | Added to a flag above: rocks off in every case (CSV name `_noobjects`) |
| `-spikeTimingProbe` | Runs `GpuMarkerProbe` on the first view, writes `gpu_markers_<date>.txt`, quits |

## Classes

| Class | Role |
|---|---|
| `ScatterSpike` | Scene driver: settings, keys, the HUD section (timings, status). Runs the system in `LateUpdate`. |
| `ScatterSpikeSystem` | Owns everything; creates the content, materials and the 7 draws in both backends; `Tick` culls for one camera. |
| `ScatterSpikeConfig` | Startup settings. Buffers are sized from the maximum counts; active counts and draw choices change at runtime. |
| `ScatterSpikeResources` | ScriptableObject with the spike shaders and the rock mesh, in the package `Resources` folder (found in players too). |
| `SpikeCuller` | Visible list, regions, counters, draw arguments; records the kernels of `SpikeCull.compute`. |
| `SpikeInstanceSet` | One instance buffer. |
| `SpikeCullLayer` | Cull settings of one layer: regions, distances, bounding radius, density falloff. |
| `SpikeDrawDescriptor` | One draw for `FinalizeSpikeArgs` (mirrored in `SpikeDrawDescriptor.hlsl`). |
| `SpikeBrgRenderer`, `SpikeBrgDraw` | The BRG backend: one batch with no metadata, draw commands written in `OnPerformCulling`. |
| `SpikeIndirectRenderer`, `SpikeIndirectDraw` | The baseline backend: `Graphics.RenderMeshIndirect`, `RenderPrimitivesIndirect`, `RenderPrimitivesIndexedIndirect` every frame; arguments addressed by command index. |
| `SpikeDrawType`, `SpikeBackend`, `SpikeRegionOffsetMode`, `SpikeDebugView` | The choices of F3, F9, F4 and F8. |
| `SpikeDensityCurve`, `SpikeDensityFalloff` | Density curve (C# mirror of `SpikeDensity.hlsl`) and the F11 choice. |
| `SpikeShadowCasters`, `SpikeShadowCasterMask` | Caster presets, and the split mask of a blade draw per LOD and cascade count. |
| `SpikeUrpSettings` | Changes and restores the render scale and main light shadow map resolution of the active URP asset (in the Editor, the project asset itself until `Restore`). |
| `SpikeBenchmark`, `SpikeBenchmarkMode` | Benchmark driver (flags, F10, probe) and its modes. |
| `SpikeBenchmarkPlan`, `SpikeBenchmarkCase` | The case lists of each mode. |
| `SpikeBenchmarkRunner`, `SpikeBenchmarkRecorder`, `SpikeBenchmarkResult`, `SpikeBenchmarkMetric` | Runs the cases; median and 99th percentile per metric. |
| `SpikeBenchmarkCsv` | One CSV row per case, with the environment (GPU, graphics API, resolution). |

HLSL: `SpikeCommon.hlsl` (constants mirrored in C#, hash), `SpikeDrawDescriptor.hlsl`, `SpikeVisibleEntry.hlsl` (reads the visible list, with and without BRG), `SpikeDensity.hlsl` (density and widening), `SpikeBladeInput.hlsl`, `SpikeObjectInput.hlsl`, `SpikePasses.hlsl` (the five passes).
