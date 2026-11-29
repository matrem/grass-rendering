using System.Globalization;
using System.Text;

namespace GaiaGames.Diagnostics
{
    /// <summary>
    /// Formats the HUD text, so that every <see cref="HudSection"/> looks the same: groups, indented rows, times in
    /// milliseconds with two decimals, "-" for a value not measured (NaN), and values over their limit in red
    /// (UI Toolkit rich text). Owned by the HUD's text builder and reused; it rebuilds the text at the HUD refresh rate,
    /// only while the HUD is visible. Appending numbers allocates a little: never call it every frame.
    /// A section writes, for example:
    /// <c>text.BeginGroup("Scatter").BeginRow().AppendMs("cull ", cullMs, limitMs).AppendCount("   overflow ", overflow, 0);</c>
    /// </summary>
    public sealed class HudTextWriter
    {
        /// <summary>Rich text tag that starts a value over its limit (red).</summary>
        public const string RedTag = "<color=#FF5050>";

        /// <summary>Rich text tag that ends <see cref="RedTag"/>.</summary>
        public const string EndColourTag = "</color>";

        /// <summary>Text shown for a value not measured (NaN).</summary>
        public const string NotMeasured = "-";

        private readonly StringBuilder _builder = new StringBuilder(2048);

        /// <summary>
        /// Targets of the current quality level, or null when the HUD has none. A section with its own targets can
        /// derive an asset from <see cref="DiagnosticsTargets"/> and cast this.
        /// </summary>
        public DiagnosticsTargets Targets { get; set; }

        /// <summary>The text so far, for what the helpers do not cover. Rich text tags are allowed.</summary>
        public StringBuilder Builder => _builder;

        /// <summary>Empties the text; the HUD calls it before each rebuild.</summary>
        public void Clear()
        {
            _builder.Clear();
        }

        /// <summary>Starts a group: an empty line, then its title. Every section starts with one.</summary>
        public HudTextWriter BeginGroup(string title)
        {
            _builder.Append("\n\n").Append(title);
            return this;
        }

        /// <summary>Starts an indented row of the current group.</summary>
        public HudTextWriter BeginRow()
        {
            _builder.Append("\n  ");
            return this;
        }

        /// <summary>Appends text as it is (rich text tags allowed). Does not allocate.</summary>
        public HudTextWriter Append(string text)
        {
            _builder.Append(text);
            return this;
        }

        /// <summary>Appends a number with two decimals and a dot (no unit).</summary>
        public HudTextWriter AppendNumber(float value)
        {
            if (float.IsNaN(value))
            {
                _builder.Append(NotMeasured);
                return this;
            }

            _builder.Append(value.ToString("F2", CultureInfo.InvariantCulture));
            return this;
        }

        /// <summary>
        /// Appends <paramref name="label"/> then a time ("1.25 ms"), red when over <paramref name="limitMs"/>
        /// (0 or less: no limit), "-" when NaN.
        /// </summary>
        public HudTextWriter AppendMs(string label, float valueMs, float limitMs = 0f)
        {
            _builder.Append(label);
            if (float.IsNaN(valueMs))
            {
                _builder.Append(NotMeasured);
                return this;
            }

            bool overLimit = limitMs > 0f && valueMs > limitMs;
            if (overLimit)
            {
                _builder.Append(RedTag);
            }

            AppendNumber(valueMs);
            _builder.Append(" ms");
            if (overLimit)
            {
                _builder.Append(EndColourTag);
            }

            return this;
        }

        /// <summary>
        /// Appends <paramref name="label"/> then a count, red when over <paramref name="limit"/> (negative: no limit;
        /// 0 for a warning counter that must stay at 0), "-" when the count is negative (not measured).
        /// </summary>
        public HudTextWriter AppendCount(string label, long count, long limit = -1)
        {
            return AppendInteger(label, count, limit, null);
        }

        /// <summary>
        /// Appends <paramref name="label"/> then a size in bytes ("128 B"), red when over <paramref name="limitBytes"/>
        /// (negative: no limit), "-" when negative (not measured).
        /// </summary>
        public HudTextWriter AppendBytes(string label, long bytes, long limitBytes = -1)
        {
            return AppendInteger(label, bytes, limitBytes, " B");
        }

        public override string ToString()
        {
            return _builder.ToString();
        }

        private HudTextWriter AppendInteger(string label, long value, long limit, string unit)
        {
            _builder.Append(label);
            if (value < 0)
            {
                _builder.Append(NotMeasured);
                return this;
            }

            bool overLimit = limit >= 0 && value > limit;
            if (overLimit)
            {
                _builder.Append(RedTag);
            }

            _builder.Append(value);
            if (unit != null)
            {
                _builder.Append(unit);
            }

            if (overLimit)
            {
                _builder.Append(EndColourTag);
            }

            return this;
        }
    }
}
