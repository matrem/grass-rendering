using System;
using System.Diagnostics;
using GaiaGames.Diagnostics;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace GaiaGames.Scatter.Rendering.Spike
{
    /// <summary>
    /// The Phase 1 spike (Implementation Phase 1, S1 and S2): 1M+ blades and an Object layer, culled every frame into
    /// one visible list with three regions (blade LOD0, blade LOD1, objects) and drawn with one of three blade draw
    /// types, by BRG or by the Graphics.Render*Indirect baseline.
    /// Owner: <see cref="ScatterSpike"/> (scene driver) or a test. Lifetime: everything is allocated in the
    /// constructor (GPU buffers, meshes, materials, the 7 draws in both backends) and released by
    /// <see cref="Dispose"/>. Settings change through the Set methods; <see cref="Tick"/> runs once per frame and does
    /// not allocate. Only the draws of the selected backend and blade draw type are enabled.
    /// Internals: Documentation~/Internals/Spike.md (frame workflow, buffers, draws).
    /// </summary>
    public sealed class ScatterSpikeSystem : IDisposable
    {
        public const int BladeLod0Region = 0;
        public const int BladeLod1Region = 1;
        public const int ObjectRegion = 2;
        public const int RegionCount = 3;

        public const int Lod0SegmentCount = 3;
        public const int Lod1SegmentCount = 2;
        public const int LodCount = 2;

        /// <summary>Draws: 2 LODs for each of the 3 blade draw types, then the Object layer.</summary>
        public const int ObjectDraw = 6;
        public const int DrawCount = 7;

        private const float BladeBoundingRadiusMeters = 0.6f;
        private const float ObjectBoundingRadiusMeters = 0.5f;
        private const float BoundsHeightMeters = 10f;
        private const uint BladeSeed = 0x9E3779B9u;
        private const uint ObjectSeed = 0x85EBCA6Bu;

        private static readonly int s_Instances = Shader.PropertyToID("_SpikeInstances");
        private static readonly int s_VisibleList = Shader.PropertyToID("_SpikeVisibleList");
        private static readonly int s_BladeWidth = Shader.PropertyToID("_BladeWidth");
        private static readonly int s_BladeHeight = Shader.PropertyToID("_BladeHeight");
        private static readonly int s_BladeBend = Shader.PropertyToID("_BladeBend");
        private static readonly int s_SegmentCount = Shader.PropertyToID("_SegmentCount");
        private static readonly int s_BladesPerInstance = Shader.PropertyToID("_BladesPerInstance");
        private static readonly int s_Indexed = Shader.PropertyToID("_Indexed");
        private static readonly int s_RegionStart = Shader.PropertyToID("_RegionStart");
        private static readonly int s_DebugColor = Shader.PropertyToID("_DebugColor");
        private static readonly int s_DensityDistances = Shader.PropertyToID("_SpikeDensityDistances");
        private static readonly int s_DensityValues = Shader.PropertyToID("_SpikeDensityValues");
        private static readonly int s_CullCameraPosition = Shader.PropertyToID("_SpikeCullCameraPosition");

        // Debug view colours per draw (design 12.2): one hue per draw type, lighter for LOD1.
        private static readonly Color[] s_DebugColors =
        {
            new Color(0.9f, 0.2f, 0.2f), new Color(1f, 0.6f, 0.5f),
            new Color(0.2f, 0.8f, 0.2f), new Color(0.6f, 1f, 0.6f),
            new Color(0.2f, 0.4f, 1f), new Color(0.6f, 0.75f, 1f),
            new Color(0.9f, 0.9f, 0.9f),
        };

        // Profiler marker of the cull: shown as "Scatter Cull" in the Frame Debugger, the Profiler and GPU tools, and
        // read back as a GPU time for the HUD (UnityConcepts: Profiling markers). Created once: creating it allocates.
        private static readonly ProfilingSampler s_CullSampler = new ProfilingSampler("Scatter Cull");

        private readonly SpikeCuller _culler;
        private readonly SpikeBrgRenderer _brg;
        private readonly SpikeIndirectRenderer _indirect;
        private readonly Bounds _worldBounds;
        private readonly SpikeInstanceSet _blades;
        private readonly SpikeInstanceSet _objects;
        private readonly SpikeDrawDescriptor[] _drawDescriptors = new SpikeDrawDescriptor[DrawCount];
        private readonly Material[] _materials = new Material[DrawCount];
        private readonly Mesh[] _bladeMeshes = new Mesh[LodCount];
        private readonly GraphicsBuffer[] _multiBladeIndexBuffers = new GraphicsBuffer[LodCount];
        private readonly Plane[] _frustumPlanes = new Plane[SpikeCuller.FrustumPlaneCount];

        // GPU commands are recorded into this buffer, then executed (UnityConcepts: Command buffers). Created once,
        // cleared and reused every frame.
        private readonly CommandBuffer _cmd = new CommandBuffer { name = "Scatter Spike" };

        // Cached delegate: passing the method directly would allocate a new delegate at every readback request.
        private readonly Action<AsyncGPUReadbackRequest> _onCountersRead;
        private NativeArray<uint> _counterReadback;
        private NativeArray<uint> _counters;
        private bool _readbackPending;
        private bool _cullTimingEnabled;
        private ScatterSpikeConfig _config;

        /// <summary>
        /// Creates the whole spike. Steps:
        /// 1. clamp the settings;
        /// 2. the culler: visible list with its three regions, counters and draw arguments;
        /// 3. the instance buffers of the blades and the rocks, filled on the GPU by the placement kernel;
        /// 4. the two backends (BRG registers its culling callback with Unity here);
        /// 5. the blade meshes (mesh draws) and the K-blade index buffers (procedural indexed draws);
        /// 6. the 7 draws, each with its material, in both backends, and their descriptors for the cull;
        /// 7. the draw selection, the shadow casters and the debug counter arrays.
        /// Startup only: allocates.
        /// </summary>
        public ScatterSpikeSystem(ScatterSpikeResources resources, in ScatterSpikeConfig config)
        {
            // 1. Settings.
            _config = config;
            _config.MaxBladeCount = Mathf.Max(config.MaxBladeCount, 1);
            _config.BladeCount = Mathf.Clamp(config.BladeCount, 0, _config.MaxBladeCount);
            _config.ObjectCount = Mathf.Max(config.ObjectCount, 1);
            _config.BladesPerInstance = Mathf.Clamp(config.BladesPerInstance, 1, SpikeCuller.MaxBladesPerInstance);

            // 2. Culler. A region can hold every instance of its layer: the spike never overflows unless a test asks for it.
            var capacities = new int[RegionCount];
            capacities[BladeLod0Region] = _config.MaxBladeCount;
            capacities[BladeLod1Region] = _config.MaxBladeCount;
            capacities[ObjectRegion] = _config.ObjectCount;
            _culler = new SpikeCuller(resources.CullCompute, capacities, DrawCount);
            _culler.SetDensityCurve(_config.DensityCurve);

            // 3. Instances. The placement is recorded, then executed: the GPU fills the buffers before the first frame
            // reads them (GPU commands run in submission order). No readback: the CPU never sees the positions.
            _blades = new SpikeInstanceSet("Scatter Spike Blades", _config.MaxBladeCount);
            _objects = new SpikeInstanceSet("Scatter Spike Objects", _config.ObjectCount);
            _cmd.Clear();
            _culler.RecordPlacement(_cmd, _blades, _config.MaxBladeCount, _config.AreaXZ, BladeSeed);
            _culler.RecordPlacement(_cmd, _objects, _config.ObjectCount, _config.AreaXZ, ObjectSeed);
            Graphics.ExecuteCommandBuffer(_cmd);

            // 4. Backends. The world bounds only let Unity skip the whole content when the camera looks away; the cull
            // compute does the real culling.
            Rect area = _config.AreaXZ;
            _worldBounds = new Bounds(
                new Vector3(area.center.x, BoundsHeightMeters * 0.5f, area.center.y),
                new Vector3(area.width, BoundsHeightMeters, area.height));
            _brg = new SpikeBrgRenderer(_culler, _worldBounds, DrawCount) { OffsetMode = _config.OffsetMode };
            _indirect = new SpikeIndirectRenderer(_culler, DrawCount);

            // 5. Blade meshes and K-blade index buffers.
            _bladeMeshes[0] = BladeMeshFactory.CreateBladeMesh(Lod0SegmentCount, "Scatter Spike Blade LOD0");
            _bladeMeshes[1] = BladeMeshFactory.CreateBladeMesh(Lod1SegmentCount, "Scatter Spike Blade LOD1");
            _multiBladeIndexBuffers[0] = BladeMeshFactory.CreateMultiBladeIndexBuffer(Lod0SegmentCount, SpikeCuller.MaxBladesPerInstance, "Scatter Spike K Blades LOD0");
            _multiBladeIndexBuffers[1] = BladeMeshFactory.CreateMultiBladeIndexBuffer(Lod1SegmentCount, SpikeCuller.MaxBladesPerInstance, "Scatter Spike K Blades LOD1");

            // 6. Draws: indices 0 to 5 are the blade draws (GetDrawIndex), 6 the rocks.
            CreateBladeDraws(resources, SpikeDrawType.MeshIndirect);
            CreateBladeDraws(resources, SpikeDrawType.ProceduralIndirect);
            CreateBladeDraws(resources, SpikeDrawType.ProceduralIndexedIndirect);
            CreateObjectDraw(resources);
            _culler.SetDraws(_drawDescriptors, DrawCount);

            // 7. Selection, shadow casters, debug counters.
            ApplyDrawSelection();
            ApplyShadowCasters();
            _counterReadback = new NativeArray<uint>(RegionCount + 1, Allocator.Persistent);
            _counters = new NativeArray<uint>(RegionCount + 1, Allocator.Persistent);
            _onCountersRead = OnCountersRead;
        }

        public ScatterSpikeConfig Config => _config;

        public SpikeCuller Culler => _culler;

        /// <summary>
        /// Measures the GPU time of the cull (<see cref="CullGpuMs"/>). Off by default: the driver turns it on only while
        /// the HUD shows or records the scatter section, or a benchmark runs, so a hidden HUD costs nothing.
        /// </summary>
        public bool CullTimingEnabled
        {
            get => _cullTimingEnabled;
            set
            {
                if (value == _cullTimingEnabled)
                {
                    return;
                }

                _cullTimingEnabled = value;
                // Recording on: Unity starts the marker's CPU and GPU recorders (GPU timestamp queries around the cull)
                // and keeps their times, so that CullGpuMs can read them. Off: no recorder runs.
                s_CullSampler.enableRecording = value;
            }
        }

        /// <summary>
        /// GPU time of the cull compute (reset, culls, args), a few frames late; NaN while not measured, or while
        /// <see cref="CullTimingEnabled"/> is off.
        /// </summary>
        public float CullGpuMs => _cullTimingEnabled ? GpuTime.MeasuredOrNaN(s_CullSampler.gpuElapsedTime) : float.NaN;

        /// <summary>CPU time of the last <see cref="Tick"/> (cull recording, and draw submission for the Indirect backend), in milliseconds.</summary>
        public float TickCpuMs { get; private set; }

        /// <summary>
        /// CPU time of the draw submission, in milliseconds: the Graphics.Render*Indirect calls of the last
        /// <see cref="Tick"/> (Indirect backend), or the BRG culling callbacks since the previous Tick (all views).
        /// </summary>
        public float SubmitCpuMs { get; private set; }

        /// <summary>
        /// Debug stats read back without blocking (design 12.1), a few frames late: requested entries per region,
        /// then entries skipped by overflow. Only refreshed while <see cref="Tick"/> is asked for stats.
        /// </summary>
        public uint GetCounter(int index)
        {
            return _counters[index];
        }

        public int GetDrawIndex(SpikeDrawType type, int lod)
        {
            return (int)type * LodCount + lod;
        }

        public void SetBladeDrawType(SpikeDrawType type)
        {
            _config.BladeDrawType = type;
            ApplyDrawSelection();
        }

        public void SetObjectsEnabled(bool enabled)
        {
            _config.ObjectsEnabled = enabled;
            ApplyDrawSelection();
        }

        public void SetBackend(SpikeBackend backend)
        {
            _config.Backend = backend;
            ApplyDrawSelection();
        }

        /// <summary>Off: no cull and no draw (baseline of the measurements); the buffers stay allocated.</summary>
        public void SetScatterEnabled(bool enabled)
        {
            _config.ScatterEnabled = enabled;
            ApplyDrawSelection();
        }

        public void SetOffsetMode(SpikeRegionOffsetMode mode)
        {
            _config.OffsetMode = mode;
            _brg.OffsetMode = mode;
        }

        /// <summary>Phase 1b: density falloff of the blades, with or without widening.</summary>
        public void SetDensityFalloff(SpikeDensityFalloff falloff)
        {
            _config.DensityFalloff = falloff;
        }

        /// <summary>
        /// Phase 1b: which blade LODs cast shadows, into which cascades. The Indirect backend cannot limit the cascades:
        /// a LOD that casts casts in every cascade.
        /// </summary>
        public void SetShadowCasters(SpikeShadowCasters casters)
        {
            _config.ShadowCasters = casters;
            ApplyShadowCasters();
        }

        public void SetBladeCount(int count)
        {
            _config.BladeCount = Mathf.Clamp(count, 0, _config.MaxBladeCount);
        }

        /// <summary>Sets K of the procedural indexed draws. Settings change: uploads the draw descriptors.</summary>
        public void SetBladesPerInstance(int bladesPerInstance)
        {
            _config.BladesPerInstance = Mathf.Clamp(bladesPerInstance, 1, SpikeCuller.MaxBladesPerInstance);
            for (int lod = 0; lod < LodCount; lod++)
            {
                int draw = GetDrawIndex(SpikeDrawType.ProceduralIndexedIndirect, lod);
                int segmentCount = lod == 0 ? Lod0SegmentCount : Lod1SegmentCount;
                _drawDescriptors[draw] = new SpikeDrawDescriptor(lod, SpikeDrawType.ProceduralIndexedIndirect,
                    BladeMeshFactory.GetIndexCount(segmentCount) * _config.BladesPerInstance, _config.BladesPerInstance);
                _materials[draw].SetFloat(s_BladesPerInstance, _config.BladesPerInstance);
            }

            _culler.SetDraws(_drawDescriptors, DrawCount);
        }

        /// <summary>
        /// Per-frame work, called once per frame before Unity renders (from <c>ScatterSpike.LateUpdate</c>): culls for
        /// <paramref name="camera"/>. The draws happen later, while Unity renders the frame. Steps:
        /// 1. take the CPU time of the BRG culling callbacks of the previous frame; stop here when the scatter is off;
        /// 2. give the cull camera (position, frustum planes) to the culler;
        /// 3. set the shader globals of the blades: density curve and cull camera position (widening, Phase 1b);
        /// 4. record the cull compute into the command buffer, inside the "Scatter Cull" profiling scope:
        ///    reset the counters, cull the blades, cull the rocks, write the draw arguments. Nothing runs yet;
        /// 5. execute the command buffer: the GPU runs the cull before the rendering of this frame, which Unity
        ///    submits later, so the draws read this frame's visible list and draw arguments;
        /// 6. submit the draws: the Indirect backend queues its Graphics.Render*Indirect calls now; BRG does nothing
        ///    here, Unity calls its culling callback for each view during rendering;
        /// 7. when <paramref name="readStats"/> is set and no request is pending, ask for the debug counters without
        ///    waiting: <see cref="GetCounter"/> returns them a few frames later;
        /// 8. CPU time of this Tick.
        /// Does not allocate.
        /// </summary>
        public void Tick(Camera camera, bool readStats)
        {
            // 1. Timing of the BRG callbacks; scatter off.
            long startTicks = Stopwatch.GetTimestamp();
            float brgCallbackMs = _brg.TakeCallbackCpuMs();
            if (!_config.ScatterEnabled)
            {
                TickCpuMs = 0f;
                SubmitCpuMs = 0f;
                return;
            }

            // 2. Cull view. The culler copies the values; they are sent with the cull commands in step 4.
            Vector3 cameraPosition = camera.transform.position;
            GeometryUtility.CalculateFrustumPlanes(camera, _frustumPlanes);
            _culler.SetView(cameraPosition, _frustumPlanes);

            // 3. Blade shader globals: widening by the density at the distance to the cull camera (Phase 1b), in every
            // pass. Globals, not material values: every blade material and pass reads the same values.
            bool falloff = _config.DensityFalloff != SpikeDensityFalloff.Off;
            float widenMaxFactor = _config.DensityFalloff == SpikeDensityFalloff.OnWiden ? _config.WidenMaxFactor : 1f;
            Shader.SetGlobalVector(s_DensityDistances, _config.DensityCurve.ToDistancesVector());
            Shader.SetGlobalVector(s_DensityValues, _config.DensityCurve.ToValuesVector(widenMaxFactor));
            Shader.SetGlobalVector(s_CullCameraPosition, cameraPosition);

            // 4. Record the cull. ProfilingScope is a struct: its constructor records a "begin Scatter Cull" marker
            // into _cmd and its Dispose (end of the using block) records the "end" marker. When the GPU runs the
            // buffer, the dispatches between the two markers are timed and grouped as "Scatter Cull"
            // (UnityConcepts: Profiling markers). No allocation: the struct is not boxed.
            _cmd.Clear();
            using (new ProfilingScope(_cmd, s_CullSampler))
            {
                _culler.RecordReset(_cmd);
                _culler.RecordCull(_cmd, _blades, _config.BladeCount, new SpikeCullLayer(BladeLod0Region, BladeLod1Region,
                    _config.Lod1DistanceMeters, _config.MaxDistanceMeters, BladeBoundingRadiusMeters, falloff));
                if (_config.ObjectsEnabled)
                {
                    _culler.RecordCull(_cmd, _objects, _config.ObjectCount, new SpikeCullLayer(ObjectRegion, ObjectRegion,
                        float.MaxValue, _config.MaxDistanceMeters, ObjectBoundingRadiusMeters));
                }

                _culler.RecordFinalize(_cmd);
            }

            // 5. Execute: the recorded commands are queued for the GPU now, ahead of this frame's rendering.
            Graphics.ExecuteCommandBuffer(_cmd);

            // 6. Draws.
            if (_config.Backend == SpikeBackend.Indirect)
            {
                // The baseline queues its draws every frame, for every camera of the frame.
                long submitTicks = Stopwatch.GetTimestamp();
                _indirect.Submit(_worldBounds);
                SubmitCpuMs = TicksToMs(Stopwatch.GetTimestamp() - submitTicks);
            }
            else
            {
                // BRG submits its draws itself in OnPerformCulling, per view, during rendering (UnityConcepts:
                // BatchRendererGroup): its CPU time is the callback time measured in step 1.
                SubmitCpuMs = brgCallbackMs;
            }

            // 7. Debug counters, without waiting for the GPU (design 12.1). The callback runs when the copy is done,
            // a few frames later (UnityConcepts: AsyncGPUReadback).
            if (readStats && !_readbackPending)
            {
                _readbackPending = true;
                AsyncGPUReadback.RequestIntoNativeArray(ref _counterReadback, _culler.Counters, _onCountersRead);
            }

            // 8. CPU time.
            TickCpuMs = TicksToMs(Stopwatch.GetTimestamp() - startTicks);
        }

        internal static float TicksToMs(long ticks)
        {
            return (float)(ticks * 1000.0 / Stopwatch.Frequency);
        }

        public void Dispose()
        {
            // A pending readback writes into _counterReadback: wait for it before releasing the array.
            AsyncGPUReadback.WaitAllRequests();
            CullTimingEnabled = false;
            _brg.Dispose();
            _culler.Dispose();
            _blades.Dispose();
            _objects.Dispose();
            for (int lod = 0; lod < LodCount; lod++)
            {
                DestroyObject(_bladeMeshes[lod]);
                _multiBladeIndexBuffers[lod]?.Release();
            }

            for (int draw = 0; draw < DrawCount; draw++)
            {
                DestroyObject(_materials[draw]);
            }

            _cmd.Release();
            if (_counterReadback.IsCreated)
            {
                _counterReadback.Dispose();
            }

            if (_counters.IsCreated)
            {
                _counters.Dispose();
            }
        }

        private void CreateBladeDraws(ScatterSpikeResources resources, SpikeDrawType type)
        {
            Shader shader = type == SpikeDrawType.MeshIndirect ? resources.BladeMeshShader : resources.BladeProceduralShader;
            for (int lod = 0; lod < LodCount; lod++)
            {
                int region = lod == 0 ? BladeLod0Region : BladeLod1Region;
                int segmentCount = lod == 0 ? Lod0SegmentCount : Lod1SegmentCount;
                int k = type == SpikeDrawType.ProceduralIndexedIndirect ? _config.BladesPerInstance : 1;
                int elements = type == SpikeDrawType.ProceduralIndexedIndirect
                    ? BladeMeshFactory.GetIndexCount(segmentCount) * k
                    : BladeMeshFactory.GetIndexCount(segmentCount); // mesh: indices; non-indexed procedural: 3 vertices per triangle
                int draw = GetDrawIndex(type, lod);
                _drawDescriptors[draw] = new SpikeDrawDescriptor(region, type, elements, k);

                Material material = CreateMaterial(shader, draw, _blades, region);
                material.SetFloat(s_BladeWidth, _config.BladeWidthMeters);
                material.SetFloat(s_BladeHeight, _config.BladeHeightMeters);
                material.SetFloat(s_BladeBend, _config.BladeBend);
                material.SetFloat(s_SegmentCount, segmentCount);
                material.SetFloat(s_BladesPerInstance, k);
                material.SetFloat(s_Indexed, type == SpikeDrawType.ProceduralIndexedIndirect ? 1f : 0f);

                AddDraw(type, material, type == SpikeDrawType.MeshIndirect ? _bladeMeshes[lod] : null,
                    type == SpikeDrawType.ProceduralIndexedIndirect ? _multiBladeIndexBuffers[lod] : null, region, draw, true, lod);
            }
        }

        private void CreateObjectDraw(ScatterSpikeResources resources)
        {
            Mesh mesh = resources.ObjectMesh;
            _drawDescriptors[ObjectDraw] = new SpikeDrawDescriptor(ObjectRegion, SpikeDrawType.MeshIndirect, (int)mesh.GetIndexCount(0), 1);
            Material material = CreateMaterial(resources.ObjectShader, ObjectDraw, _objects, ObjectRegion);
            AddDraw(SpikeDrawType.MeshIndirect, material, mesh, null, ObjectRegion, ObjectDraw, false, 0);
        }

        /// <summary>Adds the same draw to both backends: draw indices match <see cref="GetDrawIndex"/> in both.</summary>
        private void AddDraw(SpikeDrawType type, Material material, Mesh mesh, GraphicsBuffer indexBuffer, int region, int draw, bool isBlade, int lod)
        {
            _brg.AddDraw(new SpikeBrgDraw
            {
                Type = type,
                Material = _brg.RegisterMaterial(material),
                Mesh = mesh != null ? _brg.RegisterMesh(mesh) : default,
                IndexBuffer = indexBuffer != null ? indexBuffer.bufferHandle : default,
                Region = region,
                ArgsDraw = draw,
                CastShadows = true,
                IsBlade = isBlade,
                Lod = lod,
            });
            _indirect.AddDraw(new SpikeIndirectDraw
            {
                Type = type,
                Material = material,
                Mesh = mesh,
                IndexBuffer = indexBuffer,
                ArgsDraw = draw,
                CastShadows = true,
            });
        }

        // One material per draw: the buffers and values that differ per draw (instances, region start, debug colour)
        // are material values. Both backends share the material of a draw.
        private Material CreateMaterial(Shader shader, int draw, SpikeInstanceSet instances, int region)
        {
            var material = new Material(shader) { name = shader.name + " " + draw, hideFlags = HideFlags.DontSave };
            material.SetBuffer(s_Instances, instances.Buffer);
            material.SetBuffer(s_VisibleList, _culler.VisibleList);
            material.SetFloat(s_RegionStart, _culler.GetRegionStart(region));
            material.SetColor(s_DebugColor, s_DebugColors[draw]);
            _materials[draw] = material;
            return material;
        }

        // Enables, in the selected backend only, the blade draws of the selected draw type and the rock draw. The cull
        // does not depend on the selection: the three blade draw types share the two blade regions.
        private void ApplyDrawSelection()
        {
            bool brg = _config.Backend == SpikeBackend.Brg;
            for (int draw = 0; draw < DrawCount; draw++)
            {
                bool selected = _config.ScatterEnabled && (draw == ObjectDraw
                    ? _config.ObjectsEnabled
                    : _drawDescriptors[draw].DrawType == (uint)_config.BladeDrawType);
                _brg.SetDrawEnabled(draw, selected && brg);
                _indirect.SetDrawEnabled(draw, selected && !brg);
            }
        }

        private void ApplyShadowCasters()
        {
            _brg.ShadowCasters = _config.ShadowCasters;
            for (int draw = 0; draw < DrawCount; draw++)
            {
                if (draw != ObjectDraw)
                {
                    int lod = draw % LodCount; // GetDrawIndex: type x LodCount + lod
                    _indirect.SetDrawCastShadows(draw, SpikeShadowCasterMask.Casts(_config.ShadowCasters, lod));
                }
            }
        }

        // Called by Unity on the main thread, a few frames after the request, once the GPU copy has arrived. The data is
        // copied out of the readback array, so the next request can reuse it.
        private void OnCountersRead(AsyncGPUReadbackRequest request)
        {
            _readbackPending = false;
            if (!request.hasError && _counters.IsCreated && _counterReadback.IsCreated)
            {
                _counters.CopyFrom(_counterReadback);
            }
        }

        private static void DestroyObject(UnityEngine.Object target)
        {
            if (target == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(target);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(target);
            }
        }
    }
}
