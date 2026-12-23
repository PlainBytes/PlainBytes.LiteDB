using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Threading;
using AvaloniaEdit;
using AvaloniaEdit.CodeCompletion;
using AvaloniaEdit.Document;
using AvaloniaEdit.Editing;
using AvaloniaEdit.Rendering;
using Avalonia.VisualTree;
using PlainBytes.LiteDB.Studio.Controls;

namespace PlainBytes.LiteDB.Studio.Features.SqlEditor;

/// <summary>
/// The SQL editor: an AvaloniaEdit text editor with LiteDB SQL highlighting, its text kept two-way
/// in step with <see cref="SqlEditorViewModel.Text"/>, and its caret and selection one way into the
/// view model. It underlines <see cref="SqlEditorViewModel.ErrorLocation"/>, and runs the
/// statements on <see cref="SqlEditorFeature.RunGesture"/> and
/// <see cref="SqlEditorFeature.RunCurrentStatementGesture"/> before the editor can take the keys.
/// It offers the words of <see cref="SqlLanguage"/> in a completion window on
/// <see cref="CompletionGesture"/> and when a word starts, outside strings and comments. While
/// it shows its tab it is the tab's <see cref="SqlEditorViewModel.Editor"/>, so Run again and
/// Insert from the history change the text as edits that can be undone. The history panel can be
/// dragged wider or narrower, down to <see cref="HistoryMinWidth"/>, and Enter or a double-click on
/// one of its queries runs it again.
/// </summary>
public partial class SqlEditorView : UserControl, ISqlTextEditor
{
    private readonly ErrorUnderline _underline = new();
    private SqlEditorViewModel? _viewModel;
    private bool _syncing;
    private bool _attached;
    private bool _subscribed;
    private bool _swallowSpace;
    private NavigationMethod _switchFocus;
    private bool _switchLostFocus;
    private CompletionWindow? _completion;
    private StyleInclude? _completionStyles;

    /// <summary>The keywords and functions, while the view has no tab.</summary>
    private static readonly SqlCompletionSource Fallback = new();

    public SqlEditorView()
    {
        InitializeComponent();
        SqlText.SyntaxHighlighting = SqlHighlighting.Instance;
        SqlText.TextChanged += OnEditorTextChanged;
        SqlText.TextArea.Caret.PositionChanged += (_, _) => ShowEditorState();
        SqlText.TextArea.SelectionChanged += (_, _) => ShowEditorState();
        SqlText.TextArea.TextView.BackgroundRenderers.Add(_underline);
        SqlText.TextArea.TextEntering += OnTextEntering;
        SqlText.TextArea.TextEntered += OnTextEntered;
        AddHandler(KeyDownEvent, OnPreviewKeyDown, RoutingStrategies.Tunnel);
        AddHandler(GotFocusEvent, OnSwitchGotFocus, handledEventsToo: true);
        AddHandler(LostFocusEvent, OnSwitchLostFocus, handledEventsToo: true);
        HistoryList.DoubleTapped += OnHistoryDoubleTapped;
        // The list box may take Enter for its own selection first.
        HistoryList.AddHandler(KeyDownEvent, OnHistoryKeyDown, RoutingStrategies.Bubble, handledEventsToo: true);
    }

    /// <summary>The history panel's width when it first shows.</summary>
    public const double HistoryStartWidth = 320;

    /// <summary><see cref="HistoryStartWidth"/> as the column's width.</summary>
    public static GridLength HistoryStartLength { get; } = new(HistoryStartWidth);

    /// <summary>The narrowest the history panel can be dragged.</summary>
    public const double HistoryMinWidth = 200;

    /// <summary>The shortcut that opens the completion window where the caret is.</summary>
    public static KeyGesture CompletionGesture { get; } = new(Key.Space, KeyModifiers.Control);

    /// <summary>The open completion window, or null.</summary>
    public CompletionWindow? Completion => _completion;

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
        ShowHistoryColumn();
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
        ShowHistoryColumn();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _attached = false;
        _switchLostFocus = false;
        CloseCompletion();
        Unsubscribe();
        base.OnDetachedFromVisualTree(e);
    }

    private void Subscribe()
    {
        if (_viewModel is not null && !_subscribed)
        {
            _viewModel.PropertyChanged += OnViewModelPropertyChanged;
            _viewModel.History.PropertyChanged += OnHistoryPropertyChanged;
            _viewModel.Editor = this;
            _subscribed = true;
        }
    }

    private void Unsubscribe()
    {
        if (_viewModel is not null && _subscribed)
        {
            _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
            _viewModel.History.PropertyChanged -= OnHistoryPropertyChanged;
            if (_viewModel.Editor == this)
            {
                _viewModel.Editor = null;
            }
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
        else if (e.PropertyName == nameof(SqlEditorViewModel.IsRunning) && _viewModel is { IsRunning: true })
        {
            // A run from the Query menu's shortcuts or the menu itself closes the window too.
            CloseCompletion();
        }
        else if (e.PropertyName == nameof(SqlEditorViewModel.SelectedResult) && _switchLostFocus)
        {
            Dispatcher.UIThread.Post(FocusChosenView);
        }
    }

    private void OnSwitchGotFocus(object? sender, FocusChangedEventArgs e)
    {
        // An arrow chooses as it moves the focus, so its option can be hidden before this is raised.
        if (e.Source is Visual { IsEffectivelyVisible: true })
        {
            _switchLostFocus = false;
        }

        if (IsViewOption(e.Source))
        {
            _switchFocus = e.NavigationMethod;
        }
    }

    /// <summary>Choosing a view can hide the switch it was chosen in, which leaves the focus nowhere.</summary>
    private void OnSwitchLostFocus(object? sender, FocusChangedEventArgs e)
    {
        if (_attached && IsViewOption(e.Source) && e.Source is Visual { IsEffectivelyVisible: false })
        {
            _switchLostFocus = true;
            Dispatcher.UIThread.Post(FocusChosenView);
        }
    }

    /// <summary>
    /// Gives the focus a hidden switch lost to the chosen view's option in the switches that show,
    /// the way it was given before, unless something else has it by now. While a run has no result
    /// yet none show, so the next result tries again.
    /// </summary>
    private void FocusChosenView()
    {
        if (!_switchLostFocus || !_attached)
        {
            return;
        }

        if (TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() is not null)
        {
            _switchLostFocus = false;
            return;
        }

        // A toolbar shown for the first time has no switches before its layout.
        UpdateLayout();
        this.GetVisualDescendants().OfType<TabStripItem>()
            .FirstOrDefault(option => option is { IsSelected: true, IsEffectivelyVisible: true } && IsViewOption(option))?
            .Focus(_switchFocus);
    }

    // The switches of the results are the only ones in this view.
    private static bool IsViewOption(object? source) =>
        source is TabStripItem option && option.FindAncestorOfType<SegmentedSwitch>() is not null;

    private void OnHistoryPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(QueryHistoryViewModel.IsOpen))
        {
            ShowHistoryColumn();
        }
    }

    /// <summary>
    /// Lets the history column take its width while the panel shows, and none while it is off. Its
    /// own width stays, so the panel shows again as wide as it was dragged, and the splitter's
    /// Enter and double-click put back the width it started with.
    /// </summary>
    private void ShowHistoryColumn()
    {
        var column = EditorGrid.ColumnDefinitions[2];
        var isOpen = _viewModel?.History.IsOpen == true;
        column.MinWidth = isOpen ? HistoryMinWidth : 0;
        column.MaxWidth = isOpen ? double.PositiveInfinity : 0;
    }

    /// <summary>A double-click on a query of the history runs it again.</summary>
    private void OnHistoryDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (e.Source is Visual source && source.FindAncestorOfType<ListBoxItem>(includeSelf: true) is not null)
        {
            e.Handled = RunAgainFromHistory();
        }
    }

    /// <summary>Enter on the picked query of the history runs it again.</summary>
    private void OnHistoryKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && e.KeyModifiers == KeyModifiers.None)
        {
            e.Handled = RunAgainFromHistory();
        }
    }

    private bool RunAgainFromHistory()
    {
        if (_viewModel?.History.RunAgainCommand is not { } command || !command.CanExecute(null))
        {
            return false;
        }

        command.Execute(null);
        return true;
    }

    /// <summary>
    /// Runs on the run shortcuts anywhere in the tab, tunnelling, so the editor can't take the
    /// keys first, and closes an open completion window first. Outside the tab the main window's
    /// bindings of the Query menu run them. In the editor the completion shortcut opens the
    /// completion window.
    /// </summary>
    private void OnPreviewKeyDown(object? sender, KeyEventArgs e)
    {
        _swallowSpace = false;
        if (CompletionGesture.Matches(e) && SqlText.TextArea.IsKeyboardFocusWithin)
        {
            e.Handled = true;
            // Some platforms send the space as text too; the editor must not type it.
            _swallowSpace = true;
            ShowCompletion();
            return;
        }

        if (_viewModel is not { } query)
        {
            return;
        }

        if (SqlEditorFeature.RunGesture.Matches(e))
        {
            e.Handled = true;
            CloseCompletion();
            _ = query.RunAsync();
        }
        else if (SqlEditorFeature.RunCurrentStatementGesture.Matches(e))
        {
            e.Handled = true;
            CloseCompletion();
            _ = query.RunCurrentStatementAsync();
        }
    }

    /// <summary>
    /// Keeps the completion shortcut's space out of the text, and closes the completion window
    /// when a character that can't be part of a word is typed.
    /// </summary>
    private void OnTextEntering(object? sender, TextInputEventArgs e)
    {
        if (_swallowSpace && e.Text == " ")
        {
            _swallowSpace = false;
            e.Handled = true;
            return;
        }

        if (_completion is not null && !string.IsNullOrEmpty(e.Text) && !e.Text.All(SqlLanguage.IsWordPart))
        {
            CloseCompletion();
        }
    }

    /// <summary>
    /// Opens the completion window when a typed character starts a word, when a space follows
    /// a word after which a collection comes, or when a dot ends a field path such as <c>$.</c>,
    /// and closes it when nothing in it matches the word any more.
    /// </summary>
    private void OnTextEntered(object? sender, TextInputEventArgs e)
    {
        if (_completion is { } completion)
        {
            if (completion.CompletionList.CurrentList.Count == 0)
            {
                CloseCompletion();
            }

            return;
        }

        if (string.IsNullOrEmpty(e.Text))
        {
            return;
        }

        if (e.Text[^1] == ' ')
        {
            ShowCompletion(SqlCompletionPlace.Collections);
            return;
        }

        if (e.Text[^1] == '.')
        {
            ShowCompletion(SqlCompletionPlace.Fields);
            return;
        }

        if (e.Text.Length != 1 || !SqlLanguage.IsWordStart(e.Text[0]))
        {
            return;
        }

        var caret = SqlText.CaretOffset;
        if (caret >= 2 && SqlLanguage.IsWordPart(SqlText.Document.GetCharAt(caret - 2)))
        {
            return;
        }

        ShowCompletion();
    }

    /// <summary>
    /// Opens the completion window on the word that ends at the caret, with what
    /// <see cref="SqlCompletion.At"/> offers there that starts with it. Nothing opens where it
    /// offers nothing, when nothing matches, or at another place than <paramref name="only"/>.
    /// </summary>
    private void ShowCompletion(SqlCompletionPlace? only = null)
    {
        var caret = SqlText.CaretOffset;
        // The whole text: the statement's FROM may come after the caret, and At bounds how far it reads.
        if (SqlCompletion.At(SqlText.Document.Text, caret) is not { } context
            || (only is { } place && context.Place != place))
        {
            return;
        }

        var (start, prefix) = (context.Start, context.Prefix);
        var source = _viewModel?.Completions ?? Fallback;
        var items = source.For(context);
        if (items is null)
        {
            // The fields are still being sampled on the tab's worker: typing goes on meanwhile.
            _ = ShowWhenSampledAsync(source.FieldsAsync(context.Collection ?? string.Empty));
            return;
        }

        if (items.Count == 0)
        {
            return;
        }

        CloseCompletion();
        var completion = new CompletionWindow(SqlText.TextArea)
        {
            StartOffset = start,
            EndOffset = caret,
            CloseWhenCaretAtBeginning = start < caret,
        };
        // Many collections stay quick: the list box only builds the rows in view.
        foreach (var item in items)
        {
            completion.CompletionList.CompletionData.Add(item);
        }

        // The window's logical parent is the top level, not this view, so it doesn't see the
        // AvaloniaEdit theme the view includes. It gets the theme itself, one window at a time.
        var styles = _completionStyles ??= new StyleInclude(new Uri("avares://PlainBytes.LiteDB.Studio/"))
        {
            Source = new Uri("avares://AvaloniaEdit/Themes/Fluent/AvaloniaEdit.xaml"),
        };
        completion.Styles.Add(styles);
        // Without attaching the list again it is styled only on a later dispatcher pass, and until
        // then it has no list box, so CompletionList.SelectItem below throws a null reference.
        // Drop this once AvaloniaEdit or Avalonia styles a popup's content when its styles change.
        var list = completion.CompletionList;
        completion.Child = null;
        completion.Child = list;
        completion.Closed += (_, _) =>
        {
            completion.Styles.Remove(styles);
            if (_completion == completion)
            {
                _completion = null;
            }
        };
        _completion = completion;
        completion.Show();
        // The list builds its list box, which the selection below needs, from its template.
        completion.CompletionList.ApplyTemplate();
        if (prefix.Length > 0)
        {
            completion.CompletionList.SelectItem(prefix);
        }
        else
        {
            completion.CompletionList.SelectedItem = items[0];
        }
    }

    /// <summary>
    /// Opens the field completion once the sample is there, if the caret still ends a field path
    /// and no window opened meanwhile.
    /// </summary>
    private async Task ShowWhenSampledAsync(Task<SqlFieldSample> sample)
    {
        try
        {
            await sample;
        }
        catch (Exception)
        {
            // Completion only helps typing: a sample that fails opens nothing.
            return;
        }

        if (_attached && _completion is null && SqlText.TextArea.IsKeyboardFocusWithin)
        {
            ShowCompletion(SqlCompletionPlace.Fields);
        }
    }

    private void CloseCompletion()
    {
        if (_completion is { } completion)
        {
            _completion = null;
            completion.Close();
        }
    }

    /// <summary>Replaces the whole document in one change, which one undo takes back, and leaves the caret at its end.</summary>
    public void ReplaceAll(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        CloseCompletion();
        var document = SqlText.Document;
        SqlText.TextArea.ClearSelection();
        document.Replace(0, document.TextLength, text);
        SqlText.CaretOffset = document.TextLength;
        SqlText.TextArea.Focus();
    }

    /// <summary>Puts the text at the caret in one change, which one undo takes back.</summary>
    public void InsertAtCaret(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        CloseCompletion();
        SqlText.TextArea.ClearSelection();
        SqlText.Document.Insert(SqlText.CaretOffset, text);
        SqlText.TextArea.Focus();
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
