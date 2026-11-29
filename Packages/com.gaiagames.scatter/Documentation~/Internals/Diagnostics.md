# Diagnostics internals

Part of the [package internals](README.md). How a user connects the scatter to the HUD: [Manual: Scatter in the debug HUD](../Manual/DebugHud.md).

The debug HUD, the CSV logger and the frame and URP timings are the **Diagnostics** package (`com.gaiagames.diagnostics`), which the scatter depends on. How the HUD works, its frame steps and its sections are in the [diagnostics internals](../../../com.gaiagames.diagnostics/Documentation~/Internals/README.md). The scatter adds its values through one **HUD section** (design 12.1), in `Runtime/Diagnostics`, namespace `GaiaGames.Scatter.Diagnostics`.

## Classes

| Class | Visibility | Role |
|---|---|---|
| `ScatterHudSection` | internal | Derives from the diagnostics `HudSection`. The "Scatter" group: CPU main, generation and cull times, red when over the budgets of its `Quality`, then the driver's `StatusText`; CSV columns `scatterCpuMainMs`, `generationGpuMs`, `cullGpuMs`. Later phases add the blade, memory, streaming and warning rows here (design 12.1). |
| `ScatterStageTimings` | internal | Plain struct: the scatter's own timings of one frame. NaN = not measured. URP's pass times are not here: the HUD's built-in "URP passes" group measures them. |

## One frame

The scatter driver (today `ScatterSpike`, [Spike.md](Spike.md)) owns the section:

```mermaid
flowchart TB
    E["Driver OnEnable"] --> N["new ScatterHudSection<br/>DebugHud.Register"]
    L["Driver LateUpdate, every frame"] --> T["section.Timings = CPU main, cull GPU<br/>section.Quality = tier of the current quality level"]
    L --> S["At the stats rate, HUD visible:<br/>section.StatusText = driver state"]
    H["DebugHud.Update (diagnostics)"] -. "reads the section:<br/>WriteCsv while recording,<br/>AppendText at the HUD refresh rate while visible" .-> T
    D["Driver OnDisable"] --> X["DebugHud.Unregister"]
```

- The driver sets the values in its `LateUpdate`; the HUD reads them in its `Update`, so a CSV row holds the timings of the previous frame. That does not matter: the GPU times are already a few frames late.
- `WriteCsv` does not allocate (checked by a test). `StatusText` is a string built by the driver only when it changes or at the stats rate while the HUD is visible.
- **A hidden HUD costs nothing.** The driver measures the cull GPU time only while the section is active (`HudSection.IsActive`: the HUD shows or records it) or a benchmark runs. Otherwise the `Scatter Cull` marker records nothing (`ScatterSpikeSystem.CullTimingEnabled`) and the cull cell is NaN.
- The spike benchmark does not use the HUD: it measures frames with its own `FrameStatsSampler` and `UrpPassTimings` of the diagnostics package, both created when a run starts and released at its end ([Spike.md: Benchmark](Spike.md#benchmark)).

## Where the scatter values come from

| HUD value | Source | What it measures |
|---|---|---|
| CPU main | the driver (today `ScatterSpikeSystem.TickCpuMs`, a `Stopwatch` around `Tick`) | Our own CPU work, not URP's rendering |
| generation | not built yet (Phase 2) | GPU time of the placer compute |
| cull | `ProfilingSampler` "Scatter Cull" of the spike ([Profiling markers](UnityConcepts.md#profiling-markers)) | GPU time of the cull compute, a few frames late |
