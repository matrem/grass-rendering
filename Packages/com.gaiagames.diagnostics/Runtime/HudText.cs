using System.Collections.Generic;

namespace GaiaGames.Diagnostics
{
    /// <summary>
    /// Builds the whole HUD text: the header (title and keys), the quality level and its frame target, every section's
    /// group in order, and the CSV recording state. Allocates the result string: call at the HUD refresh rate only,
    /// and only while the HUD is visible.
    /// Created by <see cref="DebugHud"/> in <c>OnEnable</c>; reuses one <see cref="HudTextWriter"/>.
    /// </summary>
    internal sealed class HudText
    {
        private readonly HudTextWriter _writer = new HudTextWriter();

        /// <param name="recordingLogger">The logger while recording, null otherwise.</param>
        public string Build(string header, string qualityLevelName, DiagnosticsTargets targets, List<HudSection> sections, CsvLogger recordingLogger)
        {
            _writer.Clear();
            _writer.Targets = targets;
            _writer.Append(header).Append("\nQuality ").Append(qualityLevelName);
            if (targets != null && targets.FrameTimeTargetMs > 0f)
            {
                _writer.Append("  (frame target ").AppendNumber(targets.FrameTimeTargetMs).Append(" ms)");
            }

            for (int i = 0; i < sections.Count; i++)
            {
                sections[i].AppendText(_writer);
            }

            if (recordingLogger != null)
            {
                _writer.BeginGroup("CSV recording ").AppendCount(string.Empty, recordingLogger.RowCount)
                    .Append(" / ").AppendCount(string.Empty, recordingLogger.CapacityRows).Append(" frames");
                if (recordingLogger.DroppedRows > 0)
                {
                    _writer.AppendCount(", dropped ", recordingLogger.DroppedRows, 0);
                }
            }

            return _writer.ToString();
        }
    }
}
