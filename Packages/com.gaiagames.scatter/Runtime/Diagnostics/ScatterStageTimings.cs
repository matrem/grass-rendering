namespace GaiaGames.Scatter.Diagnostics
{
    /// <summary>
    /// The scatter's own timings (design 12.1, "Scatter timings" group): CPU main-thread time and the GPU time of the
    /// scatter's own passes. Times in milliseconds; NaN means the stage does not exist yet or was not measured.
    /// URP's pass times (depth, colour, shadows...) are whole passes and are shown by the diagnostics package's
    /// "URP passes" group, not here.
    /// The scatter driver fills one value every frame (start from <see cref="NotMeasured"/>) and gives it to its
    /// <see cref="ScatterHudSection"/>. GPU times are a few frames late.
    /// </summary>
    internal struct ScatterStageTimings
    {
        public float CpuMainMs;
        public float GenerationGpuMs;
        public float CullGpuMs;

        public static ScatterStageTimings NotMeasured => new ScatterStageTimings
        {
            CpuMainMs = float.NaN,
            GenerationGpuMs = float.NaN,
            CullGpuMs = float.NaN,
        };
    }
}
