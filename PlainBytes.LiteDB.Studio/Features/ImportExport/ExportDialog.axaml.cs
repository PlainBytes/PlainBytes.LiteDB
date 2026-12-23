using Avalonia.Controls;
using Avalonia.Input;

namespace PlainBytes.LiteDB.Studio.Features.ImportExport;

/// <summary>The export dialog. Its <see cref="ExportViewModel"/> decides when it closes.</summary>
public partial class ExportDialog : Window
{
    private ExportViewModel? _viewModel;

    public ExportDialog()
    {
        InitializeComponent();
    }

    /// <summary>
    /// Starts at the format for a query too. The theme focuses the first field, which is the
    /// query's text, where Enter makes a new line instead of exporting.
    /// </summary>
    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        if (SqlBox.IsFocused)
        {
            // With a focus ring if the theme chose to show one.
            var method = SqlBox.Classes.Contains(":focus-visible") ? NavigationMethod.Tab : NavigationMethod.Unspecified;
            (JsonRadio.IsChecked == true ? JsonRadio : CsvRadio).Focus(method);
        }
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);

        if (_viewModel is not null)
        {
            _viewModel.CloseRequested -= OnCloseRequested;
        }

        _viewModel = DataContext as ExportViewModel;
        if (_viewModel is not null)
        {
            _viewModel.CloseRequested += OnCloseRequested;
        }
    }

    /// <summary>Stays open while the export runs, so its result and errors have somewhere to show.</summary>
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
