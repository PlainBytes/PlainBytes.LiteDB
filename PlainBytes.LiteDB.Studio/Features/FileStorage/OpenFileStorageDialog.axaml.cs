using Avalonia.Controls;

namespace PlainBytes.LiteDB.Studio.Features.FileStorage;

/// <summary>The open file storage dialog. Its <see cref="OpenFileStorageViewModel"/> decides when it closes.</summary>
public partial class OpenFileStorageDialog : Window
{
    private OpenFileStorageViewModel? _viewModel;

    public OpenFileStorageDialog()
    {
        InitializeComponent();
        // Not in the list, which fills only once the storages are read.
        Opened += (_, _) => PrefixBox.Focus();
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);

        if (_viewModel is not null)
        {
            _viewModel.CloseRequested -= OnCloseRequested;
        }

        _viewModel = DataContext as OpenFileStorageViewModel;
        if (_viewModel is not null)
        {
            _viewModel.CloseRequested += OnCloseRequested;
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
