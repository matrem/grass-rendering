using System;
using Unity.Profiling;
using UnityEngine;

namespace GaiaGames.Diagnostics
{
    /// <summary>
    /// Reads the whole-frame values once per frame: frame time, CPU main/render and GPU time
    /// (<see cref="FrameTimingManager"/>) and GC allocated in frame (<see cref="ProfilerRecorder"/>).
    /// Builds need Player Settings "Frame Timing Stats" enabled for the CPU/GPU values.
    /// Created by <see cref="DebugHud"/> in <c>OnEnable</c> and disposed in <c>OnDisable</c>; a tool that measures frames
    /// without the HUD (for example a benchmark) creates its own and disposes it at the end.
    /// Call <see cref="Sample"/> once per frame, from the owner's update. It does not allocate.
    /// </summary>
    public sealed class FrameStatsSampler : IDisposable
    {
        private const string GcAllocatedInFrameCounter = "GC Allocated In Frame";

        private readonly FrameTiming[] _timings = new FrameTiming[1];
        private readonly FrameTimeHistory _history;
        private ProfilerRecorder _gcAllocatedInFrame;
        private FrameStats _latest;

        /// <summary>
        /// Allocates the history of the last <paramref name="historyFrames"/> frame times and starts the GC counter
        /// recorder. Create it when you start measuring and dispose it when you stop.
        /// </summary>
        public FrameStatsSampler(int historyFrames)
        {
            _history = new FrameTimeHistory(historyFrames);
            // ProfilerRecorder: reads a profiler counter by name, here the managed bytes allocated in the last frame
            // (UnityConcepts: Profiler recorders). Not available in release players.
            _gcAllocatedInFrame = ProfilerRecorder.StartNew(ProfilerCategory.Memory, GcAllocatedInFrameCounter);
        }

        /// <summary>Values of the last <see cref="Sample"/>.</summary>
        public FrameStats Latest => _latest;

        /// <summary>Frame times of the last frames, for the average, 99th percentile and worst frame.</summary>
        public FrameTimeHistory History => _history;

        /// <summary>
        /// Call once per frame, from the frame driver. Steps:
        /// 1. frame time of the previous frame (unscaled delta time) into <see cref="Latest"/> and the history;
        /// 2. CPU and GPU times from FrameTimingManager (the frame four frames back), NaN when not available; the GPU
        ///    time alone is NaN for a frame whose GPU timing Unity did not get (it reports 0);
        /// 3. GC allocated in the previous frame, -1 when the counter is not available.
        /// </summary>
        public void Sample()
        {
            // 1. Frame time.
            _latest.FrameTimeMs = Time.unscaledDeltaTime * 1000f;
            _history.Add(_latest.FrameTimeMs);

            // 2. CPU and GPU times. CaptureFrameTimings asks Unity to collect the timings of the frames that have
            // finished; GetLatestTimings then returns the newest one (UnityConcepts: Frame timing).
            FrameTimingManager.CaptureFrameTimings();
            if (FrameTimingManager.GetLatestTimings(1, _timings) > 0)
            {
                FrameTiming timing = _timings[0];
                _latest.CpuFrameMs = (float)timing.cpuFrameTime;
                _latest.CpuMainThreadMs = (float)timing.cpuMainThreadFrameTime;
                _latest.CpuRenderThreadMs = (float)timing.cpuRenderThreadFrameTime;
                // 0 = the GPU did not return this frame's timing (Unity documents it): not measured.
                _latest.GpuFrameMs = GpuTime.MeasuredOrNaN(timing.gpuFrameTime);
            }
            else
            {
                _latest.CpuFrameMs = float.NaN;
                _latest.CpuMainThreadMs = float.NaN;
                _latest.CpuRenderThreadMs = float.NaN;
                _latest.GpuFrameMs = float.NaN;
            }

            // 3. GC allocated in frame.
            _latest.GcAllocatedInFrameBytes = _gcAllocatedInFrame.Valid ? _gcAllocatedInFrame.LastValue : -1;
        }

        public void Dispose()
        {
            _gcAllocatedInFrame.Dispose();
        }
    }
}
