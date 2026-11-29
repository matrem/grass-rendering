namespace GaiaGames.Diagnostics
{
    /// <summary>
    /// GPU times of URP's passes in one frame, in milliseconds, filled by <see cref="UrpPassTimings.Fill"/>. Whole
    /// passes: everything the pass draws (terrain, props and scatter together), not the cost of one system. NaN means not measured: depth, colour and motion
    /// vectors are measured in the Editor only, and release players measure none. A few frames late.
    /// </summary>
    public struct UrpPassTimes
    {
        /// <summary>Everything URP renders for the camera (Render Graph execution).</summary>
        public float CameraGpuMs;

        /// <summary>Main light shadow maps.</summary>
        public float ShadowsGpuMs;

        /// <summary>SSAO computation (not its DepthNormals prepass).</summary>
        public float SsaoGpuMs;

        /// <summary>Depth (DepthNormals) prepass. Editor only.</summary>
        public float DepthGpuMs;

        /// <summary>Opaque colour pass. Editor only.</summary>
        public float ColourGpuMs;

        /// <summary>Motion vectors pass (only when motion vectors are on, for example with TAA or STP). Editor only.</summary>
        public float MotionVectorsGpuMs;

        /// <summary>Every time NaN ("not measured"): the value to start from before <see cref="UrpPassTimings.Fill"/>.</summary>
        public static UrpPassTimes NotMeasured => new UrpPassTimes
        {
            CameraGpuMs = float.NaN,
            ShadowsGpuMs = float.NaN,
            SsaoGpuMs = float.NaN,
            DepthGpuMs = float.NaN,
            ColourGpuMs = float.NaN,
            MotionVectorsGpuMs = float.NaN,
        };
    }
}
