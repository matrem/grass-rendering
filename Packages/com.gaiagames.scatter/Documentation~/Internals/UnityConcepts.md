# Unity concepts used by the package

Part of the [package internals](README.md).

The Unity APIs the package relies on that are not obvious at first sight: what each does, how the package uses it, and its pitfalls. Code comments point here with `UnityConcepts: <entry>`. Unity version: 6000.6, URP and Core RP 17.6.

Contents: [Command buffers](#command-buffers) · [Compute shaders](#compute-shaders) · [Graphics buffers](#graphics-buffers) · [Indirect draws](#indirect-draws) · [BatchRendererGroup](#batchrenderergroup) · [Shader globals and material values](#shader-globals-and-material-values) · [Shader keywords](#shader-keywords) · [Profiling markers](#profiling-markers) · [Profiler recorders](#profiler-recorders) · [Frame timing](#frame-timing) · [AsyncGPUReadback](#asyncgpureadback) · [Panel Renderer](#panel-renderer)

---

## Command buffers

`UnityEngine.Rendering.CommandBuffer`: a list of GPU commands built on the CPU, run later.

- **Recording does no GPU work.** `cmd.DispatchCompute`, `cmd.SetComputeBufferParam`, `cmd.BeginSample`... only add commands to the list. In this package, methods that record are named `Record...` and take the command buffer (design 2, "Record").
- **Values are copied when recorded.** `cmd.SetComputeVectorParam(compute, id, value)` stores `value` in the buffer: changing the C# variable afterwards does not change the command.
- **Executing submits the list.** `Graphics.ExecuteCommandBuffer(cmd)` sends the commands to the GPU queue now (outside a render pass; inside one, the render pipeline executes it). The GPU runs commands in submission order, so a draw submitted later reads what an earlier dispatch wrote.
- **Reuse.** Create the buffer once, `Clear()` it before recording each frame, `Release()` it at the end. Its `name` shows in the Frame Debugger.

Used by: `ScatterSpikeSystem` (one buffer `Scatter Spike`, recorded and executed in `Tick`), `SpikeCuller.Record*`.

## Compute shaders

A compute shader is GPU code that is not a draw: it reads and writes buffers.

- **Kernels.** A kernel is an HLSL function with `[numthreads(X, Y, Z)]`, declared with `#pragma kernel Name`. C# finds it once with `ComputeShader.FindKernel("Name")`.
- **Dispatch.** `DispatchCompute(kernel, groupsX, groupsY, groupsZ)` runs `groups x numthreads` threads. Each thread knows its place through `SV_GroupID` (its group), `SV_GroupIndex` (its index in the group) and `SV_DispatchThreadID` (its global index). The thread count is rounded up to whole groups: threads past the data must return.
- **65535 groups per dimension.** For millions of items the package dispatches a 2D grid of groups and rebuilds the item index in the kernel (`GetInstanceIndex` in `SpikeCull.compute`).
- **Group shared memory and atomics.** `groupshared` variables are shared by the threads of one group; `GroupMemoryBarrierWithGroupSync()` waits until every thread of the group reaches it. `InterlockedAdd` adds atomically and returns the previous value: the cull uses it to reserve slots, first in the group, then once per group in the region counter.
- **Parameters.** `cmd.SetComputeIntParam`, `SetComputeBufferParam`... set values for the following dispatches of that buffer.
- **Thread group size** is a constant in HLSL (`SPIKE_THREAD_GROUP_SIZE`) mirrored in C# (`SpikeCuller.ThreadGroupSize`) and checked by a test.

## Graphics buffers

`GraphicsBuffer(target, count, strideBytes)`: a block of GPU memory.

| Target | HLSL view | Used for |
|---|---|---|
| `Structured` | `StructuredBuffer<T>`, `RWStructuredBuffer<T>` | Instances, region table, counters, draw descriptors |
| `Raw` | `ByteAddressBuffer`, `RWByteAddressBuffer` (4-byte `Load`/`Store` at a byte address) | Visible list: BRG binds it as a raw buffer on D3D12 and Vulkan |
| `IndirectArguments` | (read by draw calls) | Draw arguments. Combined with `Structured` so a kernel can write them |
| `Index` | (index buffer) | K-blade index buffers |
| `Constant` | `cbuffer` | BRG batch buffer on platforms that want one |

- Give every buffer a `name`: it shows in RenderDoc, PIX and the Frame Debugger.
- `SetData` uploads from the CPU: at startup or on a settings change only, never per frame.
- `bufferHandle` is what BRG commands take. `Release()` frees the memory; the owner releases it in `Dispose`.

## Indirect draws

An indirect draw reads its counts (vertices or indices per instance, instance count) from a GPU buffer, the **draw arguments**, when the GPU runs it. The cull compute writes the instance count; the CPU never reads it.

Layouts (uints, written by `FinalizeSpikeArgs`):

| Layout | Size | Fields |
|---|---|---|
| `GraphicsBuffer.IndirectDrawIndexedArgs` | 5 uints, 20 bytes | index count per instance, instance count, start index, base vertex, start instance |
| `GraphicsBuffer.IndirectDrawArgs` | 4 uints, 16 bytes | vertex count per instance, instance count, start vertex, start instance |

The package writes 5 uints per draw, 20 uints apart (80 bytes, a multiple of both sizes), so both layouts can be addressed by command index.

Two ways to submit them:
- **`Graphics.RenderMeshIndirect`, `RenderPrimitivesIndirect`, `RenderPrimitivesIndexedIndirect`** (Indirect backend): each call queues one draw for the cameras of the current frame; it must be called every frame. `RenderParams` holds the material, the shadow casting mode and the world bounds Unity uses to skip the whole draw. The last argument is a command index, counted in commands of the layout's size.
- **BRG indirect commands** (main path): see [BatchRendererGroup](#batchrenderergroup).

In the shader, `SV_InstanceID` is the instance inside the draw (0 to instance count - 1).

## BatchRendererGroup

`UnityEngine.Rendering.BatchRendererGroup` (BRG) lets code give draws to Unity's renderer directly, without GameObjects or Renderer components. URP then draws them in its own passes (shadows, depth, opaque, motion vectors).

How it works:
1. **Creation:** `new BatchRendererGroup(OnPerformCulling, userContext)`. From then on, Unity calls `OnPerformCulling` while it renders, on the main thread, **once per view**: each camera, and each light that renders shadows. `SetEnabledViewTypes` limits the views (the package keeps `Camera` and `Light`). In the Editor the Scene view is a camera too, so it also calls the callback.
2. **Registration, at startup:** `RegisterMesh` and `RegisterMaterial` return IDs used by the commands. `AddBatch(metadata, buffer)` creates a batch; the metadata lists per-instance shader properties (DOTS instancing). The package uses no metadata: an empty list and a tiny buffer.
3. **The callback** writes `BatchCullingOutputDrawCommands`: arrays of draw commands and draw ranges, allocated with `UnsafeUtility.Malloc(..., Allocator.TempJob)`. Unity frees them after rendering. It can return a job handle; the package writes the commands directly and returns `default`.
4. **Indirect commands:** `BatchDrawCommandIndirect` (with a mesh) and `BatchDrawCommandProceduralIndirect` (no mesh, optional index buffer). Each points to the visible list (`visibleInstancesBufferHandle`, first entry `visibleOffset`), to its draw arguments (`indirectArgsBufferHandle`, `indirectArgsBufferOffset` in bytes), and has a `splitVisibilityMask`: one bit per split (the camera has one split; a directional light has one per shadow cascade).
5. **Draw ranges** group commands of one type and give their `BatchFilterSettings`: layer, shadow casting, motion vector mode.

Shader side:
- The shader includes `DOTS.hlsl` with `#include_with_pragmas`, which adds the `DOTS_INSTANCING_ON` variant BRG draws with.
- `GetDOTSInstanceIndex()` returns the visible list entry of the current instance (`visibleOffset + SV_InstanceID`); `LoadDOTSIndirectInstanceIndex(i)` reads any entry. The package stores instance indices there, not BRG instances.

Pitfalls:
- **Graphics Settings > BatchRendererGroup Variants** must be **Keep All**. The default strips the `DOTS_INSTANCING_ON` variants when Entities Graphics is not installed: players then draw nothing correct.
- **The visible buffer window** (`visibleInstancesBufferWindowOffset`, `...WindowSizeBytes`) is rejected on D3D12 and Vulkan, where BRG uses raw buffers: nothing is drawn. Use `visibleOffset` (Phase 1 finding).
- The callback must not allocate managed memory: it runs every view of every frame.
- `SetGlobalBounds` gives Unity the bounds of all the content; the package does its own culling on the GPU.
- The Frame Debugger lists BRG draws as "Hybrid Batch Group" with vertex counts of 0: the counts are in the GPU draw arguments.

## Shader globals and material values

- **Material values** (`Material.SetFloat`, `SetBuffer`...) belong to one material. The package declares them in the `UnityPerMaterial` cbuffer. Used for what differs per draw: instance buffer, region start, K, blade size, debug colour.
- **Globals** (`Shader.SetGlobalVector`, `SetGlobalFloat`) are seen by every shader that declares the variable outside a cbuffer. Used for what every draw and pass must share: the density curve, the cull camera position, the debug view.
- **Keywords** are the other way to switch shader code: see [Shader keywords](#shader-keywords). Debug views and cheap toggles use a global value instead (design 10.2).
- `Shader.PropertyToID` is called once, in `static readonly int` fields: setting values by string costs a lookup each time.

## Shader keywords

A keyword switches shader code on or off. How Unity builds it decides the cost:

| Declaration | What Unity builds | Cost |
|---|---|---|
| `#pragma multi_compile_local _ NAME` | One variant per keyword combination, all of them | Build time and memory grow with every keyword; no runtime cost in the shader |
| `#pragma shader_feature_local _ NAME` | Only the combinations used by the materials of the build | Fewer variants; a combination enabled at runtime but not built is missing. With Player Settings "Strict shader variant matching" (on in the prototype), players draw it with the error shader and log its keywords; without it, Unity silently uses the closest variant |
| `#pragma dynamic_branch _ NAME` | One variant: the keyword becomes a uniform value and the code a branch | No variants; the shader keeps the registers of the heavier side, even when it is off |

- **`_local`**: the keyword belongs to the shader, not to the global keyword space. Prefer it. A stage suffix (`_vertex`, `_fragment`) builds variants for that stage only.
- **Switching at runtime**: `material.SetKeyword(new LocalKeyword(shader, "NAME"), enabled)`. Create the `LocalKeyword` once.
- **Any variant switch can hitch**: a variant that was never used must be loaded and its GPU pipeline created on first use.

**Shader Build Settings** (Project Settings > Graphics, or the Graphics settings of a build profile) override how keywords are built, without changing the shaders:
- a **keyword declaration override** names a keyword set (`_` is the "off" entry of `_ NAME`) and a **variant generation mode**: `Default` (as declared), `AllVariants`, `MaterialUsageBasedVariants`, `SingleVariantWithDynamicBranching`;
- from scripts: `EditorGraphicsSettings.GetShaderBuildSettings()` and `SetShaderBuildSettings(...)` (`UnityEditor.Rendering`, types in `UnityEditor.Shaders`);
- Unity 6.7 adds a **Fast Build** mode that converts every compatible keyword to dynamic branching at once. It does not exist in 6000.6.

**How the code must test a keyword.** Write `if (NAME)`, not `#if` or `#ifdef`. With variants, `NAME` is a constant (0 or 1) and the compiler removes the dead side; with dynamic branching, it is a uniform value. So the same code works both ways.

**Tested on 6000.6.10f1, D3D12** (`Assets/Prototype/Editor/Experiments/ShaderBranchingExperiment.cs` of the prototype):

| Case | Result |
|---|---|
| `multi_compile_local _ NAME`, `if (NAME)` in the vertex and fragment stages | Works as variants in both stages |
| The same shader with an override to `SingleVariantWithDynamicBranching` | `LocalKeyword.isDynamic` is true; switching the keyword still changes the result in both stages. The override applies when the Editor imports the shader, so in the Editor too |
| `#ifdef NAME` with the same override | No error, no warning: Unity **keeps the shader as variants** (`isDynamic` false) |
| `multi_compile_local_fragment _ NAME`, `if (NAME)` also in the vertex stage | Compile error "undeclared identifier (a known keyword but not declared in this pass)": declare such keywords for all stages (known Unity bug). Checked once; not in the experiment, so that the project opens without a shader error |

Pitfalls:
- After adding an override, check `LocalKeyword.isDynamic`: an incompatible shader stays as variants without a warning.
- A dynamic branch is cheap when its two sides cost about the same. When one side is much heavier, measure: variants may be faster.

## Profiling markers

Names around CPU code or GPU commands, shown in the Profiler, the Frame Debugger and GPU tools, and readable as times.

- **`ProfilerMarker`** (`Unity.Profiling`): CPU only. `using (s_Marker.Auto()) { ... }` times the block on the CPU. Create it once, `static readonly`.
- **`ProfilingSampler`** (Core RP, `UnityEngine.Rendering`): a named marker that also works inside command buffers. Create it once, `static readonly`: its constructor allocates.
- **`ProfilingScope`**: a struct used as `using (new ProfilingScope(cmd, sampler)) { ... }`.
  - Its constructor records a **begin** marker into `cmd` and its `Dispose`, at the end of the block, records the matching **end** marker. The commands recorded in between are grouped under the sampler's name.
  - When the GPU runs the buffer, that group shows as a node in the Frame Debugger, as a row of the Profiler's GPU Usage module, and as a debug event group in RenderDoc, PIX and Nsight.
  - It also opens a CPU sample, `Inl_<name>`, around the recording code. That is the CPU cost of recording the commands, not of running them.
  - No allocation: the struct is used directly by the `using` statement, without boxing.
- **Reading the times.** Set `sampler.enableRecording = true` once. `sampler.gpuElapsedTime` and `cpuElapsedTime` then return the last measured times in milliseconds, **a few frames late** (the GPU result arrives later). 0 means not measured yet. Do not use `gpuSampleCount`: it throws while the recorder is empty (Core RP 17.6).
- **Sharing a marker.** A `ProfilingSampler` created with the same name as one of URP's markers reads URP's times: that is how `UrpPassTimings` measures URP's passes.
- **Where times exist.** Markers exist in the Editor and in development players, not in release players. In players, only some markers have a GPU time (the camera, the main light shadows, SSAO; not the Render Graph pass markers): `GpuMarkerProbe` lists them.
- **Pitfall.** The Core RP source warns against using `ProfilingScope` inside a **named** command buffer: Unity adds its own marker for the buffer's name, and the markers can end up mismatched. The spike's buffer is named (`Scatter Spike`). If "Scatter Cull" looks misplaced or doubled in the Frame Debugger, or its time looks wrong, check this first.

Used by: `ScatterSpikeSystem` (`Scatter Cull` around the cull dispatches), `UrpPassTimings`.

## Profiler recorders

`Unity.Profiling.ProfilerRecorder` reads a profiler counter or marker from code.

- `ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame")` reads the managed bytes allocated in the last frame (`LastValue`). Not available in release players.
- Created with `ProfilerRecorderOptions.GpuRecorder` on a marker handle, it reads the marker's GPU time. `ProfilerRecorderHandle.GetAvailable` lists every marker: `GpuMarkerProbe` uses both to find which markers have a GPU time.
- A recorder must be disposed.

## Frame timing

`FrameTimingManager` gives the CPU and GPU time of whole frames.

- Call `FrameTimingManager.CaptureFrameTimings()` once per frame, then `GetLatestTimings(1, array)`: it returns the newest finished frame, **a few frames old** (the GPU time is known only when the GPU has finished).
- `cpuFrameTime` (whole CPU frame), `cpuMainThreadFrameTime`, `cpuRenderThreadFrameTime` (the two threads run in parallel), `gpuFrameTime`.
- Players need **Player Settings > Frame Timing Stats**. When not available, the package shows NaN ("-").

Used by: `FrameStatsSampler`.

## AsyncGPUReadback

`AsyncGPUReadback` copies GPU data to CPU memory **without waiting** for the GPU.

- `AsyncGPUReadback.RequestIntoNativeArray(ref array, buffer, callback)` asks for a copy of `buffer` into a persistent `NativeArray`. Unity calls `callback` on the main thread when the copy has arrived, usually a few frames later.
- Do not read or free the array while a request is pending. Before disposing it, call `AsyncGPUReadback.WaitAllRequests()`.
- Cache the callback delegate in a field: passing a method directly creates a new delegate, an allocation, at every request.
- The package uses it only for the debug counters (design 12.1). A readback that waits (`GetData`) is allowed in tests only.

Used by: `ScatterSpikeSystem` (region and overflow counters).

## Panel Renderer

`PanelRenderer` is the Unity 6000.6 UI Toolkit component that draws a UI panel (it replaces UI Document).

- It does not expose its root element. `RegisterUIReloadCallback(callback)` gives it: Unity calls the callback at once if the panel is already loaded, then after every UI reload. A reload can rebuild the root, so elements are attached again there.
- Text uses UI Toolkit rich text tags (`<color=#FF5050>`).

Used by: `ScatterDebugHud`.
