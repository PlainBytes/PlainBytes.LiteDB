using Avalonia.Controls;

namespace PlainBytes.LiteDB.Studio.Features.CollectionBrowser;

/// <summary>The dialog that asks for a collection name. Its <see cref="NameDialogViewModel"/> decides when it closes.</summary>
public partial class NameDialog : Window
{
    private NameDialogViewModel? _viewModel;

    public NameDialog()
    {
        InitializeComponent();
        Opened += (_, _) =>
        {
            NameBox.Focus();
            NameBox.SelectAll();
        };
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);

        if (_viewModel is not null)
        {
            _viewModel.CloseRequested -= OnCloseRequested;
        }

        _viewModel = DataContext as NameDialogViewModel;
        if (_viewModel is not null)
        {
            _viewModel.CloseRequested += OnCloseRequested;
        }
    }

    /// <summary>Stays open while the change saves, so the save can't finish behind a closed dialog.</summary>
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
