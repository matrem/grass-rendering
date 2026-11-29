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
    /// A hidden HUD costs nothing: it measures only while it is shown or recording. <see cref="OnActivated"/> and
    /// <see cref="OnDeactivated"/> mark that period; the section, and its owner through <see cref="IsActive"/>,
    /// measure only between them (GPU markers, readbacks). Outside it the HUD calls no other method.
    /// Values set by the owner in its own <c>Update</c> or <c>LateUpdate</c> may be those of this frame or of the
    /// previous one, depending on the script order: fine for values that are already a few frames late (GPU times).
    /// </summary>
    public abstract class HudSection
    {
        /// <summary>
        /// True between <see cref="OnActivated"/> and <see cref="OnDeactivated"/>: the HUD shows or records this
        /// section. The owner reads it every frame to measure only while it is true.
        /// </summary>
        public bool IsActive { get; private set; }

        /// <summary>
        /// When the HUD starts measuring this section: it is shown or a recording starts, or the section is registered
        /// while the HUD measures. Start what the section measures itself. May allocate (not every frame).
        /// </summary>
        public virtual void OnActivated()
        {
        }

        /// <summary>
        /// When the HUD stops measuring this section: hidden and not recording, disabled, or the section unregistered.
        /// Stop what <see cref="OnActivated"/> started.
        /// </summary>
        public virtual void OnDeactivated()
        {
        }

        /// <summary>
        /// Called by the HUD only: sets <see cref="IsActive"/> and calls <see cref="OnActivated"/> or
        /// <see cref="OnDeactivated"/> when the state changes.
        /// </summary>
        internal void SetActive(bool active)
        {
            if (active == IsActive)
            {
                return;
            }

            IsActive = active;
            if (active)
            {
                OnActivated();
            }
            else
            {
                OnDeactivated();
            }
        }

        /// <summary>
        /// When a CSV recording starts: add this section's columns and keep the indices for <see cref="WriteCsv"/>.
        /// May allocate. A section registered during a recording joins the next recording.
        /// </summary>
        public virtual void AddCsvColumns(CsvColumns columns)
        {
        }

        /// <summary>
        /// Every frame while active, before the CSV row. For a section that measures its values itself: the HUD is
        /// then the only code that updates it (the URP passes section reads its timings here). A section whose owner
        /// sets the values from its own Update leaves this empty. Must not allocate.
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
