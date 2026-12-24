using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace PlainBytes.LiteDB.Studio.Controls.DocumentResults;

/// <summary>How the results show.</summary>
public enum DocumentResultsMode
{
    Grid,
    Json,
}

/// <summary>Asks the owner to edit a value, or one field of it. See <see cref="DocumentResultsViewModel.EditRequested"/>.</summary>
/// <param name="Row">The row to edit.</param>
/// <param name="Column">The column the edit started on, or null for the whole value, as from the JSON mode.</param>
public sealed class DocumentEditRequestedEventArgs(DocumentRow row, string? column) : EventArgs
{
    public DocumentRow Row { get; } = row;

    public string? Column { get; } = column;
}

/// <summary>
/// A view of query results: documents, or scalar values such as a SELECT can return, in a grid
/// or as JSON. Show it in a <c>ContentControl</c>; the <see cref="ViewLocator"/> finds
/// <see cref="DocumentResultsView"/>. Both modes virtualize and format a value only when it
/// scrolls into view, but every value given is kept: a caller with a large result pages it and
/// passes one page at a time, with fixed <c>columns</c> and a <c>caption</c> such as
/// "Documents 101–200 of 1,234". It is read-only unless <see cref="IsReadOnly"/> is false, and then
/// it only asks its owner to edit through <see cref="EditRequested"/>. Use it on the UI thread; it
/// never touches a database.
/// </summary>
public sealed partial class DocumentResultsViewModel : ObservableObject
{
    /// <summary>The single column of scalar results.</summary>
    public const string ValueColumn = "value";

    /// <summary>The key that leads the inferred columns when any document has it.</summary>
    public const string IdColumn = "_id";

    /// <summary>The <see cref="Caption"/> an owner sets while it reads, to show the wait beside a spinner.</summary>
    public const string LoadingText = "Loading…";

    private List<BsonValue> _values = [];

    /// <summary>Whether the values come from <see cref="Show"/>, not from before the first one or after <see cref="Clear"/>.</summary>
    private bool _isShown;
    private IReadOnlyList<BsonValue> _selectedValues = [];
    private IReadOnlyList<int> _selectedIndexes = [];

    public DocumentResultsViewModel()
    {
        Columns = [];
        Rows = [];
        JsonEntries = [];
    }

    /// <summary>The values shown, in order.</summary>
    public IReadOnlyList<BsonValue> Values => _values;

    /// <summary>
    /// The grid columns: the columns given to <see cref="Show"/>, then the other top-level keys of
    /// the documents in the order they first appear. Without given columns, <c>_id</c> comes first.
    /// Keys compare ignoring case, as BSON documents do; the first spelling seen names the column.
    /// When <see cref="IsScalar"/>, the single <see cref="ValueColumn"/>.
    /// </summary>
    public IReadOnlyList<string> Columns { get; private set; }

    /// <summary>One row per value, in order. <see cref="Replace"/>, <see cref="Insert"/> and <see cref="Remove"/> change it in place.</summary>
    public ObservableCollection<DocumentRow> Rows { get; private set; }

    /// <summary>One entry per value, in order, for the JSON mode.</summary>
    public ObservableCollection<JsonEntry> JsonEntries { get; private set; }

    /// <summary>Whether a value is not a document, so each value shows whole in the <see cref="ValueColumn"/>.</summary>
    public bool IsScalar { get; private set; }

    public int Count => _values.Count;

    /// <summary>
    /// The caller's caption, such as "First 100 documents", shown in place of the count. Null
    /// shows the count. <see cref="Show"/> sets it.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CountText), nameof(SaysLoading))]
    public partial string? Caption { get; set; }

    /// <summary>Whether the owner reads new values, so that there are none yet says nothing.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SaysLoading), nameof(ShowsEmpty))]
    public partial bool IsLoading { get; set; }

    /// <summary>Whether the caption is <see cref="LoadingText"/> during a read.</summary>
    public bool SaysLoading => IsLoading && Caption == LoadingText;

    /// <summary>Whether the owner shows an error, which then says more than that there are no values.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsEmpty))]
    public partial bool HasError { get; set; }

    /// <summary>Whether a result without values shows, with <see cref="CountText"/> as its title.</summary>
    public bool ShowsEmpty => _isShown && !IsLoading && !HasError && Count == 0;

    /// <summary>One sentence on why a result has no values or what to do then, or null.</summary>
    [ObservableProperty]
    public partial string? EmptyText { get; set; }

    /// <summary>The <see cref="Caption"/>, or the count in words, such as "100 documents" or "1 value".</summary>
    public string CountText => Caption ?? Count switch
    {
        0 => "No results",
        1 => IsScalar ? "1 value" : "1 document",
        _ => string.Create(CultureInfo.InvariantCulture, $"{Count:N0} {(IsScalar ? "values" : "documents")}"),
    };

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsGridMode), nameof(IsJsonMode))]
    public partial DocumentResultsMode Mode { get; set; }

    /// <summary>Whether the grid shows.</summary>
    public bool IsGridMode => Mode == DocumentResultsMode.Grid;

    /// <summary>Whether the JSON shows.</summary>
    public bool IsJsonMode => Mode == DocumentResultsMode.Json;

    /// <summary>
    /// Whether the view only shows. When false, a double-click or F2 on a row raises
    /// <see cref="EditRequested"/>; the owner edits and calls <see cref="Replace"/>, <see cref="Insert"/>
    /// or <see cref="Remove"/>. True by default.
    /// </summary>
    [ObservableProperty]
    public partial bool IsReadOnly { get; set; } = true;

    /// <summary>Raised when the user asks to edit a row while <see cref="IsReadOnly"/> is false.</summary>
    public event EventHandler<DocumentEditRequestedEventArgs>? EditRequested;

    /// <summary>The selected values, in result order. The same selection shows in both modes.</summary>
    public IReadOnlyList<BsonValue> SelectedValues => _selectedValues;

    /// <summary>The indexes of the selected values, ascending.</summary>
    public IReadOnlyList<int> SelectedIndexes => _selectedIndexes;

    /// <summary>
    /// Writes text to the clipboard. The view sets it to its top level's clipboard while it is
    /// shown; without it, <see cref="CopyCommand"/> does nothing.
    /// </summary>
    public Func<string, Task>? ClipboardWriter { get; set; }

    /// <summary>
    /// Content the owner puts in the view's toolbar, between the count and the Grid/JSON switch,
    /// such as a pager or a Refresh button. Null shows nothing.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasToolbarContent))]
    public partial object? ToolbarContent { get; set; }

    public bool HasToolbarContent => ToolbarContent is not null;

    /// <summary>
    /// True while the view model changes <see cref="Rows"/> and <see cref="JsonEntries"/>. The
    /// controls drop or shift their selection then; the view ignores that and restores the
    /// selection from <see cref="SelectedIndexes"/>, which is raised after every change.
    /// </summary>
    internal bool IsUpdating { get; private set; }

    /// <summary>
    /// Shows these values in place of the ones shown, keeping the mode and clearing the selection.
    /// Documents and scalar values may come in one list: when any value is not a document, every
    /// value shows whole in a single <see cref="ValueColumn"/>.
    /// </summary>
    /// <param name="values">The values, such as one page of a result.</param>
    /// <param name="columns">
    /// Columns to show first, in this order, so pages of one result keep their columns. Keys the
    /// documents have beyond them follow. Ignored for scalar results.
    /// </param>
    /// <param name="caption">The <see cref="Caption"/>, or null to show the count.</param>
    public void Show(IEnumerable<BsonValue> values, IReadOnlyList<string>? columns = null, string? caption = null)
    {
        ArgumentNullException.ThrowIfNull(values);

        _isShown = true;
        ShowCore(values.Select(value => value ?? BsonValue.Null).ToList(), columns, caption, []);
    }

    /// <summary>Shows nothing, and doesn't call it an empty result.</summary>
    public void Clear()
    {
        _isShown = false;
        ShowCore([], null, null, []);
    }

    /// <summary>
    /// Replaces the value at <paramref name="index"/>, for example after an edit, keeping the
    /// selection. When it fits the columns shown, only its row changes. When it adds a key or turns
    /// the results between documents and scalars, everything shows again with the same caption,
    /// and with the same columns first unless the results were scalar.
    /// </summary>
    public void Replace(int index, BsonValue value)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, _values.Count);
        value ??= BsonValue.Null;

        var values = _values.ToList();
        values[index] = value;
        if (!Fits(values, value))
        {
            ShowCore(values, KeptColumns(), Caption, _selectedIndexes);
            return;
        }

        Update(() =>
        {
            _values[index] = value;
            Rows[index] = new DocumentRow(index, value, Columns, IsScalar);
            JsonEntries[index] = new JsonEntry(index, value);
        });
        SetSelection(_selectedIndexes);
        OnPropertyChanged(nameof(Values));
    }

    /// <summary>
    /// Inserts a value at <paramref name="index"/>, from 0 to <see cref="Count"/>, for example
    /// after the owner adds a document. The selection stays on the same values. When it adds a key
    /// or turns the results between documents and scalars, everything shows again as for
    /// <see cref="Replace"/>.
    /// </summary>
    public void Insert(int index, BsonValue value)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(index, _values.Count);
        value ??= BsonValue.Null;

        var values = _values.ToList();
        values.Insert(index, value);
        var selected = _selectedIndexes.Select(selection => selection >= index ? selection + 1 : selection).ToList();
        if (!Fits(values, value))
        {
            ShowCore(values, KeptColumns(), Caption, selected);
            return;
        }

        Update(() =>
        {
            _values.Insert(index, value);
            Rows.Insert(index, new DocumentRow(index, value, Columns, IsScalar));
            JsonEntries.Insert(index, new JsonEntry(index, value));
            Renumber(index + 1);
        });
        SetSelection(selected);
        RaiseCount();
    }

    /// <summary>
    /// Removes the value at <paramref name="index"/>, for example after the owner deletes a
    /// document. The other selected values stay selected, and the columns stay.
    /// </summary>
    public void Remove(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, _values.Count);

        var values = _values.ToList();
        values.RemoveAt(index);
        var selected = _selectedIndexes.Where(selection => selection != index)
            .Select(selection => selection > index ? selection - 1 : selection)
            .ToList();
        if (values.Exists(value => !value.IsDocument) != IsScalar)
        {
            // The last scalar went: the documents show in their own columns.
            ShowCore(values, null, Caption, selected);
            return;
        }

        Update(() =>
        {
            _values.RemoveAt(index);
            Rows.RemoveAt(index);
            JsonEntries.RemoveAt(index);
            Renumber(index);
        });
        SetSelection(selected);
        RaiseCount();
    }

    /// <summary>Selects the values at these indexes; others and out-of-range ones are left out.</summary>
    public void Select(IEnumerable<int> indexes)
    {
        ArgumentNullException.ThrowIfNull(indexes);

        var selected = indexes.Where(index => index >= 0 && index < _values.Count).Distinct().Order().ToList();
        if (selected.SequenceEqual(_selectedIndexes))
        {
            return;
        }

        SetSelection(selected);
    }

    private void ShowCore(List<BsonValue> list, IReadOnlyList<string>? columns, string? caption, IReadOnlyList<int> selected)
    {
        var isScalar = list.Exists(value => !value.IsDocument);
        IReadOnlyList<string> shown = isScalar ? [ValueColumn] : InferColumns(list.Select(value => value.AsDocument), columns);

        Update(() =>
        {
            _values = list;
            IsScalar = isScalar;
            Columns = shown;
            Rows = new ObservableCollection<DocumentRow>(list.Select((value, index) => new DocumentRow(index, value, shown, isScalar)));
            JsonEntries = new ObservableCollection<JsonEntry>(list.Select((value, index) => new JsonEntry(index, value)));

            // Rows before columns: the grid then builds its new columns once, over the new rows.
            OnPropertyChanged(nameof(Values));
            OnPropertyChanged(nameof(IsScalar));
            OnPropertyChanged(nameof(Rows));
            OnPropertyChanged(nameof(JsonEntries));
            OnPropertyChanged(nameof(Columns));
        });
        SetSelection(selected.Where(index => index < list.Count).ToList());
        Caption = caption;
        RaiseCount();
    }

    /// <summary>Whether <paramref name="value"/>, now in <paramref name="values"/>, shows without rebuilding the rows.</summary>
    private bool Fits(List<BsonValue> values, BsonValue value)
    {
        var isScalar = values.Exists(other => !other.IsDocument);
        return isScalar == IsScalar
            && (isScalar || value.AsDocument.Keys.All(key => Columns.Contains(key, StringComparer.OrdinalIgnoreCase)));
    }

    /// <summary>The columns to keep when the rows are rebuilt: none after scalar results or no columns.</summary>
    private IReadOnlyList<string>? KeptColumns() => IsScalar || Columns.Count == 0 ? null : Columns;

    private void Update(Action change)
    {
        IsUpdating = true;
        try
        {
            change();
        }
        finally
        {
            IsUpdating = false;
        }
    }

    private void Renumber(int from)
    {
        for (var index = from; index < Rows.Count; index++)
        {
            Rows[index].Index = index;
            JsonEntries[index].Index = index;
        }
    }

    /// <summary>Sets the selection and raises it even when it is the same, so the view restores it in its controls.</summary>
    private void SetSelection(IReadOnlyList<int> selected)
    {
        _selectedIndexes = selected;
        _selectedValues = selected.Select(index => _values[index]).ToList();
        OnPropertyChanged(nameof(SelectedIndexes));
        OnPropertyChanged(nameof(SelectedValues));
    }

    private void RaiseCount()
    {
        OnPropertyChanged(nameof(Values));
        OnPropertyChanged(nameof(Count));
        OnPropertyChanged(nameof(CountText));
        OnPropertyChanged(nameof(ShowsEmpty));
    }

    /// <summary>
    /// Asks the owner to edit the row, as a double-click or F2 does. Does nothing while
    /// <see cref="IsReadOnly"/>.
    /// </summary>
    /// <returns>Whether the request was raised.</returns>
    public bool RequestEdit(DocumentRow row, string? column)
    {
        ArgumentNullException.ThrowIfNull(row);

        if (IsReadOnly)
        {
            return false;
        }

        EditRequested?.Invoke(this, new DocumentEditRequestedEventArgs(row, column));
        return true;
    }

    /// <summary>
    /// The text <see cref="CopyCommand"/> copies: one selected value as JSON, several as a JSON
    /// array, and every value as a JSON array when nothing is selected. Indented.
    /// </summary>
    public string GetCopyText() => _selectedValues.Count switch
    {
        0 => ToJson(),
        1 => JsonSerializer.Serialize(_selectedValues[0], indent: true),
        _ => JsonSerializer.Serialize(new BsonArray(_selectedValues), indent: true),
    };

    /// <summary>Copies <see cref="GetCopyText"/> through <see cref="ClipboardWriter"/>. Ctrl+C runs it in both modes.</summary>
    [RelayCommand]
    private Task Copy() => ClipboardWriter is { } write ? write(GetCopyText()) : Task.CompletedTask;

    /// <summary>
    /// All the values as one indented JSON array. It reads back with
    /// <see cref="JsonSerializer.Deserialize(string)"/>. Built on each call.
    /// </summary>
    public string ToJson() => JsonSerializer.Serialize(new BsonArray(_values), indent: true);

    /// <summary>
    /// The given columns, then the documents' other top-level keys in the order they first appear.
    /// Without given columns, <c>_id</c> comes first when any document has it. Keys compare
    /// ignoring case, as BSON documents do; the first spelling seen names the column.
    /// </summary>
    public static IReadOnlyList<string> InferColumns(IEnumerable<BsonDocument> documents, IReadOnlyList<string>? columns = null)
    {
        ArgumentNullException.ThrowIfNull(documents);

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var result = new List<string>();
        foreach (var column in columns ?? [])
        {
            if (seen.Add(column))
            {
                result.Add(column);
            }
        }

        var fixedCount = result.Count;
        string? id = null;
        foreach (var document in documents)
        {
            foreach (var key in document.Keys)
            {
                if (columns is null && string.Equals(key, IdColumn, StringComparison.OrdinalIgnoreCase))
                {
                    id ??= key;
                }
                else if (seen.Add(key))
                {
                    result.Add(key);
                }
            }
        }

        if (id is not null)
        {
            result.Insert(fixedCount, id);
        }

        return result;
    }
}
