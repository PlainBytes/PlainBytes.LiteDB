using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace PlainBytes.LiteDB.Studio.Controls.DocumentResults;

public partial class DocumentResultsView : UserControl
{
    /// <summary>The widest a column is sized to fit its cells; the user can drag it wider.</summary>
    public const double MaxColumnWidth = 400;

    private const string CellPaddingKey = "GridCellPadding";

    // The DataGrid theme keeps room for a sort icon in every header; the results don't sort.
    private const string SortIconWidthKey = "DataGridSortIconMinWidth";

    private static readonly KeyGesture FallbackCopy = new(Key.C, KeyModifiers.Control);

    // Hidden stand-ins for a cell and a header, styled as the grid's are, that columns are measured with.
    private readonly DocumentCellText _cellProbe = new(0);
    private readonly DataGridColumnHeader _headerProbe = new();

    private DocumentResultsViewModel? _model;
    private bool _syncing;
    private bool _sizePending;

    // The columns were sized with no rows, on their headers alone: the first rows size them again.
    private bool _sizedEmpty;

    public DocumentResultsView()
    {
        InitializeComponent();
        ResultsGrid.Resources[SortIconWidthKey] = 0d;
        _headerProbe.Resources[SortIconWidthKey] = 0d;
        var probes = new Panel
        {
            IsVisible = false,
            Children =
            {
                new DataGridCell { Content = _cellProbe },
                _headerProbe,
            },
        };
        AutomationProperties.SetAccessibilityView(probes, AccessibilityView.Raw);
        ((Panel)ResultsGrid.Parent!).Children.Add(probes);
        _cellProbe.AttachedToLogicalTree += (_, _) => SizeColumns();
        ResultsGrid.SelectionChanged += (_, _) =>
        {
            if (_model is { IsGridMode: true })
            {
                FromControl(ResultsGrid.SelectedItems.OfType<DocumentRow>().Select(row => row.Index));
            }
        };
        JsonList.SelectionChanged += (_, _) =>
        {
            if (_model is { IsJsonMode: true })
            {
                FromControl(JsonList.Selection.SelectedIndexes);
            }
        };
        ResultsGrid.DoubleTapped += OnGridDoubleTapped;
        JsonList.DoubleTapped += OnJsonDoubleTapped;
        AddHandler(KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);

        if (_model is not null)
        {
            _model.PropertyChanged -= OnModelPropertyChanged;
            DetachClipboard(_model);
        }

        _model = DataContext as DocumentResultsViewModel;
        if (_model is not null)
        {
            _model.PropertyChanged += OnModelPropertyChanged;
            AttachClipboard();
        }

        BuildColumns();
        ToControls();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        AttachClipboard();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        if (_model is not null)
        {
            DetachClipboard(_model);
        }
    }

    private void AttachClipboard()
    {
        if (_model is not null && TopLevel.GetTopLevel(this) is { Clipboard: { } clipboard })
        {
            _model.ClipboardWriter = WriteClipboard;

            Task WriteClipboard(string text) => clipboard.SetTextAsync(text);
        }
    }

    private static void DetachClipboard(DocumentResultsViewModel model) => model.ClipboardWriter = null;

    private void OnModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(DocumentResultsViewModel.Columns):
                BuildColumns();
                break;
            case nameof(DocumentResultsViewModel.Count):
                SizeFirstRows();
                break;
            case nameof(DocumentResultsViewModel.SelectedIndexes):
            case nameof(DocumentResultsViewModel.Mode):
                ToControls();
                break;
        }
    }

    /// <summary>
    /// Builds and sizes the grid's columns for the view model's. Columns the same as those shown,
    /// such as the next page of a collection or a re-run query, keep their widths, including any
    /// the user dragged, and cost nothing; unless they were sized with no rows, when the first
    /// rows size them again.
    /// </summary>
    private void BuildColumns()
    {
        if (_model is not null
            && ResultsGrid.Columns.Select(column => column.Header as string).SequenceEqual(_model.Columns, StringComparer.Ordinal))
        {
            SizeFirstRows();
            return;
        }

        ResultsGrid.Columns.Clear();
        if (_model is null)
        {
            return;
        }

        for (var index = 0; index < _model.Columns.Count; index++)
        {
            var column = index;
            ResultsGrid.Columns.Add(new DataGridTemplateColumn
            {
                Header = _model.Columns[index],
                IsReadOnly = true,
                CanUserResize = true,
                CellTemplate = new FuncDataTemplate<DocumentRow>((_, _) => new DocumentCellText(column), supportsRecycling: true),
            });
        }

        _sizePending = true;
        SizeColumns();
    }

    /// <summary>
    /// Sizes columns sized on their headers alone again once they have rows, whether a page of the
    /// same columns brought them, such as a file storage after its first upload, or a document was
    /// inserted, such as the first one added to an empty collection.
    /// </summary>
    private void SizeFirstRows()
    {
        if (_sizedEmpty && _model is { Rows.Count: > 0 })
        {
            _sizePending = true;
            SizeColumns();
        }
    }

    /// <summary>
    /// Gives each column a fixed width from a sample of its cells (see <see cref="ColumnSizer"/>),
    /// once per set of columns, so columns don't grow as rows scroll in. The probes take the
    /// grid's fonts only once they are styled, so until the view is attached it waits.
    /// </summary>
    private void SizeColumns()
    {
        if (!_sizePending || _model is null || !((ILogical)_cellProbe).IsAttachedToLogicalTree)
        {
            return;
        }

        _sizePending = false;
        var padding = this.TryFindResource(CellPaddingKey, out var value) && value is Thickness thickness
            ? thickness.Left + thickness.Right
            : 0;
        var rows = _model.Rows;
        _sizedEmpty = rows.Count == 0;
        for (var index = 0; index < ResultsGrid.Columns.Count && index < _model.Columns.Count; index++)
        {
            var width = ColumnSizer.Width(_model.Columns[index], rows, index, _model.Columns.Count, MeasureHeader, MeasureCell, padding, MaxColumnWidth);
            ResultsGrid.Columns[index].Width = new DataGridLength(width);
        }

        _cellProbe.Show(DocumentCell.Missing);
        _headerProbe.Content = null;
    }

    private double MeasureCell(DocumentCell cell)
    {
        _cellProbe.Show(cell);
        return TextWidth(_cellProbe);
    }

    /// <summary>The header's width less its padding: its text, and the room it keeps for a sort icon.</summary>
    private double MeasureHeader(string header)
    {
        // A new content invalidates only the text inside the header, so the header itself would
        // keep the width it measured for the last one.
        _headerProbe.Content = header;
        foreach (var part in _headerProbe.GetSelfAndVisualDescendants().OfType<Layoutable>())
        {
            part.InvalidateMeasure();
        }

        return Measured(_headerProbe, _headerProbe.Padding);
    }

    private static double TextWidth(TextBlock text) => Measured(text, text.Margin);

    private static double Measured(Layoutable control, Thickness padding)
    {
        control.Measure(Size.Infinity);
        return Math.Max(0, control.DesiredSize.Width - padding.Left - padding.Right);
    }

    /// <summary>
    /// The visible control's selection changed: the view model takes it. Changes while the view
    /// model updates its rows are the control dropping or shifting items; the view model restores
    /// the selection after.
    /// </summary>
    private void FromControl(IEnumerable<int> indexes)
    {
        if (_syncing || _model is null || _model.IsUpdating)
        {
            return;
        }

        _model.Select(indexes.ToList());
    }

    /// <summary>Selects the view model's selection in the visible control. The hidden one follows when the mode switches.</summary>
    private void ToControls()
    {
        if (_syncing || _model is null || _model.IsUpdating)
        {
            return;
        }

        _syncing = true;
        try
        {
            if (_model.IsGridMode)
            {
                SyncGrid(_model);
            }
            else
            {
                SyncJson(_model);
            }
        }
        finally
        {
            _syncing = false;
        }
    }

    private void SyncGrid(DocumentResultsViewModel model)
    {
        var wanted = new HashSet<int>(model.SelectedIndexes);
        var items = ResultsGrid.SelectedItems;
        var current = items.OfType<DocumentRow>().ToList();
        if (current.Count == wanted.Count && current.TrueForAll(row => wanted.Contains(row.Index)))
        {
            return;
        }

        if (wanted.Count > 0 && wanted.Count == model.Rows.Count)
        {
            ResultsGrid.SelectAll();
            return;
        }

        // The grid's SelectedItems costs about the selection's size per call, so change as few
        // items as it takes: clear when most of the selection goes, else remove and add the difference.
        var stale = current.FindAll(row => !wanted.Contains(row.Index));
        if (stale.Count > wanted.Count)
        {
            items.Clear();
            current.Clear();
        }
        else
        {
            foreach (var row in stale)
            {
                items.Remove(row);
            }
        }

        var kept = current.Where(row => wanted.Contains(row.Index)).Select(row => row.Index).ToHashSet();
        foreach (var index in model.SelectedIndexes)
        {
            if (!kept.Contains(index))
            {
                items.Add(model.Rows[index]);
            }
        }
    }

    private void SyncJson(DocumentResultsViewModel model)
    {
        var selection = JsonList.Selection;
        var wanted = model.SelectedIndexes;
        var current = selection.SelectedIndexes;
        if (current.Count == wanted.Count && new HashSet<int>(current).SetEquals(wanted))
        {
            return;
        }

        selection.BeginBatchUpdate();
        try
        {
            selection.Clear();

            // The indexes are ascending: select each run at once.
            for (var start = 0; start < wanted.Count;)
            {
                var end = start;
                while (end + 1 < wanted.Count && wanted[end + 1] == wanted[end] + 1)
                {
                    end++;
                }

                selection.SelectRange(wanted[start], wanted[end]);
                start = end + 1;
            }
        }
        finally
        {
            selection.EndBatchUpdate();
        }
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (_model is null)
        {
            return;
        }

        if (IsCopy(e))
        {
            // Text selected inside a JSON entry copies as text, as anywhere else.
            if (e.Source is SelectableTextBlock { SelectedText.Length: > 0 })
            {
                return;
            }

            e.Handled = true;
            _model.CopyCommand.Execute(null);
            return;
        }

        if (e.Key == Key.F2 && e.KeyModifiers == KeyModifiers.None && !_model.IsReadOnly
            && CurrentTarget(e) is { } target
            && _model.RequestEdit(target.Row, target.Column))
        {
            e.Handled = true;
        }
    }

    /// <summary>
    /// The row F2 edits: in the grid, the current cell's row and column, which the keyboard moves,
    /// not the first selected row; in JSON, the focused entry, or else the selection anchor.
    /// </summary>
    private (DocumentRow Row, string? Column)? CurrentTarget(KeyEventArgs e)
    {
        if (_model is null)
        {
            return null;
        }

        if (_model.IsGridMode)
        {
            var current = ResultsGrid.GetVisualDescendants().OfType<DataGridCell>()
                .FirstOrDefault(cell => cell.Classes.Contains(":current") && cell.DataContext is DocumentRow);
            if (current is { DataContext: DocumentRow row })
            {
                return (row, ColumnOf(current));
            }

            return ResultsGrid.SelectedItem is DocumentRow selected ? (selected, ResultsGrid.CurrentColumn?.Header as string) : null;
        }

        var index = (e.Source as Visual)?.FindAncestorOfType<ListBoxItem>(includeSelf: true) is { DataContext: JsonEntry entry }
            ? entry.Index
            : JsonList.Selection.AnchorIndex;
        return index >= 0 && index < _model.Rows.Count ? (_model.Rows[index], null) : null;
    }

    private bool IsCopy(KeyEventArgs e)
    {
        var gestures = Application.Current?.PlatformSettings?.HotkeyConfiguration.Copy;
        return gestures is { Count: > 0 } ? gestures.Any(gesture => gesture.Matches(e)) : FallbackCopy.Matches(e);
    }

    private void OnGridDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (_model is { IsReadOnly: false }
            && (e.Source as Visual)?.FindAncestorOfType<DataGridCell>(includeSelf: true) is { DataContext: DocumentRow row } cell
            && _model.RequestEdit(row, ColumnOf(cell)))
        {
            e.Handled = true;
        }
    }

    private void OnJsonDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (_model is { IsReadOnly: false }
            && (e.Source as Visual)?.FindAncestorOfType<ListBoxItem>(includeSelf: true) is { DataContext: JsonEntry entry }
            && _model.RequestEdit(_model.Rows[entry.Index], null))
        {
            e.Handled = true;
        }
    }

    private string? ColumnOf(DataGridCell cell) =>
        cell.Content is DocumentCellText { Column: var index } && _model is { } model && index < model.Columns.Count
            ? model.Columns[index]
            : null;

    /// <summary>
    /// A grid cell's text. It formats its row's cell when the row is shown or recycled, and draws
    /// numbers, ids and dates in mono type, and null, MinValue and MaxValue muted. Its margin is
    /// the header's side padding.
    /// </summary>
    private sealed class DocumentCellText : TextBlock
    {
        private readonly int _column;

        public DocumentCellText(int column)
        {
            _column = column;
            VerticalAlignment = VerticalAlignment.Center;
            TextTrimming = TextTrimming.CharacterEllipsis;
            TextWrapping = TextWrapping.NoWrap;
            Classes.Add("grid-cell");
        }

        /// <summary>The column the cell is in.</summary>
        public int Column => _column;

        protected override Type StyleKeyOverride => typeof(TextBlock);

        protected override void OnDataContextChanged(EventArgs e)
        {
            base.OnDataContextChanged(e);
            Show((DataContext as DocumentRow)?.Cell(_column) ?? DocumentCell.Missing);
        }

        /// <summary>Shows <paramref name="cell"/>'s text, in its type.</summary>
        internal void Show(DocumentCell cell)
        {
            Text = cell.Text;
            Classes.Set("mono", cell.IsMono);
            Classes.Set("muted", cell.IsMuted);
        }
    }
}
