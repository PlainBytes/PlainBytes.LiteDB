using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using AvaloniaEdit;
using AvaloniaEdit.Editing;

namespace PlainBytes.LiteDB.Studio.Features.SqlEditor;

/// <summary>
/// The SQL editor: an AvaloniaEdit text editor with LiteDB SQL highlighting, its text kept two-way
/// in step with <see cref="SqlEditorViewModel.Text"/>.
/// </summary>
public partial class SqlEditorView : UserControl
{
    private SqlEditorViewModel? _viewModel;
    private bool _syncing;
    private bool _attached;
    private bool _subscribed;

    public SqlEditorView()
    {
        InitializeComponent();
        SqlText.SyntaxHighlighting = SqlHighlighting.Instance;
        SqlText.TextChanged += OnEditorTextChanged;
    }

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
}
