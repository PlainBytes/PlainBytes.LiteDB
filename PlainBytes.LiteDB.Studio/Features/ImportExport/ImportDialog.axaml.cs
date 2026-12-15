using Avalonia.Controls;

namespace PlainBytes.LiteDB.Studio.Features.ImportExport;

/// <summary>The import dialog. Its <see cref="ImportViewModel"/> decides when it closes.</summary>
public partial class ImportDialog : Window
{
    private ImportViewModel? _viewModel;

    public ImportDialog()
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

        _viewModel = DataContext as ImportViewModel;
        if (_viewModel is not null)
        {
            _viewModel.CloseRequested += OnCloseRequested;
        }
    }

    /// <summary>Stays open while the preview or the import runs, so its result and errors have somewhere to show.</summary>
    protected override void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);

        if (_viewModel is { IsBusy: true })
        {
            e.Cancel = true;
            _viewModel.RefuseClose();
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
