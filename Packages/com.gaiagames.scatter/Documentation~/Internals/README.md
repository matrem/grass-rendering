# GPU Scatter - package internals

How the package works inside, for the developers who maintain or extend it. Users of the package read the [package README](../../README.md) and the Manual instead.

**Reader:** you know C#, MonoBehaviours and the basics of Unity rendering. You do not need to know SRP internals, BatchRendererGroup, compute shaders or the GPU profiling APIs: [UnityConcepts.md](UnityConcepts.md) explains each one the package uses.

The target architecture and the reasons behind it are in the prototype's design document (`Docs/GrassPrototype_Design.md` of the `grass-rendering` repository, "design 6.2" below). Its section 2 is the vocabulary used here and in the code.

Contents: [Reading order](#reading-order) · [What runs today](#what-runs-today) · [Folders and assemblies](#folders-and-assemblies) · [Main classes](#main-classes) · [Conventions in the code](#conventions-in-the-code) · [Tests](#tests)

## Reading order

| Page | Content |
|---|---|
| This page | Folders, assemblies, the main classes and who owns them, conventions, tests |
| [UnityConcepts.md](UnityConcepts.md) | The Unity APIs used: command buffers, compute shaders, indirect draws, BRG, profiling markers... |
| [Diagnostics.md](Diagnostics.md) | How the debug HUD, the CSV logger and the GPU timings work |
| [Spike.md](Spike.md) | The Phase 1 spike: one frame step by step, its buffers and draws, [K blades per instance](Spike.md#k-blades-per-instance) (kept for Phase 2), the cost levers and the benchmark. Replaced in Phase 2 |

## What runs today

The package does not have its scatter pipeline yet (Phase 2 of the prototype). Two things run every frame:
- the **debug HUD** (`ScatterDebugHud.Update`): samples the frame, records CSV rows, shows the text ([Diagnostics.md](Diagnostics.md));
- in the scene `Spike_Draw` of the prototype, the **spike** (`ScatterSpike.LateUpdate`): a GPU cull of millions of test blades, drawn by BRG ([Spike.md](Spike.md)).

The pipeline that replaces the spike is described in the design, sections 3 to 6.

## Folders and assemblies

| Folder | Assembly | Content |
|---|---|---|
| `Runtime/` | `Scatter.Runtime` | `ScatterQuality` (settings of one quality tier), `ScatterShadowMode`, `AssemblyInfo` (internals visible to the tests) |
| `Runtime/Diagnostics/` | `Scatter.Runtime` | Debug HUD (`ScatterDebugHud` + prefab, panel settings, theme), frame sampling, CSV logger, URP GPU timings, GPU marker probe |
| `Runtime/Rendering/` | `Scatter.Runtime` | `BladeMeshFactory`: blade mesh LODs and K-blade index buffers (kept for Phase 2) |
| `Runtime/Rendering/Spike/` | `Scatter.Runtime` | Phase 1 and 1b spike, namespace `Scatter.Rendering.Spike`. Its `Resources/` folder holds the spike resources asset (included in every build while it exists) |
| `Runtime/Ground`, `Chunks`, `Compute`, `Wind`, `Interaction` | `Scatter.Runtime` | Empty, filled by the next phases |
| `Shaders/Spike/` | | Spike cull compute, spike shaders and their HLSL includes |
| `Editor/` | `Scatter.Editor` | Menu **GameObject > Scatter > Debug HUD** (`ScatterMenuItems`, internal: Unity finds menu items in internal classes too) |
| `Tests/Editor/` | `Scatter.Tests` | Edit Mode tests |
| `Tests/Runtime/` | `Scatter.Tests.PlayMode` | Play Mode tests |
| `Documentation~/` | | This documentation. The `~` suffix: Unity does not import the folder as assets |

```mermaid
flowchart TB
    URP["Unity.RenderPipelines.Core.Runtime<br/>Unity.RenderPipelines.Universal.Runtime"]
    INPUT["Unity.InputSystem<br/>optional"]
    RT["Scatter.Runtime<br/>all platforms"]
    ED["Scatter.Editor<br/>Editor only"]
    TE["Scatter.Tests<br/>Edit Mode tests"]
    TP["Scatter.Tests.PlayMode<br/>Play Mode tests"]

    URP --> RT
    INPUT --> RT
    RT --> ED
    RT --> TE
    RT --> TP
```

An arrow "A → B" means "B references A".

| Assembly | Platforms | Notes |
|---|---|---|
| `Scatter.Runtime` | all | References RP Core, URP and, when installed, the Input System. Unsafe code allowed: BRG draw commands are native pointers |
| `Scatter.Editor` | Editor | Never compiled into players |
| `Scatter.Tests` | Editor | Unsafe code allowed (reads BRG draw commands). References URP (tests on a temporary URP asset) |
| `Scatter.Tests.PlayMode` | all | Runs in the Editor and in players |

- **Internals.** Only what a user needs is `public` (components, settings assets, the Manual's API); the rest is `internal`. Both test assemblies see the internals (`Runtime/AssemblyInfo.cs`). The spike code is `public`: the prototype's `Prototype.Editor` assembly builds the spike scene with it.
- **`SCATTER_INPUT_SYSTEM`** is defined by `Scatter.Runtime` when `com.unity.inputsystem` is installed (`versionDefines`). The HUD and the spike then read keys with the Input System, otherwise with the legacy Input Manager.
- **Test assemblies** compile only when the Test Framework enables tests (`defineConstraints: UNITY_INCLUDE_TESTS`), and nothing else can reference them (`autoReferenced: false`).
- **Namespaces** follow the folders: `Scatter`, `Scatter.Diagnostics`, `Scatter.Rendering`, `Scatter.Rendering.Spike`, `Scatter.Editor`. Never `Debug`: it would hide `UnityEngine.Debug`.

## Main classes

| Class | Visibility | Owner and lifetime | When it runs |
|---|---|---|---|
| `ScatterQuality` | public | Asset, one per GPU class | Read by the HUD (targets) |
| `ScatterDebugHud` | public | Component of the HUD prefab; creates its helpers in `OnEnable`, frees them in `OnDisable` | `Update`, every frame |
| `FrameStatsSampler`, `FrameTimeHistory`, `ScatterCsvLogger`, `FrameCsvColumns`, `ScatterHudText` | internal | Owned by `ScatterDebugHud` | Called from its `Update` |
| `ScatterStageTimings`, `UrpPassTimings`, `GpuMarkerProbe` | public | Owned by a scatter driver (today the spike) | Every frame from the driver |
| `BladeMeshFactory` | internal | Static | At startup |
| `ScatterSpike` and the `Spike*` classes | public | Spike scene; see [Spike.md](Spike.md) | `ScatterSpike.LateUpdate`, every frame |

## Conventions in the code

- **Record.** A method named `Record...` takes a command buffer and only adds GPU commands to it; the GPU runs them when the buffer is executed (design 2, [Command buffers](UnityConcepts.md#command-buffers)). Its summary says what the commands do on the GPU.
- **Numbered steps.** Every per-frame method lists its steps in its summary and repeats the numbers in the body (`// 1.`). The frame workflows of [Diagnostics.md](Diagnostics.md) and [Spike.md](Spike.md) use the same steps.
- **`UnityConcepts: <entry>`** in a comment points to an entry of [UnityConcepts.md](UnityConcepts.md).
- **Mirrored constants and structs.** Values shared by C# and HLSL are defined on both sides, each pointing to the other, and checked by a unit test (thread group size, draw descriptor size, blade vertex stride).
- **No allocation per frame.** Everything is allocated at startup or on a settings change; every per-frame entry point has a test `Assert.That(() => ..., Is.Not.AllocatingGCMemory())`.

## Tests

| Assembly | Tests |
|---|---|
| `Scatter.Tests` (Edit Mode) | `FrameTimeHistoryTests` (nearest-rank percentile, few samples, wrap-around past capacity, no allocation), `ScatterCsvLoggerTests` (header and rows, `NaN` written as an empty cell, dot decimal under a comma-decimal culture, dropped rows, no allocation), `FrameStatsSamplerTests` (no allocation), `ScatterHudTextTests` (values over the tier target in red, `NaN` shown as `-`, GC allocation `-` / `0 B` / red, driver status lines after the tier), `ScatterQualityTests` (quality level clamped to the tier list, no tiers gives null), `BladeMeshFactoryTests` (vertex and index counts per LOD, same winding for every triangle, multi-blade index offsets, multi-blade indices decoded with the shift and mask of the shader, stride constants mirrored in `SpikeCommon.hlsl`), `SpikeCullerTests` (GPU: thread group size and descriptor size match HLSL, region capacities, argument offsets are whole commands for both command sizes, cull vs a C# reference per region, cull with density falloff vs the C# reference (shuffled grid, ranks near the density not compared), counter reset, overflow counted and never past the region, K padding, placement deterministic and even for any prefix, no allocation), `SpikeBrgRendererTests` (commands per view: camera, shadow splits, other views; split masks of blade draws for each caster preset, rocks in every cascade; region offset modes; index buffer of K-blade draws; no allocation, also with a preset), `ScatterSpikeSystemTests` (all regions filled, settings changes, density falloff keeps fewer blades and no fewer rocks, widening globals, `Tick` does not allocate, with and without the stats readback, with both backends, with Phase 1b settings), `SpikeBenchmarkTests` (case plans per view: S3, resolution, levers; the runner applies the Object layer setting to every case; median and 99th percentile, NaN skipped, no allocation, CSV with the Phase 1b columns and dot decimals under a comma-decimal culture), `SpikeDensityCurveTests` (curve values, never increasing, width factor and its cap, HLSL vectors), `SpikeShadowCasterMaskTests` (mask per preset, LOD and split count), `SpikeUrpSettingsTests` (apply, project value, restore, no URP, no allocation; on a temporary URP asset), `UrpPassTimingsTests` (NaN before any frame, no allocation) |
| `Scatter.Tests.PlayMode` (Play Mode) | `ScatterDebugHudTests` (samples frames; label attached by the Panel Renderer, whether the panel loads before or after the HUD; label attached again after disable and enable; `Visible` hides the label; CSV written by `StopRecording` and when the HUD is disabled while recording, header and one row per frame; the test deletes the file), `SpikeRenderTests` (renders the spike to a render texture for each backend and blade draw type: every region drawn, checked by the debug view colours, lit blades drawn, no error shader; the window offset draws nothing on raw-buffer APIs; both backends shade the same, term by term (full shading, main light, ambient, shadow, diffuse; rendered BRG, Indirect, BRG again to prove the test is repeatable, with a difference image). In players the cases containing the shadow term (full shading, main light, shadow) are ignored: known difference (Phase 1 notes). The image of each case is saved under `temporaryCachePath/SpikeRenderTests`), `SpikeBenchmarkRunnerTests` (a short benchmark on a real system: every case measured, URP pass and cull timings, visible blades, no overflow; Phase 1b cases: render scale and shadow map applied then restored, falloff keeps fewer blades, LOD counts add up; the camera renders into a render texture because batch mode has no window), `GpuMarkerProbeTests` (a camera rendering a cube: the probe finds Render markers with GPU time) |

- Allocation tests need `using UnityEngine.TestTools.Constraints;` and the alias `using Is = UnityEngine.TestTools.Constraints.Is;` (Test Framework 1.8).
- GPU tests need a graphics device: never run the tests with `-nographics`.
- Play Mode tests also run in players: no `UnityEditor` API in them.
- With "Enter Play Mode without domain reload", static fields keep their values between runs, test runs included: reset static state explicitly.

How to run the tests (Test Runner, command line): the prototype's `Docs/ProjectGuide.md` and `README.md`.
