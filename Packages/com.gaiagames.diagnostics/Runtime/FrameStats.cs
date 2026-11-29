namespace GaiaGames.Diagnostics
{
    /// <summary>
    /// Whole-frame values of one frame (the HUD's "Frame" group). Times in milliseconds; a value is NaN when the
    /// platform does not provide it.
    /// Filled once per frame by <see cref="FrameStatsSampler.Sample"/>; read by the HUD text, the CSV row and any tool
    /// that measures frames (for example a benchmark). The CPU and GPU times come from <c>FrameTimingManager</c>, which
    /// reports a frame a few frames after it ran (UnityConcepts: Frame timing).
    /// </summary>
    public struct FrameStats
    {
        /// <summary>Time between the previous frame and this one (unscaled delta time).</summary>
        public float FrameTimeMs;

        /// <summary>CPU duration of the frame, waits included.</summary>
        public float CpuFrameMs;

        /// <summary>Main thread, from the start of the frame until its work is done.</summary>
        public float CpuMainThreadMs;

        /// <summary>Render thread, from the start of its work until Present.</summary>
        public float CpuRenderThreadMs;

        /// <summary>GPU time of the whole frame.</summary>
        public float GpuFrameMs;

        /// <summary>Managed allocation of the previous frame, in bytes; -1 when the counter is unavailable.</summary>
        public long GcAllocatedInFrameBytes;
    }
}
