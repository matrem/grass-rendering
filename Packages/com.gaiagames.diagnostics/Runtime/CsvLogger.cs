using System.Globalization;
using System.IO;
using UnityEngine;

namespace GaiaGames.Diagnostics
{
    /// <summary>
    /// Per-frame value logger: rows of numbers in a buffer allocated up front, written out as CSV at the end of a run.
    /// Recording a row never allocates; text is produced only by <see cref="WriteTo"/>.
    /// Owned by <see cref="DebugHud"/>, which lays out its columns with <see cref="SetColumns"/> when a recording starts;
    /// any tool can also create its own. A row is written as <see cref="BeginRow"/>, <see cref="Set"/> per column,
    /// <see cref="EndRow"/>; columns not set stay empty in the file. Rows past the capacity are counted in
    /// <see cref="DroppedRows"/>.
    /// </summary>
    public sealed class CsvLogger
    {
        private readonly int _capacityRows;
        private string[] _columnNames;
        private double[] _values;
        private int _rowCount;
        private bool _rowOpen;
        private bool _rowDropped;

        /// <summary>Allocates the row buffer: <paramref name="capacityRows"/> x the column count. Call at startup.</summary>
        public CsvLogger(string[] columnNames, int capacityRows)
        {
            Debug.Assert(capacityRows > 0, "CsvLogger needs a positive row capacity.");
            _capacityRows = capacityRows;
            SetColumns(columnNames);
        }

        /// <summary>Number of columns of each row.</summary>
        public int ColumnCount => _columnNames.Length;

        /// <summary>Rows the buffer holds; rows past it are dropped and counted in <see cref="DroppedRows"/>.</summary>
        public int CapacityRows => _capacityRows;

        /// <summary>Rows recorded since the last <see cref="Clear"/>.</summary>
        public int RowCount => _rowCount;

        /// <summary>Rows not recorded because the buffer was full.</summary>
        public int DroppedRows { get; private set; }

        /// <summary>Name of a column, as written in the header.</summary>
        public string GetColumnName(int column)
        {
            return _columnNames[column];
        }

        /// <summary>
        /// Replaces the columns and clears the rows. The buffer is reallocated only when it must grow. Allocates: call
        /// when a recording starts, never during one.
        /// </summary>
        public void SetColumns(string[] columnNames)
        {
            Debug.Assert(columnNames != null && columnNames.Length > 0, "CsvLogger needs at least one column.");
            _columnNames = (string[])columnNames.Clone();
            int valueCount = _capacityRows * _columnNames.Length;
            if (_values == null || _values.Length < valueCount)
            {
                _values = new double[valueCount];
            }

            Clear();
        }

        /// <summary>Starts a row: every cell starts empty (NaN). Then <see cref="Set"/> each column, then <see cref="EndRow"/>. Does not allocate.</summary>
        public void BeginRow()
        {
            Debug.Assert(!_rowOpen, "BeginRow called twice without EndRow.");
            _rowOpen = true;
            _rowDropped = _rowCount >= _capacityRows;
            if (_rowDropped)
            {
                DroppedRows++;
                return;
            }

            // Every cell starts as NaN, written as an empty cell: a column nobody sets this frame stays "not measured".
            int rowStart = _rowCount * _columnNames.Length;
            for (int i = 0; i < _columnNames.Length; i++)
            {
                _values[rowStart + i] = double.NaN;
            }
        }

        /// <summary>Sets one cell of the current row; NaN writes an empty cell. Does not allocate.</summary>
        public void Set(int column, double value)
        {
            Debug.Assert(_rowOpen, "Set called outside BeginRow/EndRow.");
            Debug.Assert(column >= 0 && column < _columnNames.Length, "CSV column index out of range.");
            if (_rowDropped)
            {
                return;
            }

            _values[_rowCount * _columnNames.Length + column] = value;
        }

        /// <summary>Ends the current row. Does not allocate.</summary>
        public void EndRow()
        {
            Debug.Assert(_rowOpen, "EndRow called without BeginRow.");
            _rowOpen = false;
            if (!_rowDropped)
            {
                _rowCount++;
            }
        }

        /// <summary>Removes every row and resets <see cref="DroppedRows"/>; the columns stay.</summary>
        public void Clear()
        {
            _rowCount = 0;
            _rowOpen = false;
            DroppedRows = 0;
        }

        /// <summary>Writes the header and every recorded row, with dot decimals. Allocates: call at the end of a run only.</summary>
        public void WriteTo(TextWriter writer)
        {
            CultureInfo invariant = CultureInfo.InvariantCulture;
            writer.WriteLine(string.Join(",", _columnNames));
            int columnCount = _columnNames.Length;
            for (int row = 0; row < _rowCount; row++)
            {
                int rowStart = row * columnCount;
                for (int column = 0; column < columnCount; column++)
                {
                    if (column > 0)
                    {
                        writer.Write(',');
                    }

                    double value = _values[rowStart + column];
                    if (!double.IsNaN(value))
                    {
                        writer.Write(value.ToString("R", invariant));
                    }
                }

                writer.WriteLine();
            }
        }

        /// <summary>Writes the run to a file, creating its folder. Allocates: call at the end of a run only.</summary>
        public void WriteToFile(string path)
        {
            string folder = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(folder))
            {
                Directory.CreateDirectory(folder);
            }

            using (var writer = new StreamWriter(path))
            {
                WriteTo(writer);
            }
        }
    }
}
