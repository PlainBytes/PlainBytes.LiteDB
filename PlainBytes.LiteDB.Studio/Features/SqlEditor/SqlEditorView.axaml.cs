using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using AvaloniaEdit;
using AvaloniaEdit.Document;
using AvaloniaEdit.Editing;
using AvaloniaEdit.Rendering;

namespace PlainBytes.LiteDB.Studio.Features.SqlEditor;

/// <summary>
/// The SQL editor: an AvaloniaEdit text editor with LiteDB SQL highlighting, its text kept two-way
/// in step with <see cref="SqlEditorViewModel.Text"/>, and its caret and selection one way into the
/// view model. It underlines <see cref="SqlEditorViewModel.ErrorLocation"/>, and runs the
/// statements on <see cref="SqlEditorFeature.RunGesture"/> and
/// <see cref="SqlEditorFeature.RunCurrentStatementGesture"/> before the editor can take the keys.
/// </summary>
public partial class SqlEditorView : UserControl
{
    private readonly ErrorUnderline _underline = new();
    private SqlEditorViewModel? _viewModel;
    private bool _syncing;
    private bool _attached;
    private bool _subscribed;

    public SqlEditorView()
    {
        InitializeComponent();
        SqlText.SyntaxHighlighting = SqlHighlighting.Instance;
        SqlText.TextChanged += OnEditorTextChanged;
        SqlText.TextArea.Caret.PositionChanged += (_, _) => ShowEditorState();
        SqlText.TextArea.SelectionChanged += (_, _) => ShowEditorState();
        SqlText.TextArea.TextView.BackgroundRenderers.Add(_underline);
        AddHandler(KeyDownEvent, OnPreviewKeyDown, RoutingStrategies.Tunnel);
    }

    /// <summary>The error the editor underlines, or null.</summary>
    public SqlErrorLocation? UnderlinedError => _underline.Location;

    /// <summary>The text editor, for features that work on it, such as a completion window.</summary>
    public TextEditor Editor => SqlText;

    /// <summary>The editor's text area, where the caret, the selection and the keyboard input live.</summary>
    public TextArea TextArea => SqlText.TextArea;

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);

        Unsubscribe();
        _viewModel = DataContext as SqlEditorViewModel;
        if (_attached)
        {
            Subscribe();
        }

        ShowText();
        ShowEditorState();
        ShowError();
    }

    /// <summary>
    /// The host keeps views alive, so the view only listens to its view model while it is in the
    /// visual tree, and catches up with the text when it is attached again.
    /// </summary>
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _attached = true;
        Subscribe();
        ShowText();
        ShowError();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _attached = false;
        Unsubscribe();
        base.OnDetachedFromVisualTree(e);
    }

    private void Subscribe()
    {
        if (_viewModel is not null && !_subscribed)
        {
            _viewModel.PropertyChanged += OnViewModelPropertyChanged;
            _subscribed = true;
        }
    }

    private void Unsubscribe()
    {
        if (_viewModel is not null && _subscribed)
        {
            _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        }

        _subscribed = false;
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SqlEditorViewModel.Text))
        {
            ShowText();
        }
        else if (e.PropertyName == nameof(SqlEditorViewModel.ErrorLocation))
        {
            ShowError();
        }
    }

    /// <summary>
    /// Runs on the run shortcuts anywhere in the tab, tunnelling, so the editor can't take the
    /// keys first. Outside the tab the main window's bindings of the Query menu run them.
    /// </summary>
    private void OnPreviewKeyDown(object? sender, KeyEventArgs e)
    {
        if (_viewModel is not { } query)
        {
            return;
        }

        if (SqlEditorFeature.RunGesture.Matches(e))
        {
            e.Handled = true;
            _ = query.RunAsync();
        }
        else if (SqlEditorFeature.RunCurrentStatementGesture.Matches(e))
        {
            e.Handled = true;
            _ = query.RunCurrentStatementAsync();
        }
    }

    /// <summary>
    /// Gives the view model the editor's caret and selection, which a run reads. A rectangular
    /// selection counts as none, so Run takes the whole text.
    /// </summary>
    private void ShowEditorState()
    {
        if (_viewModel is not { } query)
        {
            return;
        }

        // A rectangular selection is no run of text, so it runs as if nothing were selected.
        var selection = SqlText.TextArea.Selection;
        var none = selection.IsEmpty || selection is RectangleSelection;
        query.CaretOffset = SqlText.CaretOffset;
        query.SelectionStart = none ? SqlText.CaretOffset : SqlText.SelectionStart;
        query.SelectionLength = none ? 0 : SqlText.SelectionLength;
    }

    private void ShowError()
    {
        var location = _viewModel?.ErrorLocation;
        if (_underline.Location == location)
        {
            return;
        }

        _underline.Location = location;
        SqlText.TextArea.TextView.InvalidateLayer(_underline.Layer);
    }

    private void OnEditorTextChanged(object? sender, EventArgs e)
    {
        if (_syncing || _viewModel is null)
        {
            return;
        }

        _syncing = true;
        try
        {
            _viewModel.Text = SqlText.Text;
        }
        finally
        {
            _syncing = false;
        }
    }

    /// <summary>Shows the view model's text, unless the editor already holds it, so the caret and undo stay.</summary>
    private void ShowText()
    {
        var text = _viewModel?.Text ?? string.Empty;
        if (_syncing || string.Equals(SqlText.Text, text, StringComparison.Ordinal))
        {
            return;
        }

        _syncing = true;
        try
        {
            SqlText.Text = text;
        }
        finally
        {
            _syncing = false;
        }
    }

    /// <summary>
    /// Underlines the error in signal-fail. An error with no length, at the end of a statement
    /// that stops too soon, underlines the character before it.
    /// </summary>
    private sealed class ErrorUnderline : IBackgroundRenderer
    {
        public SqlErrorLocation? Location { get; set; }

        public KnownLayer Layer => KnownLayer.Selection;

        public void Draw(TextView textView, DrawingContext drawingContext)
        {
            if (Location is not { } location || textView.Document is not { } document)
            {
                return;
            }

            var start = Math.Clamp(location.Offset, 0, document.TextLength);
            var end = Math.Clamp(location.Offset + location.Length, start, document.TextLength);
            if (start == end)
            {
                if (start > 0)
                {
                    start--;
                }
                else if (end < document.TextLength)
                {
                    end++;
                }
                else
                {
                    return;
                }
            }

            var brush = textView.TryFindResource("SignalFailBrush", textView.ActualThemeVariant, out var value) && value is IBrush found
                ? found
                : Brushes.Red;
            var pen = new Pen(brush, 2);
            textView.EnsureVisualLines();
            var segment = new TextSegment { StartOffset = start, EndOffset = end };
            foreach (var rect in BackgroundGeometryBuilder.GetRectsForSegment(textView, segment))
            {
                var y = rect.Bottom - 1;
                drawingContext.DrawLine(pen, new Point(rect.Left, y), new Point(rect.Right, y));
            }
        }
    }
}
