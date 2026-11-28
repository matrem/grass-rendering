# Debug HUD

Part of the [GPU Scatter manual](../../README.md#manual).

The debug HUD shows, on screen, how long each frame takes and how much of it the scatter uses. It can also record the same values to a CSV file, one row per frame, for later analysis.

Contents: [Add it to a scene](#add-it-to-a-scene) · [What it shows](#what-it-shows) · [Record a CSV](#record-a-csv) · [Send your own values to the HUD](#send-your-own-values-to-the-hud) · [Limits](#limits)

## Add it to a scene

1. **GameObject > Scatter > Debug HUD**. This adds the `ScatterDebugHud` prefab: a `ScatterDebugHud` component and a **Panel Renderer** that draws its text.
2. In the **Scatter Debug Hud** component, fill **Quality Per Level** with one quality tier asset per Unity quality level, in the order of **Project Settings > Quality** ([Quality tiers](QualityTiers.md)). The HUD shows in red the values over the targets of the current tier. Levels past the end of the list use the last asset.
3. Press Play.

| Setting | Default | Meaning |
|---|---|---|
| Quality Per Level | empty | Tier asset of each Unity quality level. Empty: nothing is shown in red |
| History Frames | 300 | Frames kept for the average, 99th percentile and worst frame |
| Refresh Rate Hz | 4 | How often the text is rebuilt |
| Visible On Start | on | HUD shown when the scene starts |
| Csv Capacity Frames | 36000 | Rows kept while recording (10 minutes at 60 FPS); later rows are dropped and counted |
| Toggle Key / Record Key | F1 / F2 | Show or hide; start or stop recording |

## What it shows

| Group | Values |
|---|---|
| Header | The keys, the current quality tier and its frame time target |
| Frame | FPS, average frame time, 99th percentile, worst frame (over the history), CPU frame time (main and render thread), GPU frame time, GC allocated in the frame |
| Scatter timings | CPU main, generation, cull; camera, shadows, SSAO; depth, colour, motion vectors. "-" means not measured |
| CSV recording | Rows recorded / capacity, and dropped rows (while recording only) |

**Red** means the value is over the target of the current tier, or that the frame allocated managed memory.

How to read the values:
- **CPU is not main + render.** The main thread prepares the next frame while the render thread submits the current one: they run at the same time.
- **The values are not per frame.** Times are averaged over the history, the text changes 4 times per second, and the CPU and GPU times arrive a few frames late. Use the Unity Profiler to look at one frame.
- **In the Editor, the frame includes the Editor's own work** (Scene view, Inspector). Real numbers come from a development player.
- **The URP times are whole passes** (camera, shadows, SSAO...): the scatter and everything else drawn in that pass.
- **The HUD costs a little.** Hide it (F1) when you measure by eye.

## Record a CSV

**F2** starts recording, **F2** again stops and writes the file. Disabling the HUD also writes it. The Unity console logs the path.

- Folder: `Application.persistentDataPath/ScatterLogs`. On Windows: `%USERPROFILE%\AppData\LocalLow\<company>\<product>\ScatterLogs`.
- File: `frames_<yyyyMMdd_HHmmss>.csv`, one row per frame, dot decimals.
- Columns: `frame`, `frameTimeMs`, `cpuFrameMs`, `cpuMainThreadMs`, `cpuRenderThreadMs`, `gpuFrameMs`, `gcAllocatedInFrameBytes`, `scatterCpuMainMs`, `generationGpuMs`, `cullGpuMs`, `depthGpuMs`, `colourGpuMs`, `shadowsGpuMs`, `motionVectorsGpuMs`, `cameraGpuMs`, `ssaoGpuMs`. An empty cell means "not measured".

For measurements, record with the HUD hidden: building the HUD text allocates a little memory, recording does not.

## Send your own values to the HUD

From your own frame driver, every frame:

```csharp
using Scatter.Diagnostics;

private ScatterDebugHud _hud;          // assigned in the Inspector
private UrpPassTimings _urpTimings;    // new UrpPassTimings() at startup, Dispose() at the end

private void LateUpdate()
{
    ScatterStageTimings timings = ScatterStageTimings.NotMeasured; // every value "-"
    timings.CpuMainMs = myCpuTimeMs;
    _urpTimings.Fill(ref timings);     // camera, shadows, SSAO, depth, colour, motion vectors
    _hud.StageTimings = timings;
}
```

| API | Use |
|---|---|
| `ScatterDebugHud.StageTimings` | Timings of the "Scatter timings" group and their CSV columns. Fields left at `NaN` show as "-" |
| `ScatterDebugHud.StatusText` | Extra lines under the header (your state, your keys). Rich text allowed. Set it only when it changes |
| `ScatterDebugHud.Visible`, `StartRecording`, `StopRecording`, `LastCsvPath` | Control the HUD from code |
| `UrpPassTimings` | GPU times of URP's passes. Players have the camera, shadows and SSAO only; depth, colour and motion vectors are measured in the Editor only. Release players have none (all "-") |
| `GpuMarkerProbe` | Lists which GPU timings the running build can measure. Run it again after a Unity or URP upgrade, to check that `UrpPassTimings` still finds its markers |

## Limits

- **GC allocated in frame** is not available in release players ("-"): check it in the Editor or a development build.
- **CPU and GPU times** need Player Settings **Frame Timing Stats**.
