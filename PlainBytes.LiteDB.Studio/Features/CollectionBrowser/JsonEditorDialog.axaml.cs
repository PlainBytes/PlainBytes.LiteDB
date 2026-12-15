using Avalonia.Controls;

namespace PlainBytes.LiteDB.Studio.Features.CollectionBrowser;

/// <summary>The JSON editor for one document. Its <see cref="JsonEditorViewModel"/> decides when it closes.</summary>
public partial class JsonEditorDialog : Window
{
    private JsonEditorViewModel? _viewModel;

    public JsonEditorDialog()
    {
        InitializeComponent();
        Opened += (_, _) => JsonBox.Focus();
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);

        if (_viewModel is not null)
        {
            _viewModel.CloseRequested -= OnCloseRequested;
        }

        _viewModel = DataContext as JsonEditorViewModel;
        if (_viewModel is not null)
        {
            _viewModel.CloseRequested += OnCloseRequested;
        }
    }

    /// <summary>Stays open while the document saves, so the save can't finish behind a closed dialog.</summary>
    protected override void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);

        if (_viewModel is { IsBusy: true })
        {
            e.Cancel = true;
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        if (_viewModel is not null)
        {
            _viewModel.CloseRequested -= OnCloseRequested;
        }

        base.OnClosed(e);
    }

    private void OnCloseRequested(object? sender, EventArgs e) => Close();
}
