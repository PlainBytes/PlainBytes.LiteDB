namespace PlainBytes.LiteDB.Studio.Controls.DocumentResults;

/// <summary>
/// One row of the results grid: a document, or a scalar value. Its cells are formatted when the
/// grid first shows them, so a large result costs little until it scrolls into view.
/// </summary>
public sealed class DocumentRow
{
    private readonly IReadOnlyList<string> _columns;
    private DocumentCell?[]? _cells;

    internal DocumentRow(int index, BsonValue value, IReadOnlyList<string> columns, bool isScalar)
    {
        Index = index;
        Value = value;
        _columns = columns;
        IsScalar = isScalar;
    }

    /// <summary>The value's index in <see cref="DocumentResultsViewModel.Values"/>.</summary>
    public int Index { get; internal set; }

    /// <summary>The value the row shows.</summary>
    public BsonValue Value { get; }

    /// <summary>Whether the row shows the value whole, in the single value column.</summary>
    public bool IsScalar { get; }

    /// <summary>The cell in the column at <paramref name="index"/>; <see cref="DocumentCell.Missing"/> past the last column.</summary>
    public DocumentCell Cell(int index)
    {
        if (index < 0 || index >= _columns.Count)
        {
            return DocumentCell.Missing;
        }

        _cells ??= new DocumentCell?[_columns.Count];
        return _cells[index] ??= Format(index);
    }

    private DocumentCell Format(int index)
    {
        if (IsScalar)
        {
            return DocumentCell.From(Value);
        }

        // BSON keys compare ignoring case, as the columns do.
        return Value.AsDocument.TryGetValue(_columns[index], out var value) ? DocumentCell.From(value) : DocumentCell.Missing;
    }
}
