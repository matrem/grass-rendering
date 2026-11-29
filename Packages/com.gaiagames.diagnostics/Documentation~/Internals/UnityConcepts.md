# Unity concepts used by the package

Part of the [package internals](README.md).

The Unity APIs the package relies on that are not obvious at first sight: what each does, how the package uses it, and its pitfalls. Code comments point here with `UnityConcepts: <entry>`. Unity version: 6000.6, URP and Core RP 17.6.

Contents: [Profiling markers](#profiling-markers) · [Profiler recorders](#profiler-recorders) · [Frame timing](#frame-timing) · [Panel Renderer](#panel-renderer)

---

## Profiling markers

Names around CPU code or GPU commands, shown in the Profiler, the Frame Debugger and GPU tools, and readable as times.

- **`ProfilingSampler`** (Core RP, `UnityEngine.Rendering`): a named marker that also works inside command buffers. URP wraps each of its passes in one. Its constructor allocates: create it once.
- **Reading the times.** Set `sampler.enableRecording = true` while you need the times: Unity then creates the recorders of the marker (CPU and GPU, with GPU timestamp queries) and starts them; `false` stops them. `sampler.gpuElapsedTime` and `cpuElapsedTime` return the last measured times in milliseconds, **a few frames late** (the GPU result arrives later). 0 means not measured yet: read it through `GpuTime.MeasuredOrNaN`. Do not use `gpuSampleCount`: it throws while the recorder is empty (Core RP 17.6).
- **Sharing a marker.** A `ProfilingSampler` created with the same name as one of URP's markers reads URP's times: that is how `UrpPassTimings` measures URP's passes. Each `ProfilingSampler` object starts and stops its own recorders, and Core RP 17.6 marks them as shared between samplers of the same marker without documenting what stopping one does to the others. So `UrpPassTimings` keeps one static set of samplers for all its instances.
- **Where times exist.** Markers exist in the Editor and in development players, not in release players. In players, only some markers have a GPU time (the camera, the main light shadows, SSAO; not the Render Graph pass markers): `GpuMarkerProbe` lists them.

Used by: `UrpPassTimings`.

## Profiler recorders

`Unity.Profiling.ProfilerRecorder` reads a profiler counter or marker from code.

- `ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame")` reads the managed bytes allocated in the last frame (`LastValue`). Not available in release players.
- Created with `ProfilerRecorderOptions.GpuRecorder` on a marker handle, it reads the marker's GPU time. `ProfilerRecorderHandle.GetAvailable` lists every marker: `GpuMarkerProbe` uses both to find which markers have a GPU time.
- A recorder must be disposed.

Used by: `FrameStatsSampler`, `GpuMarkerProbe`.

## Frame timing

`FrameTimingManager` gives the CPU and GPU time of whole frames.

- Call `FrameTimingManager.CaptureFrameTimings()` once per frame, then `GetLatestTimings(1, array)`: it returns the frame **four frames back** (no data for the current frame), because GPU timings are not available at the end of a frame on most platforms.
- `cpuFrameTime` (whole CPU frame), `cpuMainThreadFrameTime`, `cpuRenderThreadFrameTime` (the two threads run in parallel), `gpuFrameTime`.
- **A GPU time of 0 means no result.** The four-frame delay does not guarantee a GPU time for every frame: "the GPU might not have any available resources to return the results, or might fail to return them correctly. In that case the GPU timings are reported as zero" (Unity 6000.6 Manual, Frame Timing Manager). `FrameStatsSampler` turns that 0 into NaN with `GpuTime.MeasuredOrNaN`. Seen in the Editor at about 200 fps: about one frame in five.
- Players need **Player Settings > Frame Timing Stats**. When not available, the package shows NaN ("-").

Used by: `FrameStatsSampler`, `GpuTime`.

## Panel Renderer

`PanelRenderer` is the Unity 6000.6 UI Toolkit component that draws a UI panel (it replaces UI Document).

- It does not expose its root element. `RegisterUIReloadCallback(callback)` gives it: Unity calls the callback at once if the panel is already loaded, then after every UI reload. A reload can rebuild the root, so elements are attached again there.
- **Turning it off and on.** A disabled `PanelRenderer` neither updates nor draws its panel: the HUD turns it off while hidden. Turned on again, it keeps the same root with its elements, and it does **not** call the reload callback (seen in Unity 6000.6.10f1, Play Mode test `Hud_ReattachesLabel_AfterDisableAndEnable`). So keep your elements in the root and hide them (`style.display`); an element removed while the panel was off is not attached again.
- Text uses UI Toolkit rich text tags (`<color=#FF5050>`).

Used by: `DebugHud`.
