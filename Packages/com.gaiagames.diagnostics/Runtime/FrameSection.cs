namespace GaiaGames.Diagnostics
{
    /// <summary>
    /// The HUD's "Frame" group and the first CSV columns: frame number, frame time, CPU (main and render thread), GPU,
    /// GC allocated in frame; FPS, average, 99th percentile and worst frame over the history in the text.
    /// Created by <see cref="DebugHud"/> when it wakes (shown or recording), over its <see cref="FrameStatsSampler"/>,
    /// which the HUD samples first every frame; dropped when it sleeps. Always the first section.
    /// </summary>
    internal sealed class FrameSection : HudSection
    {
        private const float Percentile99 = 0.99f;

        private readonly FrameStatsSampler _sampler;
        private int _frameColumn;
        private int _frameTimeColumn;
        private int _cpuFrameColumn;
        private int _cpuMainThreadColumn;
        private int _cpuRenderThreadColumn;
        private int _gpuFrameColumn;
        private int _gcAllocatedColumn;

        public FrameSection(FrameStatsSampler sampler)
        {
            _sampler = sampler;
        }

        public override void AddCsvColumns(CsvColumns columns)
        {
            _frameColumn = columns.Add("frame");
            _frameTimeColumn = columns.Add("frameTimeMs");
            _cpuFrameColumn = columns.Add("cpuFrameMs");
            _cpuMainThreadColumn = columns.Add("cpuMainThreadMs");
            _cpuRenderThreadColumn = columns.Add("cpuRenderThreadMs");
            _gpuFrameColumn = columns.Add("gpuFrameMs");
            _gcAllocatedColumn = columns.Add("gcAllocatedInFrameBytes");
        }

        public override void WriteCsv(CsvRow row)
        {
            FrameStats stats = _sampler.Latest;
            row.Set(_frameColumn, UnityEngine.Time.frameCount);
            row.Set(_frameTimeColumn, stats.FrameTimeMs);
            row.Set(_cpuFrameColumn, stats.CpuFrameMs);
            row.Set(_cpuMainThreadColumn, stats.CpuMainThreadMs);
            row.Set(_cpuRenderThreadColumn, stats.CpuRenderThreadMs);
            row.Set(_gpuFrameColumn, stats.GpuFrameMs);
            row.Set(_gcAllocatedColumn, stats.GcAllocatedInFrameBytes < 0 ? double.NaN : stats.GcAllocatedInFrameBytes);
        }

        public override void AppendText(HudTextWriter text)
        {
            AppendText(text, _sampler.Latest, _sampler.History);
        }

        /// <summary>The group's text for given values (tests give their own).</summary>
        internal static void AppendText(HudTextWriter text, in FrameStats stats, FrameTimeHistory history)
        {
            float targetMs = text.Targets != null ? text.Targets.FrameTimeTargetMs : 0f;
            float averageMs = history.AverageMs();

            text.BeginGroup("Frame").BeginRow().Append("FPS ").AppendNumber(averageMs > 0f ? 1000f / averageMs : 0f);
            text.AppendMs("   frame ", averageMs, targetMs);
            text.AppendMs("   p99 ", history.Percentile(Percentile99), targetMs);
            text.AppendMs("   worst ", history.WorstMs(), targetMs);
            text.BeginRow().AppendMs("CPU ", stats.CpuFrameMs, targetMs);
            text.AppendMs(" (main ", stats.CpuMainThreadMs);
            text.AppendMs(", render ", stats.CpuRenderThreadMs);
            text.AppendMs(")   GPU ", stats.GpuFrameMs, targetMs);

            // Design rule of the projects using this HUD: the steady-state frame allocates 0 bytes, so any allocation is red.
            text.BeginRow().AppendBytes("GC alloc in frame ", stats.GcAllocatedInFrameBytes, 0);
        }
    }
}
