namespace GaiaGames.Diagnostics
{
    /// <summary>
    /// Turns a GPU time reported by Unity into a measured time or NaN ("not measured", shown as "-" and written as an
    /// empty CSV cell). Unity reports 0 when it has no GPU result for a frame: <c>FrameTimingManager</c> when the GPU
    /// did not return the frame's timing (UnityConcepts: Frame timing), a <c>ProfilingSampler</c> before its first
    /// result. Work that ran on the GPU always takes some time, so 0 is never a real measure.
    /// Stateless; used by every reader of a GPU time (frame, URP passes, a section's own markers). Does not allocate.
    /// </summary>
    public static class GpuTime
    {
        /// <summary>The time in milliseconds when it is above 0, otherwise NaN.</summary>
        public static float MeasuredOrNaN(double milliseconds)
        {
            return milliseconds > 0.0 ? (float)milliseconds : float.NaN;
        }
    }
}
