using GaiaGames.Diagnostics;

namespace GaiaGames.Scatter.Diagnostics
{
    /// <summary>
    /// The scatter's group in the debug HUD of the diagnostics package (design 12.1): its timings, red when over the
    /// budgets of the current <see cref="ScatterQuality"/>, then the driver's status lines; and its CSV columns.
    /// Later phases add the blade, memory, streaming and warning rows here.
    /// Created by the scatter driver (today <c>ScatterSpike</c>) when it starts, registered with
    /// <see cref="DebugHud.Register"/> and unregistered when it stops. The driver sets <see cref="Timings"/> every frame
    /// and <see cref="StatusText"/> when it changes; the HUD reads them from its own Update (see <see cref="HudSection"/>).
    /// The driver measures the scatter's GPU times only while <see cref="HudSection.IsActive"/> is true (HUD shown or
    /// recording), so a hidden HUD costs nothing.
    /// </summary>
    internal sealed class ScatterHudSection : HudSection
    {
        private int _cpuMainColumn;
        private int _generationColumn;
        private int _cullColumn;

        /// <summary>Timings of the last frame, set by the driver every frame.</summary>
        public ScatterStageTimings Timings { get; set; } = ScatterStageTimings.NotMeasured;

        /// <summary>Quality tier whose budgets are shown in red, or null for none.</summary>
        public ScatterQuality Quality { get; set; }

        /// <summary>
        /// Extra lines after the timings (state of the driver, its keys), or null. Rich text allowed. Set on change
        /// only: the HUD shows it at its refresh rate.
        /// </summary>
        public string StatusText { get; set; }

        public override void AddCsvColumns(CsvColumns columns)
        {
            _cpuMainColumn = columns.Add("scatterCpuMainMs");
            _generationColumn = columns.Add("generationGpuMs");
            _cullColumn = columns.Add("cullGpuMs");
        }

        public override void WriteCsv(CsvRow row)
        {
            ScatterStageTimings timings = Timings;
            row.Set(_cpuMainColumn, timings.CpuMainMs);
            row.Set(_generationColumn, timings.GenerationGpuMs);
            row.Set(_cullColumn, timings.CullGpuMs);
        }

        public override void AppendText(HudTextWriter text)
        {
            ScatterStageTimings timings = Timings;
            ScatterQuality quality = Quality;
            text.BeginGroup("Scatter");
            text.BeginRow().AppendMs("CPU main ", timings.CpuMainMs, quality != null ? quality.ScatterCpuMainBudgetMs : 0f);
            text.AppendMs("   generation ", timings.GenerationGpuMs, quality != null ? quality.GenerationGpuBudgetMs : 0f);
            text.AppendMs("   cull ", timings.CullGpuMs);
            if (!string.IsNullOrEmpty(StatusText))
            {
                text.Append("\n").Append(StatusText);
            }
        }
    }
}
