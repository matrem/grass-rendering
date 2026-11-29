# Diagnostics - package internals

How the package works inside, for the developers who maintain or extend it. Users of the package read the [package README](../../README.md) and the [Manual](../Manual/DebugHud.md) instead.

**Reader:** you know C#, MonoBehaviours and the basics of Unity rendering. You do not need to know SRP internals or the profiling APIs: [UnityConcepts.md](UnityConcepts.md) explains each one the package uses.

Contents: [Folders and assemblies](#folders-and-assemblies) · [One frame](#one-frame) · [Sections](#sections) · [Classes](#classes) · [Where each value comes from](#where-each-value-comes-from) · [Conventions in the code](#conventions-in-the-code) · [Tests](#tests)

## Folders and assemblies

| Folder | Assembly | Content |
|---|---|---|
| `Runtime/` | `GaiaGames.Diagnostics.Runtime` | Everything below, namespace `GaiaGames.Diagnostics`; the HUD prefab, its panel settings and theme |
| `Editor/` | `GaiaGames.Diagnostics.Editor` | Menu **GameObject > GaiaGames > Debug HUD** (`DiagnosticsMenuItems`) |
| `Tests/Editor/` | `GaiaGames.Diagnostics.Tests` | Edit Mode tests |
| `Tests/Runtime/` | `GaiaGames.Diagnostics.Tests.PlayMode` | Play Mode tests |
| `Documentation~/` | | This documentation. The `~` suffix: Unity does not import the folder as assets |

```mermaid
flowchart TB
    CORE["Unity.RenderPipelines.Core.Runtime"]
    INPUT["Unity.InputSystem<br/>optional"]
    RT["GaiaGames.Diagnostics.Runtime<br/>all platforms"]
    ED["GaiaGames.Diagnostics.Editor<br/>Editor only"]
    TE["GaiaGames.Diagnostics.Tests<br/>Edit Mode tests"]
    TP["GaiaGames.Diagnostics.Tests.PlayMode<br/>Play Mode tests"]

    CORE --> RT
    INPUT --> RT
    RT --> ED
    RT --> TE
    RT --> TP
```

An arrow "A → B" means "B references A".

- **No dependency on any other GaiaGames package.** Other packages depend on this one, never the reverse: the scatter package adds its values through a section.
- **`DIAGNOSTICS_INPUT_SYSTEM`** is defined when `com.unity.inputsystem` is installed (`versionDefines` of the runtime assembly). The HUD then reads its keys with the Input System, otherwise with the legacy Input Manager.
- **Core RP only.** The code uses `ProfilingSampler` from Core RP; the package depends on URP because the marker names read by `UrpPassTimings` are URP's.
- **Internals.** Only what a user needs is `public`: the HUD, the targets asset, the section API (`HudSection`, `HudTextWriter`, `CsvColumns`, `CsvRow`) and the measuring tools (with `GpuTime`). The rest is `internal`; both test assemblies see it (`Runtime/AssemblyInfo.cs`).

## One frame

`DebugHud` is a thin component: it owns plain C# objects that do the work and calls them from `Update`, through `Tick`. The steps match the comments of `DebugHud.Tick`.

```mermaid
flowchart TB
    U["DebugHud.Update → Tick"] --> K["Step 1: keys<br/>F1 show or hide, F2 start or stop recording"]
    K --> M{"Measuring?<br/>visible or recording"}
    M -- "no: asleep, stop here" --> Z["Nothing else runs"]
    M -- "yes" --> S["Step 2: FrameStatsSampler.Sample<br/>frame time, CPU main and render, GPU, GC alloc"]
    S --> H[("FrameTimeHistory<br/>last 300 frame times")]
    S --> SS["Step 3: Sample of every section<br/>URP passes reads its profiler markers"]
    SS --> R{"Recording?"}
    R -- "yes" --> C["Step 4: one CsvLogger row<br/>WriteCsv of every section of the recording"]
    R -- "no" --> V
    C --> V{"Visible and refresh due?<br/>Refresh Rate Hz"}
    V -- "yes" --> T["Step 5: HudText.Build<br/>header, then AppendText of every section"]
    T --> L["Label in the Panel Renderer"]
    O["Owner of a section<br/>(for example the scatter driver)"] -. "sets its values" .-> SS
```

Steps 1 to 4 never allocate (checked by a test that wraps `Tick` while recording with a section). Step 5 allocates the HUD string, so it runs only at the refresh rate and only while the HUD is visible. The CSV text is produced only when the file is written, at the end of a recording.

**Sleeping.** Hidden and not recording, the HUD sleeps, so a hidden HUD costs nothing. `UpdateMeasuring` runs when `Visible`, `StartRecording`, `StopRecording`, `OnEnable` or `OnDisable` changes the state. Waking creates the `FrameStatsSampler`, the `FrameSection` and the `UrpPassSection` (whose `UrpPassTimings` starts URP's recorders), and calls `SetActive(true)` on every section, which calls its `OnActivated`. Sleeping calls `OnDeactivated` and releases them. The `PanelRenderer` is enabled only while the HUD is visible: a disabled one neither updates nor draws its panel. Turned on again, it keeps its root and the label in it ([Panel Renderer](UnityConcepts.md#panel-renderer)), so the label is only hidden, never removed, and the reload callback is registered once for the life of the HUD. A section's owner reads `HudSection.IsActive` to measure only while the HUD measures (the scatter turns its cull GPU timing on and off with it). Waking allocates (sampler history, recorders): on a key press or a call, never every frame. The history restarts.

**Order with the owners.** A section's owner sets its values from its own `Update` or `LateUpdate`, which can run before or after the HUD's `Update`. A CSV row therefore holds the values of this frame or of the previous one. That does not matter: the GPU times are already a few frames late.

## Sections

The HUD keeps three lists:

| List | Holds | Changes |
|---|---|---|
| `_registeredSections` | The sections other systems registered | `Register`, `Unregister`. Kept while the HUD is disabled |
| `_sections` | The built-in sections (`FrameSection`, then `UrpPassSection` when its setting is on) while the HUD measures, then the registered ones | Rebuilt when the HUD wakes or sleeps, and on `Register`, `Unregister`. Steps 3 and 5 go through it |
| `_csvSections` | The sections of the current recording | Filled by `StartRecording`. Step 4 goes through it |

**CSV layout.** `StartRecording` clears `CsvColumns` and calls `AddCsvColumns` on every section of `_sections`, in order: each section adds its columns and keeps the indices it gets back. The logger is then given the names (`CsvLogger.SetColumns`; the row buffer is allocated the first time and grows only when a recording has more columns). A section registered during a recording has no indices yet, so it is not in `_csvSections` until the next recording. A section unregistered during a recording leaves `_csvSections` at once: its cells stay empty.

**Built-in sections.** `FrameSection` (always first) reads the HUD's `FrameStatsSampler`. `UrpPassSection` owns a `UrpPassTimings` and reads it in `Sample`. Both are created when the HUD wakes and dropped when it sleeps or is disabled.

## Classes

| Class | Visibility | Role |
|---|---|---|
| `DebugHud` | public | MonoBehaviour of the HUD prefab. Owns the objects below (created when it wakes, freed when it sleeps or is disabled; see Sleeping), handles the keys, writes the CSV when recording stops or the component is disabled. Holds the section lists. |
| `HudSection` | public | Abstract base of a group of the HUD and its CSV columns: `OnActivated` and `OnDeactivated` (with `IsActive`), `AddCsvColumns`, `Sample`, `WriteCsv`, `AppendText`. |
| `DiagnosticsTargets` | public | ScriptableObject: the frame time target and the URP pass limits of one quality level. Not sealed, so a project can add its own targets. |
| `HudTextWriter` | public | Formatting helpers over a `StringBuilder`: groups, rows, times, counts, bytes, red over a limit, `-` for not measured. Gives the current targets to the sections. |
| `CsvColumns`, `CsvRow` | public | The column layout of a recording, and the row of the current frame given to `WriteCsv` (a struct over the logger). |
| `CsvLogger` | public | Rows of numbers in a buffer allocated up front. Recording never allocates; rows past the capacity are counted as dropped. Unset cells are NaN, written as empty cells. `WriteTo` and `WriteToFile` produce the text, with dot decimals. |
| `FrameStatsSampler`, `FrameStats` | public | Reads `FrameTimingManager` (CPU and GPU times, a few frames late) and the profiler counter "GC Allocated In Frame" once per frame ([Frame timing](UnityConcepts.md#frame-timing), [Profiler recorders](UnityConcepts.md#profiler-recorders)). Values not available are NaN (-1 for GC). |
| `FrameTimeHistory` | public | Ring buffer of frame times: average, worst, nearest-rank percentile (quickselect on a preallocated scratch array). |
| `UrpPassTimings`, `UrpPassTimes` | public | GPU time of URP's passes through `ProfilingSampler`s of the same names as URP's markers ([Profiling markers](UnityConcepts.md#profiling-markers)). The samplers are static and shared by every instance, with a count of instances: recording starts with the first instance and stops when the last one is disposed. Reset at `SubsystemRegistration` (Enter Play Mode without domain reload). |
| `GpuTime` | public | `MeasuredOrNaN`: a GPU time reported by Unity, or NaN when Unity reports 0 (no result for that frame). Used for the frame GPU time, the URP passes and the scatter cull time. |
| `GpuMarkerProbe` | public | Attaches a GPU recorder to every Render marker, records some frames, reports the markers with GPU time, slowest first. Used to choose `UrpPassTimings`' marker names. |
| `FrameSection`, `UrpPassSection` | internal | The built-in groups "Frame" and "URP passes". |
| `HudText` | internal | Builds the whole text: header, quality level and frame target, every section, CSV recording state. |

**UI.** The HUD is a UI Toolkit `Label` drawn by a **Panel Renderer**, with `DebugHudPanelSettings` and the `DebugHudTheme` theme. The label is attached to the panel root from the UI reload callback ([Panel Renderer](UnityConcepts.md#panel-renderer)).

## Where each value comes from

| HUD value | Source | What it measures |
|---|---|---|
| FPS, frame, p99, worst | `Time.unscaledDeltaTime`, over the history | Time between two frames: everything, waits included, and in the Editor the Editor's own work |
| CPU | `FrameTimingManager` `cpuFrameTime` | CPU duration of the frame, waits included |
| main | `cpuMainThreadFrameTime` | Main thread, from the start of the frame until its work is done |
| render | `cpuRenderThreadFrameTime` | Render thread, from the start of its work until Present |
| GPU | `gpuFrameTime` | GPU time of the whole frame |
| GC alloc in frame | `ProfilerRecorder` "GC Allocated In Frame" | Managed bytes allocated in the previous frame |
| camera | marker `ExecuteRenderGraph` | Everything URP renders for the camera. Editor and development players |
| shadows, SSAO | markers `MainLightShadow`, `SSAO` | Main light shadow maps; SSAO (not its DepthNormals prepass). Editor and development players |
| depth, colour, motion vectors | markers `DrawDepthNormalPrepass`, `DrawOpaqueObjects`, `DrawMotionVectors` | Render Graph pass markers: a GPU time in the Editor only, whatever the graphics threading mode |

Comparing with the Unity Profiler:
- In Play Mode in the Editor, `FrameTimingManager` measures the whole frame, Editor work included (`PlayerLoop` + `EditorLoop` in the Profiler). The GPU time includes the Scene view.
- The Profiler's GPU Usage module shows the same markers.
- In players, depth + colour = camera - shadows - SSAO; a finer split needs PIX or Nsight Graphics.
- Real numbers come from a development player.

## Conventions in the code

- **Numbered steps.** Every per-frame method lists its steps in its summary and repeats the numbers in the body (`// 1.`). The diagram above uses the same steps.
- **`UnityConcepts: <entry>`** in a comment points to an entry of [UnityConcepts.md](UnityConcepts.md).
- **No allocation per frame.** Everything is allocated at startup or when a recording starts; every per-frame method has a test `Assert.That(() => ..., Is.Not.AllocatingGCMemory())`. A section's `Sample` and `WriteCsv` must not allocate either: give each section such a test.
- **"Not measured" is NaN** (or a negative count): shown as `-`, written as an empty CSV cell.

## Tests

| Assembly | Tests |
|---|---|
| `GaiaGames.Diagnostics.Tests` (Edit Mode) | `FrameTimeHistoryTests` (nearest-rank percentile, few samples, wrap-around past capacity, no allocation), `FrameStatsSamplerTests` (no allocation), `CsvLoggerTests` (header and rows, NaN and unset cells empty, dot decimal under a comma-decimal culture, dropped rows, new column layout, no allocation), `HudTextWriterTests` (times, counts and bytes: format, red over the limit, `-` when not measured; groups and rows; dot decimal), `HudTextTests` (header, quality level and frame target, sections in order, CSV recording state; Frame group: red over the target, `-` for NaN, GC allocation red; Frame CSV columns, no allocation), `UrpPassTimingsTests` (NaN before any frame, no allocation; two instances, disposing one keeps the other; URP passes section columns, text, no allocation) |
| `GaiaGames.Diagnostics.Tests.PlayMode` (Play Mode) | `DebugHudTests` (samples frames; label attached by the Panel Renderer, whether the panel loads before or after the HUD; attached again after disable and enable, panel off while disabled; `Visible` hides the label and turns the panel off, showing it again attaches the label; hidden, the HUD sleeps (sampler and URP recorders released, sections deactivated and not sampled, history restarted when shown); recording while hidden measures without the panel, then sleeps; a section registered while asleep is activated when shown, `Unregister` deactivates it; `Tick` does not allocate while asleep; a registered section is sampled every frame and shown after the built-in groups, and is gone after `Unregister`; CSV written by `StopRecording` with the section's column, and when the HUD is disabled while recording; a section registered during a recording joins the next one; a section unregistered during a recording leaves its column empty; `Tick` while recording with a section does not allocate), `GpuMarkerProbeTests` (a camera rendering a cube: the probe finds Render markers with GPU time) |

- Allocation tests need `using UnityEngine.TestTools.Constraints;` and the alias `using Is = UnityEngine.TestTools.Constraints.Is;` (Test Framework 1.8).
- GPU tests need a graphics device: never run the tests with `-nographics`.
- Play Mode tests also run in players: no `UnityEditor` API in them.
- The CSV files written by the tests are deleted by the tests.
