using Avalonia.Controls;

namespace PlainBytes.LiteDB.Studio.Features.DatabaseAdmin;

/// <summary>The rebuild dialog. Its <see cref="RebuildViewModel"/> decides when it closes.</summary>
public partial class RebuildDialog : Window
{
    private RebuildViewModel? _viewModel;

    public RebuildDialog()
    {
        InitializeComponent();
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);

        if (_viewModel is not null)
        {
            _viewModel.CloseRequested -= OnCloseRequested;
        }

        _viewModel = DataContext as RebuildViewModel;
        if (_viewModel is not null)
        {
            _viewModel.CloseRequested += OnCloseRequested;
        }
    }

    /// <summary>
    /// Stays open while the rebuild runs: the database is closed meanwhile, and the modal dialog
    /// keeps the main window from opening its file before the rebuild opens it again.
    /// </summary>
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
