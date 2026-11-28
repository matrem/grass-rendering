# Diagnostics internals

Part of the [package internals](README.md). How the debug HUD is used: [Manual: Debug HUD](../Manual/DebugHud.md).

The diagnostics measure the frame and the scatter, show the values on screen and record them to CSV (design 12.1). They live in `Runtime/Diagnostics`, namespace `Scatter.Diagnostics`.

## One frame

`ScatterDebugHud` is a thin component: it owns plain C# objects that do the work, and calls them from its `Update`. The steps match the comments of `ScatterDebugHud.Update`.

```mermaid
flowchart TB
    U["ScatterDebugHud.Update"] --> K["Step 1: keys<br/>F1 show or hide, F2 start or stop recording"]
    K --> S["Step 2: FrameStatsSampler.Sample<br/>frame time, CPU main and render, GPU, GC alloc"]
    S --> H[("FrameTimeHistory<br/>last 300 frame times")]
    S --> R{"Recording?"}
    R -- "yes" --> C["Step 3: FrameCsvColumns.AddRow<br/>one row in ScatterCsvLogger"]
    R -- "no" --> V
    C --> V{"Visible and refresh due?<br/>4 Hz"}
    V -- "yes" --> T["Step 4: ScatterHudText.Build<br/>text, values over the tier targets in red"]
    T --> L["Label in the Panel Renderer"]
    D["Scatter driver<br/>(today ScatterSpike)"] -. "StageTimings, StatusText" .-> U
```

Steps 1 to 3 never allocate (checked by tests). Step 4 allocates the HUD string, so it runs only at 4 Hz and only while the HUD is visible. The CSV text is produced only when the file is written, at the end of a recording.

**Order with the scatter driver.** The driver sets `StageTimings` from its own update, which can run before or after the HUD's `Update`. A CSV row therefore holds the timings of this frame or of the previous one. That does not matter: the GPU times are already a few frames late.

## Classes

| Class | Visibility | Role |
|---|---|---|
| `ScatterDebugHud` | public | MonoBehaviour on the HUD prefab. Owns the objects below (created in `OnEnable`, freed in `OnDisable`), handles the keys, writes the CSV when recording stops or the component is disabled. Receives `StageTimings` and `StatusText` from the scatter driver. |
| `FrameStatsSampler` | internal | Reads `FrameTimingManager` (CPU and GPU times, a few frames late) and the profiler counter "GC Allocated In Frame" once per frame ([Frame timing](UnityConcepts.md#frame-timing), [Profiler recorders](UnityConcepts.md#profiler-recorders)). Values not available are `NaN` (-1 for GC). |
| `FrameStats` | internal | Plain struct: the whole-frame values of one frame. |
| `FrameTimeHistory` | internal | Ring buffer of frame times: average, worst frame, 99th percentile (quickselect on a preallocated scratch array). Also used by the spike benchmark recorder. |
| `ScatterStageTimings` | public | The scatter timings: CPU main, generation, cull, depth, colour, shadows, motion vectors, camera, SSAO. `NaN` = not measured. |
| `ScatterCsvLogger` | internal | Rows of numbers in a buffer allocated at construction. Recording never allocates; rows past the capacity are counted as dropped. `WriteTo` and `WriteToFile` produce the text, with dot decimals. |
| `FrameCsvColumns` | internal | Column indices and names of the per-frame CSV, and `AddRow` to fill one row. Later phases append their columns here. |
| `ScatterHudText` | internal | Builds the HUD text with a reused `StringBuilder`, from the frame values, the scatter timings and the tier. Values over the tier targets are wrapped in a red rich text tag. |
| `UrpPassTimings` | public | GPU time of URP's work through `ProfilingSampler`s of the same names as URP's markers ([Profiling markers](UnityConcepts.md#profiling-markers)): camera (`ExecuteRenderGraph`), shadows (`MainLightShadow`) and SSAO in the Editor and development players; depth (`DrawDepthNormalPrepass`), colour (`DrawOpaqueObjects`) and motion vectors (`DrawMotionVectors`) in the Editor only. Whole-pass totals. 0 ms is read as not measured. |
| `GpuMarkerProbe` | public | Attaches a GPU recorder to every Render marker, records some frames, reports the markers with GPU time, slowest first. Used to choose `UrpPassTimings`' marker names. |

**UI.** The HUD is a UI Toolkit `Label` drawn by a **Panel Renderer**, with `ScatterHudPanelSettings` and the `ScatterHudTheme` theme. The label is attached to the panel root from the UI reload callback ([Panel Renderer](UnityConcepts.md#panel-renderer)).

## Where each HUD value comes from

| HUD value | Source | What it measures |
|---|---|---|
| FPS, frame, p99, worst | `Time.unscaledDeltaTime`, over the history | Time between two frames: everything, waits included, and in the Editor the Editor's own work |
| CPU | `FrameTimingManager` `cpuFrameTime` | CPU duration of the frame, waits included |
| main | `cpuMainThreadFrameTime` | Main thread, from the start of the frame until its work is done |
| render | `cpuRenderThreadFrameTime` | Render thread, from the start of its work until Present |
| GPU | `gpuFrameTime` | GPU time of the whole frame |
| GC alloc in frame | `ProfilerRecorder` "GC Allocated In Frame" | Managed bytes allocated in the previous frame |
| Scatter CPU main | the scatter driver (today `ScatterSpikeSystem.TickCpuMs`, a `Stopwatch` around `Tick`) | Our own CPU work, not URP's rendering |
| cull | `ProfilingSampler` "Scatter Cull" of the spike | GPU time of the cull compute |
| camera, shadows, SSAO, depth, colour, motion vectors | `UrpPassTimings` | GPU time of URP's markers in the last measured frame |

Comparing with the Unity Profiler:
- In Play Mode in the Editor, `FrameTimingManager` measures the whole frame, Editor work included (`PlayerLoop` + `EditorLoop` in the Profiler). The GPU time includes the Scene view, which also draws the BRG content.
- The Profiler's GPU Usage module shows the same markers: `Scatter Cull`, `ExecuteRenderGraph`, `MainLightShadow`, `SSAO`.
- Real numbers come from a development player.
