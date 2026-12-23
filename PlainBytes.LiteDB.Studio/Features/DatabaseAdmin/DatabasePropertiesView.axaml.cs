using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Threading;

namespace PlainBytes.LiteDB.Studio.Features.DatabaseAdmin;

/// <summary>
/// The properties tab of a database. Shown for a <see cref="DatabasePropertiesViewModel"/> by the
/// view locator. An error shows at its field, so the view scrolls to that field.
/// </summary>
public partial class DatabasePropertiesView : UserControl
{
    private DatabasePropertiesViewModel? _viewModel;

    public DatabasePropertiesView() => InitializeComponent();

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);

        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged -= OnViewModelChanged;
        }

        _viewModel = DataContext as DatabasePropertiesViewModel;
        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged += OnViewModelChanged;
        }
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        var (error, text) = e.PropertyName switch
        {
            nameof(DatabasePropertiesViewModel.UserVersionError) => (_viewModel!.UserVersionError, UserVersionErrorText),
            nameof(DatabasePropertiesViewModel.TimeoutError) => (_viewModel!.TimeoutError, TimeoutErrorText),
            nameof(DatabasePropertiesViewModel.LimitSizeError) => (_viewModel!.LimitSizeError, LimitSizeErrorText),
            nameof(DatabasePropertiesViewModel.CheckpointError) => (_viewModel!.CheckpointError, CheckpointErrorText),
            _ => (null, null),
        };

        if (error is not null)
        {
            // The whole field, once the error has its place in it.
            Dispatcher.UIThread.Post(() => ((Control)text!.Parent!).BringIntoView(), DispatcherPriority.Background);
        }
    }
}
