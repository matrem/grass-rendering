using System.Collections.Generic;
using UnityEngine;

namespace GaiaGames.Diagnostics
{
    /// <summary>
    /// The column layout of one CSV recording. When a recording starts, <see cref="DebugHud"/> clears it and gives it to
    /// every registered <see cref="HudSection"/> in turn (<see cref="HudSection.AddCsvColumns"/>): each section adds its
    /// columns and keeps the indices it gets back, then writes its cells with them every frame
    /// (<see cref="CsvRow.Set"/>). Owned by the HUD for its lifetime; filled only when a recording starts (allocates).
    /// </summary>
    public sealed class CsvColumns
    {
        private readonly List<string> _names = new List<string>(32);

        /// <summary>Number of columns added since the last <see cref="Clear"/>.</summary>
        public int Count => _names.Count;

        /// <summary>
        /// Adds a column and returns its index in the row. Names must be unique in the file; use camelCase with the unit
        /// (<c>cullGpuMs</c>, <c>visibleBlades</c>).
        /// </summary>
        public int Add(string name)
        {
            Debug.Assert(!string.IsNullOrEmpty(name), "A CSV column needs a name.");
            Debug.Assert(!_names.Contains(name), "CSV column added twice: " + name);
            _names.Add(name);
            return _names.Count - 1;
        }

        /// <summary>Name of a column, by the index <see cref="Add"/> returned.</summary>
        public string this[int column] => _names[column];

        /// <summary>Removes every column, before a new layout (the HUD calls it when a recording starts).</summary>
        public void Clear()
        {
            _names.Clear();
        }

        /// <summary>The names in column order, for the logger header. Allocates.</summary>
        public string[] ToArray()
        {
            return _names.ToArray();
        }
    }
}
