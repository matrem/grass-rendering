namespace GaiaGames.Diagnostics
{
    /// <summary>
    /// One group of values in the <see cref="DebugHud"/> and its columns in the CSV recording. This is how a system adds
    /// its own data: derive from it, override the methods below, and register an instance with
    /// <see cref="DebugHud.Register"/> (and <see cref="DebugHud.Unregister"/> when the system stops).
    /// The system that registers it owns it: it creates it, sets its values every frame (fields of the derived class),
    /// and unregisters it. The HUD only reads it, from its own <c>Update</c>, in this order every frame:
    /// <see cref="Sample"/>, then <see cref="WriteCsv"/> while recording; and <see cref="AppendText"/> at the refresh
    /// rate while visible. Sections are shown and recorded in the order they were registered, after the HUD's own
    /// groups (Frame, URP passes).
    /// Values set by the owner in its own <c>Update</c> or <c>LateUpdate</c> may be those of this frame or of the
    /// previous one, depending on the script order: fine for values that are already a few frames late (GPU times).
    /// </summary>
    public abstract class HudSection
    {
        /// <summary>
        /// When a CSV recording starts: add this section's columns and keep the indices for <see cref="WriteCsv"/>.
        /// May allocate. A section registered during a recording joins the next recording.
        /// </summary>
        public virtual void AddCsvColumns(CsvColumns columns)
        {
        }

        /// <summary>
        /// Every frame, before the CSV row, whether or not the HUD is visible: read the values this section measures
        /// itself (most sections get theirs from their owner and leave this empty). Must not allocate.
        /// </summary>
        public virtual void Sample()
        {
        }

        /// <summary>Every frame while recording: set this section's cells of the row. Must not allocate.</summary>
        public virtual void WriteCsv(CsvRow row)
        {
        }

        /// <summary>
        /// At the HUD refresh rate, only while it is visible: append this section's group, starting with
        /// <see cref="HudTextWriter.BeginGroup"/>. May allocate a little (number formatting).
        /// </summary>
        public abstract void AppendText(HudTextWriter text);
    }
}
