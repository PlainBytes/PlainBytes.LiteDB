using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AwesomeAssertions;
using CommunityToolkit.Mvvm.Input;
using PlainBytes.LiteDB.Studio.Features;
using PlainBytes.LiteDB.Studio.Features.ImportExport;
using PlainBytes.LiteDB.Studio.Services;
using PlainBytes.LiteDB.Studio.Shell;
using PlainBytes.LiteDB.Studio.Tests.Services;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Features.ImportExport;

/// <summary>The export collection item and the export dialog in a headless window, over a real temporary database.</summary>
public sealed class ExportDialogTests : IAsyncLifetime
{
    private readonly TempFolder _folder = new();
    private readonly ExportViewModelTests.FakePicker _picker = new();
    private readonly FakeDialogs _dialogs = new();
    private DatabaseService _database = null!;

    public async ValueTask InitializeAsync()
    {
        _database = new DatabaseService(new ConnectionOptions(_folder.CreateDatabase("data.db", null, "orders")));
        await _database.OpenAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await _database.DisposeAsync();
        _folder.Dispose();
    }

    [AvaloniaFact]
    public async Task Export_collection_is_on_collections_and_system_collections_that_read_without_a_parameter()
    {
        var shell = new MainWindowViewModel([new ImportExportFeature(_dialogs, _picker)]);
        await using var closed = new DatabaseService(new ConnectionOptions(_folder.File("closed.db")));

        Headers(shell, new SidebarNode(SidebarNodeKind.Collection, _database, "orders")).Should().Contain(ImportExportFeature.ExportCollectionHeader);
        Headers(shell, new SidebarNode(SidebarNodeKind.SystemCollection, _database, "$cols")).Should().Contain(ImportExportFeature.ExportCollectionHeader);
        Headers(shell, new SidebarNode(SidebarNodeKind.SystemCollection, _database, "$file")).Should().NotContain(ImportExportFeature.ExportCollectionHeader);
        Headers(shell, new SidebarNode(SidebarNodeKind.SystemCollection, _database, "$query")).Should().NotContain(ImportExportFeature.ExportCollectionHeader);
        Headers(shell, new SidebarNode(SidebarNodeKind.Database, _database)).Should().NotContain(ImportExportFeature.ExportCollectionHeader);
        shell.Registry.SidebarContexts.Should().HaveCount(2).And.OnlyContain(item => !item.IsDefault);

        Item(shell, new SidebarNode(SidebarNodeKind.Collection, _database, "orders")).Command!.CanExecute(null).Should().BeTrue();
        Item(shell, new SidebarNode(SidebarNodeKind.Collection, closed, "orders")).Command!.CanExecute(null).Should().BeFalse();
    }

    [AvaloniaFact]
    public async Task Export_collection_opens_the_dialog_for_that_collection()
    {
        var shell = new MainWindowViewModel([new ImportExportFeature(_dialogs, _picker)]);

        await Item(shell, new SidebarNode(SidebarNodeKind.SystemCollection, _database, "$cols"))
            .Command.Should().BeAssignableTo<IAsyncRelayCommand>().Subject.ExecuteAsync(null);

        var shown = _dialogs.Shown.Should().ContainSingle().Subject;
        shown.Title.Should().Be("Export $cols");
        shown.SourceName.Should().Be("$cols");
    }

    [AvaloniaFact]
    public void The_dialog_shows_the_json_choices_and_no_csv_limits()
    {
        var (dialog, _) = Show();
        try
        {
            dialog.Title.Should().Be("Export orders");
            Find<RadioButton>(dialog, "JsonRadio").IsChecked.Should().BeTrue();
            Find<RadioButton>(dialog, "CsvRadio").IsChecked.Should().BeFalse();
            Find<TextBlock>(dialog, "FileText").Text.Should().Be("No file chosen");
            ToolTip.GetTip(Find<TextBlock>(dialog, "FileText")).Should().BeNull("there is no path to show yet");
            Find<Button>(dialog, "BrowseButton").Content.Should().Be("Choose file…");
            Find<ComboBox>(dialog, "EncodingBox").SelectedItem.Should().Be("utf-8");
            Find<CheckBox>(dialog, "PrettyCheck").IsEffectivelyVisible.Should().BeTrue();
            Find<StackPanel>(dialog, "CsvFields").IsVisible.Should().BeFalse();
            Find<TextBlock>(dialog, "CsvLimitsText").IsVisible.Should().BeFalse();
            Find<Button>(dialog, "ExportButton").Content.Should().Be("Export");
            Find<Button>(dialog, "ExportButton").Classes.Should().Contain("primary");
            Find<Button>(dialog, "CancelButton").Content.Should().Be("Cancel");
            Find<TextBlock>(dialog, "ErrorText").IsVisible.Should().BeFalse();
            Find<TextBlock>(dialog, "ProgressText").IsVisible.Should().BeFalse();
            dialog.GetVisualDescendants().OfType<Border>().Should().Contain(border => border.Classes.Contains("dialog"));
        }
        finally
        {
            dialog.Close();
        }
    }

    [AvaloniaFact]
    public void Choosing_csv_shows_its_delimiter_header_and_limits_in_one_line()
    {
        var (dialog, viewModel) = Show();
        try
        {
            Find<RadioButton>(dialog, "CsvRadio").IsChecked = true;
            Dispatcher.UIThread.RunJobs();

            viewModel.Format.Should().Be(TransferFormat.Csv);
            Find<StackPanel>(dialog, "JsonFields").IsVisible.Should().BeFalse();
            Find<StackPanel>(dialog, "CsvFields").IsEffectivelyVisible.Should().BeTrue();
            Find<ComboBox>(dialog, "DelimiterBox").SelectedItem.Should().Be(ExportViewModel.Delimiters[0]);
            Find<CheckBox>(dialog, "HeaderCheck").IsChecked.Should().BeTrue();
            Find<TextBlock>(dialog, "HeaderHint").IsEffectivelyVisible.Should().BeTrue();
            Find<TextBlock>(dialog, "HeaderHint").Text.Should().Be("A file without them imports its first row as field names.");
            var limits = Find<TextBlock>(dialog, "CsvLimitsText");
            limits.IsEffectivelyVisible.Should().BeTrue();
            limits.Text.Should().Be(ExportViewModel.CsvLimitsText);
            limits.Text.Should().Contain("nested values, arrays and missing fields become null").And.Contain("reads back as text");

            Find<ComboBox>(dialog, "DelimiterBox").SelectedItem = ExportViewModel.Delimiters[2];
            Find<CheckBox>(dialog, "HeaderCheck").IsChecked = false;
            Dispatcher.UIThread.RunJobs();

            viewModel.BuildOptions().Should().Be(new TransferOptions(TransferFormat.Csv) { Delimiter = '\t', Header = false });
        }
        finally
        {
            dialog.Close();
        }
    }

    [AvaloniaFact]
    public async Task Choose_file_uses_the_picker_and_shows_the_name_with_the_path_on_hover()
    {
        _picker.Answer = _folder.File("orders.json");
        var (dialog, _) = Show();
        try
        {
            Find<Button>(dialog, "BrowseButton").Command!.Execute(null);
            await UiWait.UntilAsync(() => Find<TextBlock>(dialog, "FileText").Text == "orders.json");

            var text = Find<TextBlock>(dialog, "FileText");
            ToolTip.GetTip(text).Should().Be(_folder.File("orders.json"));
            text.TextTrimming.Should().Be(TextTrimming.CharacterEllipsis);

            _picker.Asked.Should().Equal(("orders.json", TransferFormat.Json));
        }
        finally
        {
            dialog.Close();
        }
    }

    [AvaloniaFact]
    public async Task An_error_shows_in_signal_fail_words()
    {
        var (dialog, viewModel) = Show();
        try
        {
            await viewModel.ExportCommand.ExecuteAsync(null);
            Dispatcher.UIThread.RunJobs();

            var error = Find<TextBlock>(dialog, "FilenameErrorText");
            error.IsEffectivelyVisible.Should().BeTrue();
            error.Text.Should().Be(ExportViewModel.NoFileMessage);
            error.Foreground.Should().BeAssignableTo<ISolidColorBrush>().Which.Color.Should().Be(((ISolidColorBrush)Resource("SignalFailBrush")!).Color);
            dialog.IsVisible.Should().BeTrue();
        }
        finally
        {
            dialog.Close();
        }
    }

    [AvaloniaFact]
    public async Task The_result_shows_in_words_and_cancel_becomes_close()
    {
        var (dialog, viewModel) = Show();
        var closed = false;
        dialog.Closed += (_, _) => closed = true;
        try
        {
            viewModel.Filename = _folder.File("orders.json");
            await viewModel.ExportCommand.ExecuteAsync(null);
            Dispatcher.UIThread.RunJobs();

            var result = Find<TextBlock>(dialog, "ResultText");
            result.IsEffectivelyVisible.Should().BeTrue();
            result.Text.Should().Be("Exported 1 document to orders.json.");
            result.Foreground.Should().BeAssignableTo<ISolidColorBrush>().Which.Color.Should().Be(((ISolidColorBrush)Resource("SignalOkBrush")!).Color);
            var close = Find<Button>(dialog, "CancelButton");
            close.Content.Should().Be("Close");

            close.Command!.Execute(null);
            Dispatcher.UIThread.RunJobs();
            closed.Should().BeTrue();
        }
        finally
        {
            dialog.Close();
        }
    }

    [AvaloniaFact]
    public async Task It_stays_open_and_disabled_while_the_export_runs()
    {
        await _database.CloseAsync();
        _database = new DatabaseService(new ConnectionOptions(_folder.File("data.db")) { Connection = ConnectionType.Shared });
        await _database.OpenAsync();
        using var gate = new ManualResetEventSlim();
        var blocker = _database.Worker.RunAsync(() => gate.Wait());
        var (dialog, viewModel) = Show();
        viewModel.Filename = _folder.File("orders.json");
        var export = viewModel.ExportCommand.ExecuteAsync(null);
        try
        {
            Dispatcher.UIThread.RunJobs();

            Find<TextBlock>(dialog, "ProgressText").IsEffectivelyVisible.Should().BeTrue();
            Find<TextBlock>(dialog, "ProgressText").Text.Should().Be("Exporting orders to orders.json…");
            Find<RadioButton>(dialog, "CsvRadio").IsEffectivelyEnabled.Should().BeFalse();
            Find<Button>(dialog, "ExportButton").IsEffectivelyEnabled.Should().BeFalse();
            Find<Button>(dialog, "CancelButton").IsEffectivelyEnabled.Should().BeFalse();

            dialog.Close();
            Dispatcher.UIThread.RunJobs();
            dialog.IsVisible.Should().BeTrue();
            Find<TextBlock>(dialog, "ProgressText").Text.Should().Be("Exporting orders to orders.json… The export is still running.");

            gate.Set();
            await blocker;
            await export;
            Dispatcher.UIThread.RunJobs();
            Find<TextBlock>(dialog, "ResultText").Text.Should().Be("Exported 1 document to orders.json.");
        }
        finally
        {
            gate.Set();
            await blocker;
            await export;
            dialog.Close();
        }
    }

    private static IEnumerable<string> Headers(MainWindowViewModel shell, SidebarNode node) =>
        shell.GetSidebarContext(node).Select(item => item.Header);

    private static MenuItemViewModel Item(MainWindowViewModel shell, SidebarNode node) =>
        shell.GetSidebarContext(node).Single(item => item.Header == ImportExportFeature.ExportCollectionHeader);

    private (ExportDialog Dialog, ExportViewModel ViewModel) Show()
    {
        var viewModel = new ExportViewModel(_database, ExportSource.FromCollection("orders"), "orders", _picker, _dialogs.ConfirmAsync);
        var dialog = new ExportDialog { RequestedThemeVariant = ThemeVariant.Light, DataContext = viewModel };
        dialog.Show();
        Dispatcher.UIThread.RunJobs();
        return (dialog, viewModel);
    }

    private static T Find<T>(Window window, string name)
        where T : Control =>
        window.GetVisualDescendants().OfType<T>().Single(control => control.Name == name);

    private static object? Resource(string key)
    {
        Application.Current!.TryGetResource(key, ThemeVariant.Light, out var value).Should().BeTrue(key);
        return value;
    }

    /// <summary>Records each export dialog instead of showing it.</summary>
    private sealed class FakeDialogs : IImportExportDialogs
    {
        public List<ExportViewModel> Shown { get; } = [];

        public Task ExportAsync(ExportViewModel dialog)
        {
            Shown.Add(dialog);
            return Task.CompletedTask;
        }

        public Task<bool> ConfirmAsync(ConfirmRequest request) => Task.FromResult(false);

        public Task ImportAsync(ImportViewModel dialog) => Task.CompletedTask;
    }
}
