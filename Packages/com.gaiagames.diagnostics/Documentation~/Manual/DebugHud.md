# Debug HUD

Part of the [Diagnostics manual](../../README.md#documentation).

The debug HUD shows, on screen, how long each frame takes, where the GPU time goes in URP, and the values other systems add. It can also record the same values to a CSV file, one row per frame, for later analysis.

Contents: [Add it to a scene](#add-it-to-a-scene) · [Targets](#targets) · [What it shows](#what-it-shows) · [Record a CSV](#record-a-csv) · [Add your own section](#add-your-own-section) · [Other tools](#other-tools) · [Limits](#limits)

## Add it to a scene

1. **GameObject > GaiaGames > Debug HUD**. This adds the `DebugHud` prefab: a `DebugHud` component and a **Panel Renderer** that draws its text.
2. Optional: set the targets ([Targets](#targets)).
3. Press Play.

| Setting | Default | Meaning |
|---|---|---|
| Title | DEBUG HUD | First word of the header line |
| Targets Per Quality Level | empty | Targets asset of each Unity quality level ([Targets](#targets)). Empty: nothing is red except GC allocations |
| Urp Pass Timings | on | Show and record the "URP passes" group |
| History Frames | 300 | Frames kept for the average, 99th percentile and worst frame |
| Refresh Rate Hz | 4 | How often the text is rebuilt (the **refresh rate**), in times per second |
| Visible On Start | on | HUD shown when the scene starts |
| Csv Capacity Frames | 36000 | Rows kept while recording (10 minutes at 60 FPS); later rows are dropped and counted |
| Toggle Key / Record Key | F1 / F2 | Show or hide; start or stop recording |

## Targets

A **Diagnostics Targets** asset holds the limits of one class of hardware. A value over its limit is shown in red.

1. **Assets > Create > GaiaGames > Diagnostics Targets**, one asset per class of hardware (for example `DiagnosticsTargets_RTX3060Ti`).
2. Set the values below. A limit of 0 means "no limit".
3. In the **Debug Hud** component, fill **Targets Per Quality Level** with one asset per Unity quality level, in the order of **Project Settings > Quality**. Levels past the end of the list use the last asset.

| Setting | Unit | Compared with |
|---|---|---|
| Frame Time Target Ms | ms | Average frame time, 99th percentile, worst frame, CPU and GPU frame times. 16.7 = 60 FPS |
| Camera, Shadows, Ssao, Depth, Colour, Motion Vectors Gpu Limit Ms | ms | The matching row of the "URP passes" group |

The class is not sealed: to give your own sections their targets, derive an asset class from `DiagnosticsTargets` and read it in your section ([Add your own section](#add-your-own-section)).

## What it shows

| Group | Values |
|---|---|
| Header | The keys, the current quality level and its frame time target |
| Frame | FPS, average frame time, 99th percentile, worst frame (over the history); CPU frame time (main and render thread), GPU frame time; GC allocated in the frame |
| URP passes | GPU time of URP's camera, main light shadows and SSAO; depth prepass, colour pass and motion vectors in the Editor only. "-" means not measured |
| Your sections | One group per registered section, in the order they were registered |
| CSV recording | Rows recorded / capacity, and dropped rows (while recording only) |

**Red** means the value is over the target of the current quality level, or that the frame allocated managed memory.

How to read the values:
- **CPU is not main + render.** The main thread prepares the next frame while the render thread submits the current one: they run at the same time.
- **The values are not per frame.** Times are averaged over the history, the text changes at the [refresh rate](#add-it-to-a-scene), and the CPU and GPU times arrive a few frames late. Use the Unity Profiler to look at one frame.
- **In the Editor, the frame includes the Editor's own work** (Scene view, Inspector). Real numbers come from a development player.
- **The URP pass times include everything the pass draws.** For example, the colour pass time covers the terrain, the props and the scatter together, not the scatter alone. To see one system's cost, compare the pass time with that system turned off, or read the system's own section (the scatter shows its cull and generation times).
- **A hidden HUD costs nothing.** Hidden (F1) and not recording, the HUD sleeps: it only checks its keys, its panel is off, its recorders are released, and the sections stop measuring. When it is shown again, the average and percentiles restart and the GPU times come back after about four frames. Shown, the HUD costs a little: hide it when you measure by eye. Recording while hidden measures without drawing the HUD.

## Record a CSV

**F2** starts recording, **F2** again stops and writes the file. Disabling the HUD also writes it. The Unity console logs the path.

- Folder: `Application.persistentDataPath/DiagnosticsLogs`. On Windows: `%USERPROFILE%\AppData\LocalLow\<company>\<product>\DiagnosticsLogs`.
- File: `frames_<yyyyMMdd_HHmmss>.csv`, one row per frame, dot decimals. An empty cell means "not measured". `gpuFrameMs` is empty now and then, more often at high frame rates: Unity did not get the GPU timing of that frame.
- Columns: `frame`, `frameTimeMs`, `cpuFrameMs`, `cpuMainThreadMs`, `cpuRenderThreadMs`, `gpuFrameMs`, `gcAllocatedInFrameBytes`; then the URP passes: `cameraGpuMs`, `shadowsGpuMs`, `ssaoGpuMs`, `depthGpuMs`, `colourGpuMs`, `motionVectorsGpuMs`; then the columns of each section.
- The columns are fixed when a recording starts: a section registered during a recording appears in the next one.

For measurements, record with the HUD hidden: building the HUD text allocates a little memory, recording does not.

## Add your own section

A section is one group of the HUD and its CSV columns. Derive from `HudSection`, override its methods, and register an instance with the HUD:

```csharp
using GaiaGames.Diagnostics;

// One group "Enemies": a count, red when over 200, and one CSV column.
public sealed class EnemyHudSection : HudSection
{
    public int ActiveCount;      // set by the owner every frame
    private int _countColumn;

    // When a recording starts: add the columns, keep their indices.
    public override void AddCsvColumns(CsvColumns columns) => _countColumn = columns.Add("activeEnemies");

    // Every frame while recording. Must not allocate.
    public override void WriteCsv(CsvRow row) => row.Set(_countColumn, ActiveCount);

    // At the HUD refresh rate, while the HUD is visible.
    public override void AppendText(HudTextWriter text)
    {
        text.BeginGroup("Enemies").BeginRow().AppendCount("active ", ActiveCount, 200);
    }
}

public sealed class EnemyManager : MonoBehaviour
{
    [SerializeField] private DebugHud _hud;   // optional, assigned in the Inspector
    private readonly EnemyHudSection _section = new EnemyHudSection();

    private void OnEnable() { if (_hud != null) _hud.Register(_section); }
    private void OnDisable() { if (_hud != null) _hud.Unregister(_section); }
    // Measure only while the HUD shows or records the section: a hidden HUD costs nothing.
    private void LateUpdate() { if (_section.IsActive) _section.ActiveCount = CountActiveEnemies(); }
}
```

A section gets its values in one of two ways:
- **Set by its owner** (the example above). The system that has the values, here `EnemyManager`, writes them into the section from its own `LateUpdate`. The section only shows and records them, and its `Sample()` stays empty.
- **Measured by the section itself.** After it is registered, nothing in the game touches the section again: the **HUD alone updates it**, by calling its `Sample()` every frame while it is active. Use this when no system holds the value, for example a profiler recorder or a value kept over several frames. One script still creates and registers the section once, but it never updates it afterwards. The HUD's own URP passes group works this way.

```csharp
// Measured by the section itself: the worst frame time since the last text refresh.
// Only the HUD updates it (Sample every frame, AppendText at the refresh rate); no game code sets its values.
public sealed class WorstFrameSection : HudSection
{
    private float _worstMs;

    // Every frame while the HUD measures (shown or recording). Must not allocate.
    public override void Sample() => _worstMs = Mathf.Max(_worstMs, Time.unscaledDeltaTime * 1000f);

    // At the HUD refresh rate, while the HUD is visible: show the worst frame, then start again.
    public override void AppendText(HudTextWriter text)
    {
        text.BeginGroup("Worst frame").BeginRow().AppendMs("since last refresh ", _worstMs, 0f);
        _worstMs = 0f;
    }
}

// Registered once at startup, never updated by this script afterwards.
public sealed class WorstFrameSetup : MonoBehaviour
{
    [SerializeField] private DebugHud _hud;
    private readonly WorstFrameSection _section = new WorstFrameSection();

    private void OnEnable() => _hud.Register(_section);
    private void OnDisable() => _hud.Unregister(_section);
}
```

| Method | When the HUD calls it | Rule |
|---|---|---|
| `AddCsvColumns(CsvColumns)` | When a recording starts | Add the columns (unique names, camelCase with the unit: `cullGpuMs`), keep the indices |
| `OnActivated()`, `OnDeactivated()` | When the HUD starts and stops measuring the section: shown or recording, then neither; also on `Register` and `Unregister` | Optional: start and stop what the section measures itself (GPU markers, readbacks). Between the two, `IsActive` is true: an owner that measures for the section checks it every frame and measures only while it is true. A hidden HUD then costs nothing |
| `Sample()` | Every frame while active | Optional, for a section measured by itself: the HUD is then the only code that updates it. Leave it empty when the owner sets the values. Must not allocate |
| `WriteCsv(CsvRow)` | Every frame while recording | Set your cells with `row.Set(index, value)`; NaN writes an empty cell. Must not allocate. A GPU time read from Unity goes through `GpuTime.MeasuredOrNaN`: Unity reports 0 when it has no result |
| `AppendText(HudTextWriter)` | At the refresh rate, while visible | Start with `BeginGroup(title)`, one `BeginRow()` per line |

`HudTextWriter` keeps every group alike:

| Helper | Writes |
|---|---|
| `BeginGroup(title)`, `BeginRow()` | An empty line and the title; a new indented line |
| `AppendMs(label, ms, limitMs)` | `label 1.25 ms`, red over `limitMs` (0: no limit), `-` when NaN |
| `AppendCount(label, count, limit)` | `label 42`, red over `limit` (-1: no limit; 0 for a warning that must stay 0), `-` when negative |
| `AppendBytes(label, bytes, limitBytes)` | `label 128 B`, same rules as counts |
| `AppendNumber(value)`, `Append(text)`, `Builder` | A number with two decimals; plain text; the `StringBuilder` itself (rich text tags allowed) |
| `Targets` | The `DiagnosticsTargets` of the current quality level, or null. Cast it to your derived asset class to read your own targets |

Your values may be those of this frame or of the previous one, depending on whether your script runs before or after the HUD. That does not matter for values that are already a few frames late, like GPU times.

## Other tools

| API | Use |
|---|---|
| `DebugHud.Visible`, `StartRecording`, `StopRecording`, `IsRecording`, `LastCsvPath` | Control the HUD from code (for example: hide it during a benchmark) |
| `FrameStatsSampler`, `FrameStats`, `FrameTimeHistory` | Measure frames without the HUD (a benchmark): call `Sample()` once per frame, read `Latest` and the average, percentile and worst of the history |
| `UrpPassTimings`, `UrpPassTimes` | GPU times of URP's passes from your own code: create it when you start measuring (it starts URP's recorders), `Fill(ref times)` once per frame, `Dispose()` when you stop. Several can exist at once |
| `CsvLogger` | Record your own per-frame CSV: rows of numbers in a buffer allocated at startup, written at the end |
| `GpuMarkerProbe` | Lists which GPU timings the running build can measure. Run it again after a Unity or URP upgrade, to check that `UrpPassTimings` still finds its markers |

## Limits

- **GC allocated in frame** is not available in release players ("-"): check it in the Editor or a development build.
- **CPU and GPU times** need Player Settings **Frame Timing Stats**.
- **URP pass times** exist in the Editor and development players only. Players have the camera, shadows and SSAO; depth, colour and motion vectors are measured in the Editor only.
