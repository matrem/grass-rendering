namespace GaiaGames.Diagnostics
{
    /// <summary>
    /// The CSV row of the current frame, given by <see cref="DebugHud"/> to <see cref="HudSection.WriteCsv"/> while a
    /// recording is on. A section sets its own cells with the column indices it got from
    /// <see cref="CsvColumns.Add"/>; cells left unset are empty in the file. Valid only during that call. A struct over
    /// the logger: passing it does not allocate.
    /// </summary>
    public readonly struct CsvRow
    {
        private readonly CsvLogger _logger;

        /// <summary>A row over the logger's current row; created by the HUD for each frame of a recording.</summary>
        public CsvRow(CsvLogger logger)
        {
            _logger = logger;
        }

        /// <summary>Sets one cell. NaN writes an empty cell ("not measured"). Does not allocate.</summary>
        public void Set(int column, double value)
        {
            _logger.Set(column, value);
        }
    }
}
