using Avalonia.Controls;

namespace PlainBytes.LiteDB.Studio.Features.FileStorage;

/// <summary>The edit metadata dialog. Its <see cref="MetadataEditorViewModel"/> decides when it closes.</summary>
public partial class MetadataEditorDialog : Window
{
    private MetadataEditorViewModel? _viewModel;

    public MetadataEditorDialog() => InitializeComponent();

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);

        if (_viewModel is not null)
        {
            _viewModel.CloseRequested -= OnCloseRequested;
        }

        _viewModel = DataContext as MetadataEditorViewModel;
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
