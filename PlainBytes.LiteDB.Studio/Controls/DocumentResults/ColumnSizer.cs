namespace PlainBytes.LiteDB.Studio.Controls.DocumentResults;

/// <summary>
/// Sizes a results grid column once, from a bounded sample of its cells: the first rows, at most
/// <see cref="SampleRows"/> and fewer for wide results (see <see cref="SampleSize"/>), are ranked
/// by about how many characters each cell shows, without formatting them, and only the
/// <see cref="MeasuredCells"/> longest, and the header, are formatted and measured. So a large or
/// wide result costs about the same as a small one.
/// </summary>
public static class ColumnSizer
{
    /// <summary>The most rows, from the first, the sample looks at.</summary>
    public const int SampleRows = 1_000;

    /// <summary>The most cells, across all columns, the sample looks at.</summary>
    public const int SampleCells = 20_000;

    /// <summary>How many of the sample's longest cells are measured.</summary>
    public const int MeasuredCells = 5;

    /// <summary>How many rows the sample looks at for a result of <paramref name="columnCount"/> columns: at least one.</summary>
    public static int SampleSize(int columnCount) => Math.Clamp(SampleCells / Math.Max(1, columnCount), 1, SampleRows);

    /// <summary>
    /// The longest cells of the column at <paramref name="column"/> in the first
    /// <see cref="SampleSize"/> rows, by about their character count, longest first; at most
    /// <see cref="MeasuredCells"/>, and none that are empty. Only those cells are formatted.
    /// </summary>
    public static IReadOnlyList<DocumentCell> Longest(IReadOnlyList<DocumentRow> rows, int column, int columnCount)
    {
        ArgumentNullException.ThrowIfNull(rows);

        // Row indexes with their lengths, longest first; an equal length goes after, so earlier rows win ties.
        var longest = new List<(int Row, int Length)>(MeasuredCells + 1);
        var count = Math.Min(rows.Count, SampleSize(columnCount));
        for (var index = 0; index < count; index++)
        {
            var length = rows[index].LengthHint(column);
            if (length == 0 || (longest.Count == MeasuredCells && length <= longest[^1].Length))
            {
                continue;
            }

            var at = longest.FindIndex(kept => kept.Length < length);
            longest.Insert(at < 0 ? longest.Count : at, (index, length));
            if (longest.Count > MeasuredCells)
            {
                longest.RemoveAt(MeasuredCells);
            }
        }

        return longest.ConvertAll(kept => rows[kept.Row].Cell(column));
    }

    /// <summary>
    /// The column's width: the widest of its header and its <see cref="Longest"/> cells, as
    /// measured, rounded up, plus <paramref name="padding"/>, and no wider than <paramref name="maxWidth"/>.
    /// </summary>
    /// <param name="header">The column's header text.</param>
    /// <param name="rows">The rows of the result.</param>
    /// <param name="column">The column's index.</param>
    /// <param name="columnCount">How many columns the result has, which bounds the sample.</param>
    /// <param name="measureHeader">The width of a header text in the header's font.</param>
    /// <param name="measureCell">The width of a cell's text in the font the cell is drawn in.</param>
    /// <param name="padding">The cell's side padding, both sides together.</param>
    /// <param name="maxWidth">The widest the column is sized to.</param>
    public static double Width(
        string header,
        IReadOnlyList<DocumentRow> rows,
        int column,
        int columnCount,
        Func<string, double> measureHeader,
        Func<DocumentCell, double> measureCell,
        double padding,
        double maxWidth)
    {
        ArgumentNullException.ThrowIfNull(header);
        ArgumentNullException.ThrowIfNull(measureHeader);
        ArgumentNullException.ThrowIfNull(measureCell);

        var widest = measureHeader(header);
        foreach (var cell in Longest(rows, column, columnCount))
        {
            widest = Math.Max(widest, measureCell(cell));
        }

        return Math.Min(maxWidth, Math.Ceiling(widest) + padding);
    }
}
