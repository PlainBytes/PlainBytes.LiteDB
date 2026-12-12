using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Controls.Documents;

namespace PlainBytes.LiteDB.Studio.Features.FileStorage;

public partial class FileStorageView : UserControl
{
    private FileStorageViewModel? _viewModel;

    public FileStorageView()
    {
        InitializeComponent();
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);

        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged -= OnViewModelChanged;
        }

        _viewModel = DataContext as FileStorageViewModel;
        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged += OnViewModelChanged;
        }

        ShowProgress();
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(FileStorageViewModel.Progress))
        {
            ShowProgress();
        }
    }

    /// <summary>Shows the progress as runs, the numbers in mono through the <c>Run.mono</c> style.</summary>
    private void ShowProgress()
    {
        var inlines = ProgressText.Inlines ??= [];
        inlines.Clear();
        if (_viewModel?.Progress is not { } progress)
        {
            return;
        }

        foreach (var part in progress.Parts)
        {
            var run = new Run(part.Text);
            if (part.IsNumber)
            {
                run.Classes.Add("mono");
            }

            inlines.Add(run);
        }
    }
}
