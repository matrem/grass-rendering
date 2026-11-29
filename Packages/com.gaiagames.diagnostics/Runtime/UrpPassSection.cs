namespace GaiaGames.Diagnostics
{
    /// <summary>
    /// The HUD's "URP passes" group and its CSV columns: GPU time of the camera, shadows, SSAO, depth, colour and motion
    /// vectors passes (<see cref="UrpPassTimings"/>), red when over the limits of <see cref="DiagnosticsTargets"/>.
    /// Created by <see cref="DebugHud"/> when it wakes (shown or recording) and its "URP Pass Timings" setting is on,
    /// disposed when it sleeps, so the URP recorders run only while the HUD measures; always the second section.
    /// Samples the timings itself every frame.
    /// </summary>
    internal sealed class UrpPassSection : HudSection, System.IDisposable
    {
        private readonly UrpPassTimings _timings = new UrpPassTimings();
        private UrpPassTimes _times = UrpPassTimes.NotMeasured;
        private int _cameraColumn;
        private int _shadowsColumn;
        private int _ssaoColumn;
        private int _depthColumn;
        private int _colourColumn;
        private int _motionVectorsColumn;

        /// <summary>Times of the last <see cref="Sample"/>.</summary>
        public UrpPassTimes Times => _times;

        public override void AddCsvColumns(CsvColumns columns)
        {
            _cameraColumn = columns.Add("cameraGpuMs");
            _shadowsColumn = columns.Add("shadowsGpuMs");
            _ssaoColumn = columns.Add("ssaoGpuMs");
            _depthColumn = columns.Add("depthGpuMs");
            _colourColumn = columns.Add("colourGpuMs");
            _motionVectorsColumn = columns.Add("motionVectorsGpuMs");
        }

        public override void Sample()
        {
            _timings.Fill(ref _times);
        }

        public override void WriteCsv(CsvRow row)
        {
            row.Set(_cameraColumn, _times.CameraGpuMs);
            row.Set(_shadowsColumn, _times.ShadowsGpuMs);
            row.Set(_ssaoColumn, _times.SsaoGpuMs);
            row.Set(_depthColumn, _times.DepthGpuMs);
            row.Set(_colourColumn, _times.ColourGpuMs);
            row.Set(_motionVectorsColumn, _times.MotionVectorsGpuMs);
        }

        public override void AppendText(HudTextWriter text)
        {
            DiagnosticsTargets targets = text.Targets;
            bool hasTargets = targets != null;
            text.BeginGroup("URP passes (GPU, whole passes)");
            text.BeginRow().AppendMs("camera ", _times.CameraGpuMs, hasTargets ? targets.CameraGpuLimitMs : 0f);
            text.AppendMs("   shadows ", _times.ShadowsGpuMs, hasTargets ? targets.ShadowsGpuLimitMs : 0f);
            text.AppendMs("   SSAO ", _times.SsaoGpuMs, hasTargets ? targets.SsaoGpuLimitMs : 0f);
            text.BeginRow().AppendMs("depth ", _times.DepthGpuMs, hasTargets ? targets.DepthGpuLimitMs : 0f);
            text.AppendMs("   colour ", _times.ColourGpuMs, hasTargets ? targets.ColourGpuLimitMs : 0f);
            text.AppendMs("   motion vectors ", _times.MotionVectorsGpuMs, hasTargets ? targets.MotionVectorsGpuLimitMs : 0f);
        }

        public void Dispose()
        {
            _timings.Dispose();
        }
    }
}
