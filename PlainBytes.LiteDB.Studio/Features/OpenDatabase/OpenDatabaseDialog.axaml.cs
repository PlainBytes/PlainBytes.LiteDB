using Avalonia.Controls;

namespace PlainBytes.LiteDB.Studio.Features.OpenDatabase;

/// <summary>The open and new database dialog. Its <see cref="OpenDatabaseViewModel"/> decides when it closes.</summary>
public partial class OpenDatabaseDialog : Window
{
    private OpenDatabaseViewModel? _viewModel;

    public OpenDatabaseDialog()
    {
        InitializeComponent();
        // Not on the switch above it, which the menu item has set already.
        Opened += (_, _) => FilenameBox.Focus();
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);

        if (_viewModel is not null)
        {
            _viewModel.CloseRequested -= OnCloseRequested;
        }

        _viewModel = DataContext as OpenDatabaseViewModel;
        if (_viewModel is not null)
        {
            _viewModel.FilePicker ??= new StorageFilePicker(this);
            _viewModel.CloseRequested += OnCloseRequested;
        }
    }

    /// <summary>Stays open while a database is opening, so the open can't finish behind a closed dialog.</summary>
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
            _viewModel.ClearSecrets();
        }

        base.OnClosed(e);
    }

    private void OnCloseRequested(object? sender, EventArgs e) => Close();
}
