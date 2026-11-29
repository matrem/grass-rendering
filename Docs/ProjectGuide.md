# Project Guide - GrassRendering (as built)

This guide describes the **prototype repository** as it is today: layout, scenes, project settings, tests, builds. It is updated with each change, so it always matches the repository.

The two packages, scatter (`Packages/com.gaiagames.scatter`) and diagnostics (`Packages/com.gaiagames.diagnostics`, the debug HUD), have their own documentation, which travels with them:

| Reader | Documents |
|---|---|
| Uses the scatter | [Scatter README](../Packages/com.gaiagames.scatter/README.md) and its Manual: [Scatter in the debug HUD](../Packages/com.gaiagames.scatter/Documentation~/Manual/DebugHud.md), [Quality tiers](../Packages/com.gaiagames.scatter/Documentation~/Manual/QualityTiers.md) |
| Uses the debug HUD | [Diagnostics README](../Packages/com.gaiagames.diagnostics/README.md) and its Manual: [Debug HUD](../Packages/com.gaiagames.diagnostics/Documentation~/Manual/DebugHud.md) |
| Maintains the scatter | [Scatter internals](../Packages/com.gaiagames.scatter/Documentation~/Internals/README.md): classes, frame workflow, [Unity concepts](../Packages/com.gaiagames.scatter/Documentation~/Internals/UnityConcepts.md), [diagnostics](../Packages/com.gaiagames.scatter/Documentation~/Internals/Diagnostics.md), [spike](../Packages/com.gaiagames.scatter/Documentation~/Internals/Spike.md), tests |
| Maintains the debug HUD | [Diagnostics internals](../Packages/com.gaiagames.diagnostics/Documentation~/Internals/README.md): classes, one frame, sections, [Unity concepts](../Packages/com.gaiagames.diagnostics/Documentation~/Internals/UnityConcepts.md), tests |

The other documents of the repository:
- The target architecture and the reasons behind it are in the [design document](GrassPrototype_Design.md). Section numbers like "design 12.1" refer to it.
- The order of work and the progress are in the [implementation plan](Implementation/README.md), with one file per phase.
- The coding and documentation rules are in [CodingRules.md](CodingRules.md).

Current state: **Phase 1 done** (spikes), **Phase 1b done** (cost investigation), **Phase 1c implemented** (diagnostics package, waiting for its review); next: Phase 2 (core pipeline). On top of the Phase 0 skeleton (debug tools, quality tiers, bootstrap scene, tests, build script), the BRG draw spike draws millions of blades and small rocks with three draw command types, with the Phase 1b cost levers: density falloff, widening and shadow caster presets. The spike code is replaced in Phase 2.

Contents: [1. What is built](#1-what-is-built) · [2. Repository layout](#2-repository-layout) · [3. Assemblies](#3-assemblies) · [4. Prototype content](#4-prototype-content) · [5. Project settings that matter](#5-project-settings-that-matter) · [6. Tests](#6-tests) · [7. Building and the API documentation](#7-building-and-the-api-documentation) · [8. Known issues](#8-known-issues) · [9. Keeping this guide up to date](#9-keeping-this-guide-up-to-date)

---

## 1. What is built

| Area | State | Where |
|---|---|---|
| Scatter package skeleton | Done | `Packages/com.gaiagames.scatter` |
| Diagnostics package: debug HUD, CSV logger, frame and URP pass timings, HUD sections (design 12.1, Phase 1c) | Done | `Packages/com.gaiagames.diagnostics`, targets in `Assets/Settings/Diagnostics` |
| Scatter group of the HUD (`ScatterHudSection`) | Done: CPU main and cull of the spike; generation shown as "-" until it exists | `Runtime/Diagnostics` of the scatter package |
| Quality tiers (`ScatterQuality`) | Done: assets and settings; used by the HUD's scatter budgets for now | `Runtime/ScatterQuality.cs`, `Assets/Settings/Scatter` |
| Prototype scene and fly camera | Done | `Assets/Scenes/Bootstrap.unity`, `Assets/Prototype` |
| Tests and command-line runs | Done | `Tests/Editor`, `Tests/Runtime` |
| Windows build script | Done | `Assets/Prototype/Editor/PrototypeBuild.cs` |
| BRG draw spike (Phase 1, S1): spike cull, BRG backend, spike shaders, blade mesh factory | Done: three blade draw types and the rock layer drawn by BRG in all five passes | `Runtime/Rendering`, `Shaders/Spike`, `Assets/Scenes/Spike_Draw.unity` |
| Graphics.Render*Indirect baseline (S2): same draws without BRG, F9 switches | Done: same draws and shading as BRG, all five passes checked | `Runtime/Rendering/Spike/SpikeIndirectRenderer.cs` |
| Timings and K sweep (S3): URP GPU timings, scripted benchmark, GPU marker probe | Done: measurements in `Docs/Measurements/Phase1` | `UrpPassTimings` and `GpuMarkerProbe` (diagnostics package), `Runtime/Rendering/Spike/SpikeBenchmark*.cs` |
| Cost levers (Phase 1b): density falloff, widening, shadow caster presets, resolution and levers benchmarks | Done: measurements in `Docs/Measurements/Phase1b`, decisions in design 16.1 | `Runtime/Rendering/Spike`, `Shaders/Spike/SpikeDensity.hlsl` |
| Generation, layers, terrain adapter, wind, interaction | Not started (Phases 2 to 8) | design 3 to 8 |

---

## 2. Repository layout

```
Packages/com.gaiagames.diagnostics/    The debug HUD, CSV logger and timings, as an embedded package (independent of the scatter)
Packages/com.gaiagames.scatter/        The scatter system, as an embedded package (contents: package internals); depends on diagnostics
  README.md                            For users of the package: requirements, install, quick start (same in both packages)
  Documentation~/Manual/               For users: how to use each part
  Documentation~/Api/                  For users: the public API, generated from the /// comments (Tools/ApiDocs)
  Documentation~/Internals/            For maintainers: how it works inside
Assets/
  Prototype/                           Assembly Prototype: FlyCamera
  Prototype/Editor/                    Assembly Prototype.Editor: PrototypeBuild, SpikeSceneBuilder
  Prototype/Editor/Experiments/        One-off Unity behaviour checks (ShaderBranchingExperiment and its test shaders)
  Scenes/Bootstrap.unity               First scene of the build
  Scenes/Spike_Draw.unity              Phase 1 BRG draw spike, second scene of the build
  Settings/                            URP assets (PC_RPAsset, PC_Renderer), volume profiles
  Settings/Scatter/                    ScatterQuality_RTX3060Ti, ScatterQuality_RTX5070Ti
  Settings/Diagnostics/                DiagnosticsTargets_RTX3060Ti, DiagnosticsTargets_RTX5070Ti
Docs/                                  Design, this guide, coding rules, git workflow
Docs/Implementation/                   Implementation plan: README (progress, rules), one file per phase
Docs/Measurements/                     Benchmark CSVs and probe reports, one folder per phase, with a README
Tools/ApiDocs/                         Generator of the packages' API reference (DocFX): config, filter, script
dotnet-tools.json                      .NET local tools of the repository: DocFX, pinned
Builds/                                Player builds, and the API generator's work files (ignored by git)
```

**Rule:** everything that is part of the scatter system goes in the scatter package, and the debug HUD and generic measuring tools in the diagnostics package. Content used only by the prototype (mock terrain, test scenes, player) goes in `Assets`. The package never references `Assets`.

---

## 3. Assemblies

Each code folder has an **Assembly Definition** (`.asmdef`): Unity compiles the folder into its own DLL. This gives faster recompiles, and above all **dependencies that the compiler enforces**: an assembly can only use the assemblies it references, and references cannot form a cycle. The packages' own assemblies are described in their internals: [scatter](../Packages/com.gaiagames.scatter/Documentation~/Internals/README.md#folders-and-assemblies), [diagnostics](../Packages/com.gaiagames.diagnostics/Documentation~/Internals/README.md#folders-and-assemblies).

```mermaid
flowchart TB
    INPUT["Unity.InputSystem"]
    DG["GaiaGames.Diagnostics.Runtime<br/>diagnostics package"]
    RT["GaiaGames.Scatter.Runtime<br/>scatter package"]
    ED["GaiaGames.Scatter.Editor<br/>scatter package, Editor only, no script today"]
    PR["Prototype<br/>Assets, all platforms"]
    PE["Prototype.Editor<br/>Assets, Editor only"]

    DG --> RT
    RT --> PR
    INPUT --> PR
    PR --> PE
    DG --> PE
    ED --> PE
```

An arrow "A → B" means "B references A".

| Assembly | Platforms | Role |
|---|---|---|
| `Prototype` | all | Prototype-only runtime code (`FlyCamera`). |
| `Prototype.Editor` | Editor | Prototype-only editor code: build script, spike scene builder (uses the public spike classes of the scatter package and the debug HUD of the diagnostics package). |

---

## 4. Prototype content

**Scene `Assets/Scenes/Bootstrap.unity`**: camera with `FlyCamera`, directional light, ground plane, debug HUD (with both diagnostics targets assets). First scene of the build.

**Scene `Assets/Scenes/Spike_Draw.unity`** (Phase 1): a copy of Bootstrap with a 150 m ground, the `ScatterSpike` driver (with the HUD and both quality tiers: it adds the Scatter group to the HUD) and the `SpikeBenchmark` component ([spike internals](../Packages/com.gaiagames.scatter/Documentation~/Internals/Spike.md), keys F3 to F12 in its "Controls" section). Second scene of the build. Created again, with the spike resources asset and the BRG variants setting, by **Scatter Prototype > Create Spike Content** (`Prototype.Editor.SpikeSceneBuilder`, also from the command line with `-executeMethod Prototype.Editor.SpikeSceneBuilder.CreateSpikeContent`).

**Debug HUD**: F1 shows or hides it, F2 records a CSV ([Manual: Debug HUD](../Packages/com.gaiagames.diagnostics/Documentation~/Manual/DebugHud.md)). On Windows, the HUD CSV files of this project are in `%USERPROFILE%\AppData\LocalLow\GaiaGames\GrassRendering\DiagnosticsLogs`; the spike benchmark CSVs and the GPU marker probe reports are in `...\GrassRendering\ScatterLogs`.

**Quality tiers** (`Assets/Settings/Scatter`): `ScatterQuality_RTX3060Ti` for Unity quality level 0 (default) and `ScatterQuality_RTX5070Ti` for level 1, with the starting values of the [Manual](../Packages/com.gaiagames.scatter/Documentation~/Manual/QualityTiers.md#starting-values). Both quality levels use the URP asset `PC_RPAsset` for now. All values are starting points, tuned in Phase 9.

**Diagnostics targets** (`Assets/Settings/Diagnostics`): `DiagnosticsTargets_RTX3060Ti` (frame target 16.7 ms) for Unity quality level 0 and `DiagnosticsTargets_RTX5070Ti` (8.3 ms) for level 1, no URP pass limit ([Manual: targets](../Packages/com.gaiagames.diagnostics/Documentation~/Manual/DebugHud.md#targets)).

**`FlyCamera`** (Input System):

| Input | Action |
|---|---|
| W A S D | Move |
| Q / E | Down / up |
| Right mouse button | Look around |
| Shift | Move faster (x5) |
| Mouse wheel | Change the base speed (0.5 to 500 m/s) |

**Experiments** (`Assets/Prototype/Editor/Experiments`): checks of Unity behaviour the package relies on, run again after a Unity upgrade. `ShaderBranchingExperiment` tests how shader keywords build as variants and as dynamic branches with a Shader Build Settings override (results in the [Unity concepts](../Packages/com.gaiagames.scatter/Documentation~/Internals/UnityConcepts.md#shader-keywords)). Run it with the Editor closed: `-batchmode -executeMethod Prototype.Editor.Experiments.ShaderBranchingExperiment.Run`; it changes the Shader Build Settings during the run, restores them, and writes `Logs/ShaderBranchingExperiment.txt`. Unity then rewrites `ProjectSettings/GraphicsSettings.asset` with the same content and other line endings: undo that with `git checkout -- ProjectSettings/GraphicsSettings.asset`.

**Measurements** (`Docs/Measurements`): the benchmark CSVs and probe reports of Phase 1 and 1b, each folder with a README of how they were made.

---

## 5. Project settings that matter

| Setting | Value | Why |
|---|---|---|
| Company / product name | GaiaGames / GrassRendering | Give `Application.persistentDataPath` (CSV folder) |
| Render pipeline | URP, `PC_RPAsset`, Forward+ renderer | design 1 |
| Colour space | Linear | |
| Windows graphics APIs | Direct3D 12, then Vulkan | Compute shaders and indirect draws |
| Frame Timing Stats | On | CPU and GPU times in players (HUD) |
| Strict shader variant matching | On | In players, a missing shader variant draws with the error shader (magenta) and logs the shader and keywords, instead of silently using the closest variant. Makes stripped variants (for example the BRG variants) visible at once. |
| `PC_Renderer` > Depth Priming Mode | Auto | SSAO (source DepthNormals) already runs a DepthNormals prepass of the blades: priming reuses that depth in the colour pass (ZTest Equal), so overlapping blades are shaded once at no extra vertex cost. Needs MSAA off (it is). On/off measured in Phase 9 (design 8.1). |
| Graphics Settings > BatchRendererGroup Variants | Keep All (`m_BrgStripping: 2`) | The default strips the `DOTS_INSTANCING_ON` variants BRG draws with when Entities Graphics is not installed (Phase 1 finding). Set by **Scatter Prototype > Create Spike Content**. |
| Active input handling | Input System only | The HUD also supports the legacy Input Manager |
| Incremental GC | On | Shorter GC pauses |
| Enter Play Mode | Without domain reload | Fast iteration. Static fields are **not** reset between plays: reset them explicitly. |
| VSync | Off in both tiers | Frame times are measured, not capped |

---

## 6. Tests

The tests are those of the two packages; their list and conventions are in the internals of each: [scatter](../Packages/com.gaiagames.scatter/Documentation~/Internals/README.md#tests), [diagnostics](../Packages/com.gaiagames.diagnostics/Documentation~/Internals/README.md#tests). Three ways to run them:

| Run | What runs | When |
|---|---|---|
| **Edit Mode** | `GaiaGames.Scatter.Tests` and `GaiaGames.Diagnostics.Tests` in the Editor, without Play mode. No frame loop: `Update` is not called, a `[UnityTest]` can only wait for Editor updates. | On every change (fast): pure logic, allocation tests. |
| **Play Mode in the Editor** | `GaiaGames.Scatter.Tests.PlayMode` and `GaiaGames.Diagnostics.Tests.PlayMode`. The Test Runner enters Play mode in a temporary empty scene, runs the tests with the frame loop, then restores your scene. | When code depends on frames: MonoBehaviours, UI, GPU work. |
| **Play Mode in a player** | The same Play Mode tests, in a temporary Windows player that Unity builds, runs and closes; the results come back to the Editor. | Before closing a phase, and for rendering work: shader variant stripping (strict matching is on), frame timing, other player-only behaviour. |

- GPU tests need a graphics device: never run the tests with `-nographics`.
- "Enter Play Mode without domain reload" is on (section 5): static fields keep their values between Play Mode runs, test runs included.

How to run them: **Window > General > Test Runner** in the Editor (**Run all in player** for the player run), or the command lines in the [README](../README.md#command-line).

---

## 7. Building and the API documentation

**Scatter Prototype > Build Windows Player** in the Editor, or `Prototype.Editor.PrototypeBuild.BuildWindows` from the command line ([README](../README.md#command-line)). It builds the enabled scenes of the build settings into `Builds/Windows/GrassRendering.exe` and exits with code 1 in batch mode if the build fails.

**Scatter Prototype > Build Spike Development Player** (`Prototype.Editor.PrototypeBuild.BuildSpikeDevelopment`): a development build of `Spike_Draw` alone, in `Builds/WindowsSpikeDevelopment`. The Frame Debugger and the Profiler of the Editor can attach to it (target dropdown at the top of their window). The spike benchmark flags are listed in the [spike internals](../Packages/com.gaiagames.scatter/Documentation~/Internals/Spike.md#benchmark).

**API reference** (`Tools/ApiDocs`): each package's public API, generated from the `///` comments with [DocFX](https://dotnet.github.io/docfx/) as Markdown, and committed in `Documentation~/Api` of the package (one page per type, a `README.md` index). It reads on GitHub, in an IDE and inside the package. The Phase 1 spike namespace is left out (`filterConfig.yml`): it is test code that will be removed.
- **When:** after a change to a public type or member, or to its `///` comment, run `./Tools/ApiDocs/Build-ApiDocs.ps1` (PowerShell 7) and commit `Documentation~/Api` with the code. `-Check` writes nothing and fails (exit code 1) when the pages are out of date, with the list of pages. The Unity Editor may stay open.
- **Needs:** the .NET SDK, and the project opened in Unity once (it reads the compiled packages of `Library/ScriptAssemblies`). The Unity install is found from Unity Hub, or given with `-UnityEditorPath`.
- **What it does:** restores DocFX (version pinned in `dotnet-tools.json`), copies the Unity reference assemblies into `Builds/ApiDocs/references`, writes `Tools/ApiDocs/docfx.local.json` (ignored by git), runs DocFX, then turns its output into GitHub Markdown: `<see cref>` become links to the page and member (or code text for a Unity or .NET type), links between the two packages are relative paths, and the "Inherited Members" lists of Unity base classes are dropped.
- **Warnings:** DocFX's own, and every **public member without a `///` summary** (CodingRules 6).

---

## 8. Known issues

- The player log reports `Hidden/Universal Render Pipeline/DBufferClear shader is not supported` at startup (URP template content; decals are not used). To check in Phase 8.

---

## 9. Keeping this guide up to date

Update this guide **in the same change** when the prototype repository changes: a folder, a scene, prototype code, a project setting, how tests or builds run. Changes inside the package go to the package documentation instead (`Docs/CodingRules.md`, section 6). Describe what exists, not what is planned. The plan stays in the implementation plan, and the reasons stay in the design.
