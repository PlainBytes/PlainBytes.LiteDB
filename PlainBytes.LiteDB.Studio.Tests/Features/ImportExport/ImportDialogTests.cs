using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AwesomeAssertions;
using CommunityToolkit.Mvvm.Input;
using PlainBytes.LiteDB.Studio.Controls.DocumentResults;
using PlainBytes.LiteDB.Studio.Features;
using PlainBytes.LiteDB.Studio.Features.ImportExport;
using PlainBytes.LiteDB.Studio.Features.Workspace;
using PlainBytes.LiteDB.Studio.Services;
using PlainBytes.LiteDB.Studio.Shell;
using PlainBytes.LiteDB.Studio.Tests.Services;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Features.ImportExport;

/// <summary>The import items and the import dialog in a headless window, over real temporary databases.</summary>
public sealed class ImportDialogTests : IAsyncLifetime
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
    public async Task Import_file_is_on_databases_and_collections_and_in_tools_and_off_when_read_only()
    {
        var shell = new MainWindowViewModel([new ImportExportFeature(_dialogs, _picker)]);
        var readOnlyFile = _folder.CreateDatabase("readonly.db", null, "items");
        await using var readOnly = new DatabaseService(new ConnectionOptions(readOnlyFile) { ReadOnly = true });
        await readOnly.OpenAsync();

        Headers(shell, new SidebarNode(SidebarNodeKind.Database, _database)).Should().Contain(ImportExportFeature.ImportHeader);
        Headers(shell, new SidebarNode(SidebarNodeKind.Collection, _database, "orders")).Should().Contain(ImportExportFeature.ImportHeader);
        Headers(shell, new SidebarNode(SidebarNodeKind.SystemCollection, _database, "$cols")).Should().NotContain(ImportExportFeature.ImportHeader);

        Item(shell, new SidebarNode(SidebarNodeKind.Database, _database)).Command!.CanExecute(null).Should().BeTrue();
        Item(shell, new SidebarNode(SidebarNodeKind.Database, readOnly)).Command!.CanExecute(null).Should().BeFalse();
        Item(shell, new SidebarNode(SidebarNodeKind.Collection, readOnly, "items")).Command!.CanExecute(null).Should().BeFalse();

        var tools = shell.Menus.Single(menu => menu.Header == ImportExportFeature.ToolsMenu).Items
            .Single(item => item.Header == ImportExportFeature.ImportHeader).Command!;
        shell.SelectedNode = null;
        tools.CanExecute(null).Should().BeFalse();
        shell.SelectedNode = new SidebarNode(SidebarNodeKind.Collection, readOnly, "items");
        tools.CanExecute(null).Should().BeFalse();
        shell.SelectedNode = new SidebarNode(SidebarNodeKind.SystemCollection, _database, "$cols");
        tools.CanExecute(null).Should().BeTrue();
    }

    [AvaloniaFact]
    public async Task On_a_collection_the_import_goes_into_it_and_elsewhere_into_a_new_one()
    {
        var shell = new MainWindowViewModel([new ImportExportFeature(_dialogs, _picker)]);

        await Run(Item(shell, new SidebarNode(SidebarNodeKind.Collection, _database, "orders")));
        await Run(Item(shell, new SidebarNode(SidebarNodeKind.Database, _database)));
        shell.SelectedNode = new SidebarNode(SidebarNodeKind.SystemCollection, _database, "$cols");
        await Run(shell.Menus.Single(menu => menu.Header == ImportExportFeature.ToolsMenu).Items.Single(item => item.Header == ImportExportFeature.ImportHeader));

        _dialogs.Shown.Should().HaveCount(3);
        _dialogs.Shown[0].IsExistingCollection.Should().BeTrue();
        _dialogs.Shown[0].ExistingCollection.Should().Be("orders");
        _dialogs.Shown[1].IsNewCollection.Should().BeTrue();
        _dialogs.Shown[2].IsNewCollection.Should().BeTrue();
    }

    [AvaloniaFact]
    public async Task The_sidebar_shows_the_new_collection_after_an_import()
    {
        var shell = new MainWindowViewModel([new WorkspaceFeature(), new ImportExportFeature(_dialogs, _picker)]);
        var file = _folder.CreateDatabase("shown.db", null, "orders");
        await shell.OpenAsync(new ConnectionOptions(file));
        try
        {
            var database = shell.Workspace.Databases[0];
            await Run(Item(shell, database.Node));
            var dialog = _dialogs.Shown.Single();
            var json = _folder.File("people.json");
            await File.WriteAllTextAsync(json, """[{"_id": 1, "name": "Ann"}]""", TestContext.Current.CancellationToken);
            dialog.Filename = json;

            await dialog.ImportCommand.ExecuteAsync(null);
            await UiWait.UntilAsync(() => database.Collections.Items.Any(item => item.Node?.Collection == "people"));

            dialog.ResultText.Should().Be("Imported 1 document into people.");
            database.Collections.Items.Select(item => item.Node?.Collection).Should().Contain(["orders", "people"]);
        }
        finally
        {
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task The_dialog_shows_the_file_format_and_target_choices()
    {
        var (dialog, _) = await ShowAsync();
        try
        {
            dialog.Title.Should().Be("Import file");
            Find<TextBlock>(dialog, "FileText").Text.Should().Be("No file chosen");
            ToolTip.GetTip(Find<TextBlock>(dialog, "FileText")).Should().BeNull("there is no path to show yet");
            Find<Button>(dialog, "BrowseButton").Content.Should().Be("Choose file…");
            Find<RadioButton>(dialog, "JsonRadio").IsChecked.Should().BeTrue();
            Find<TextBlock>(dialog, "CsvLimitsText").IsVisible.Should().BeFalse();
            Find<StackPanel>(dialog, "CsvFields").IsVisible.Should().BeFalse();
            Find<ComboBox>(dialog, "EncodingBox").SelectedItem.Should().Be("utf-8");
            Find<RadioButton>(dialog, "NewCollectionRadio").IsChecked.Should().BeTrue();
            Find<TextBox>(dialog, "NewCollectionBox").IsEffectivelyVisible.Should().BeTrue();
            Find<ComboBox>(dialog, "ExistingCollectionBox").IsEffectivelyVisible.Should().BeFalse();
            Find<ComboBox>(dialog, "ExistingCollectionBox").ItemsSource.Should().BeEquivalentTo(new[] { "orders" });
            Find<Button>(dialog, "PreviewButton").Content.Should().Be("Preview file");
            Find<Button>(dialog, "ImportButton").Content.Should().Be("Import");
            Find<Button>(dialog, "ImportButton").Classes.Should().Contain("primary");
            Find<Button>(dialog, "CancelButton").Content.Should().Be("Cancel");
            Find<Border>(dialog, "PreviewPanel").IsVisible.Should().BeFalse();
        }
        finally
        {
            dialog.Close();
        }
    }

    [AvaloniaFact]
    public async Task Csv_shows_its_limits_delimiter_and_header_override()
    {
        var (dialog, viewModel) = await ShowAsync();
        try
        {
            Find<RadioButton>(dialog, "CsvRadio").IsChecked = true;
            Dispatcher.UIThread.RunJobs();

            Find<TextBlock>(dialog, "CsvLimitsText").IsEffectivelyVisible.Should().BeTrue();
            Find<TextBlock>(dialog, "CsvLimitsText").Text.Should().Be(ExportViewModel.CsvLimitsText);
            Find<ComboBox>(dialog, "DelimiterBox").IsEffectivelyVisible.Should().BeTrue();
            Find<CheckBox>(dialog, "HeaderCheck").IsChecked.Should().BeTrue();
            Find<TextBox>(dialog, "FieldNamesBox").IsEffectivelyVisible.Should().BeFalse();

            Find<CheckBox>(dialog, "HeaderCheck").IsChecked = false;
            Dispatcher.UIThread.RunJobs();
            var names = Find<TextBox>(dialog, "FieldNamesBox");
            names.IsEffectivelyVisible.Should().BeTrue();
            Find<TextBlock>(dialog, "FieldNamesHint").IsEffectivelyVisible.Should().BeTrue();
            Find<TextBlock>(dialog, "FieldNamesHint").Text.Should().Be("The first line is then imported as a document. Extra columns are dropped.");
            names.Text = "a, b";
            Dispatcher.UIThread.RunJobs();

            viewModel.BuildOptions().Fields.Should().Equal("a", "b");

            Find<RadioButton>(dialog, "ExistingCollectionRadio").IsChecked = true;
            Dispatcher.UIThread.RunJobs();
            Find<ComboBox>(dialog, "ExistingCollectionBox").IsEffectivelyVisible.Should().BeTrue();
            Find<TextBox>(dialog, "NewCollectionBox").IsEffectivelyVisible.Should().BeFalse();
        }
        finally
        {
            dialog.Close();
        }
    }

    [AvaloniaFact]
    public async Task Preview_file_shows_the_documents_in_the_results_view()
    {
        var (dialog, viewModel) = await ShowAsync();
        try
        {
            var json = _folder.File("people.json");
            await File.WriteAllTextAsync(json, """[{"_id": 1, "name": "Ann"}, {"_id": 2, "name": "Bob"}]""", TestContext.Current.CancellationToken);
            viewModel.Filename = json;
            Dispatcher.UIThread.RunJobs();

            // The name shows, cut with an ellipsis if need be, and the full path on hover.
            var file = Find<TextBlock>(dialog, "FileText");
            file.Text.Should().Be("people.json");
            ToolTip.GetTip(file).Should().Be(json);
            file.TextTrimming.Should().Be(TextTrimming.CharacterEllipsis);

            Find<Button>(dialog, "PreviewButton").Command!.Execute(null);
            await UiWait.UntilAsync(() => viewModel.HasPreview);

            Find<Border>(dialog, "PreviewPanel").IsEffectivelyVisible.Should().BeTrue();
            var results = dialog.GetVisualDescendants().OfType<DocumentResultsView>().Single();
            results.DataContext.Should().BeSameAs(viewModel.Preview);
            results.GetVisualDescendants().OfType<TextBlock>().Should().Contain(text => text.Text == "2 documents in the file" && text.IsEffectivelyVisible);
            viewModel.Preview.Columns.Should().Contain(["_id", "name"]);
        }
        finally
        {
            dialog.Close();
        }
    }

    [AvaloniaFact]
    public async Task An_error_shows_in_signal_fail_words()
    {
        var (dialog, viewModel) = await ShowAsync();
        try
        {
            await viewModel.ImportCommand.ExecuteAsync(null);
            Dispatcher.UIThread.RunJobs();

            var error = Find<TextBlock>(dialog, "FilenameErrorText");
            error.IsEffectivelyVisible.Should().BeTrue();
            error.Text.Should().Be(ImportViewModel.NoFileMessage);
            error.Foreground.Should().BeAssignableTo<ISolidColorBrush>().Which.Color.Should().Be(((ISolidColorBrush)Resource("SignalFailBrush")!).Color);
        }
        finally
        {
            dialog.Close();
        }
    }

    [AvaloniaFact]
    public async Task It_stays_open_while_the_import_runs_and_says_why()
    {
        await _database.CloseAsync();
        _database = new DatabaseService(new ConnectionOptions(_folder.File("data.db")) { Connection = ConnectionType.Shared });
        await _database.OpenAsync();
        var (dialog, viewModel) = await ShowAsync();
        var json = _folder.File("people.json");
        await File.WriteAllTextAsync(json, """[{"_id": 1}]""", TestContext.Current.CancellationToken);
        viewModel.Filename = json;
        using var gate = new ManualResetEventSlim();
        var blocker = _database.Worker.RunAsync(() => gate.Wait());
        var import = viewModel.ImportCommand.ExecuteAsync(null);
        try
        {
            await UiWait.UntilAsync(() => viewModel.HasProgressText);
            Find<Button>(dialog, "ImportButton").IsEffectivelyEnabled.Should().BeFalse();
            Find<Button>(dialog, "CancelButton").IsEffectivelyEnabled.Should().BeFalse();
            Find<RadioButton>(dialog, "CsvRadio").IsEffectivelyEnabled.Should().BeFalse();

            dialog.Close();
            Dispatcher.UIThread.RunJobs();

            dialog.IsVisible.Should().BeTrue();
            Find<TextBlock>(dialog, "ProgressText").Text.Should().Be("Importing people.json into people… The import is still running.");
        }
        finally
        {
            gate.Set();
            await blocker;
            await import;
            Dispatcher.UIThread.RunJobs();
        }

        Find<TextBlock>(dialog, "ResultText").Text.Should().Be("Imported 1 document into people.");
        Find<Button>(dialog, "CancelButton").Content.Should().Be("Close");
        dialog.Close();
    }

    private static IEnumerable<string> Headers(MainWindowViewModel shell, SidebarNode node) =>
        shell.GetSidebarContext(node).Select(item => item.Header);

    private static MenuItemViewModel Item(MainWindowViewModel shell, SidebarNode node) =>
        shell.GetSidebarContext(node).Single(item => item.Header == ImportExportFeature.ImportHeader);

    private static Task Run(MenuItemViewModel item) =>
        item.Command.Should().BeAssignableTo<IAsyncRelayCommand>().Subject.ExecuteAsync(null);

    private async Task<(ImportDialog Dialog, ImportViewModel ViewModel)> ShowAsync()
    {
        var viewModel = new ImportViewModel(_database, _picker);
        var dialog = new ImportDialog { RequestedThemeVariant = ThemeVariant.Light, DataContext = viewModel };
        dialog.Show();
        await viewModel.LoadAsync();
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

    /// <summary>Records each dialog instead of showing it.</summary>
    private sealed class FakeDialogs : IImportExportDialogs
    {
        public List<ImportViewModel> Shown { get; } = [];

        public Task ExportAsync(ExportViewModel dialog) => Task.CompletedTask;

        public async Task ImportAsync(ImportViewModel dialog)
        {
            Shown.Add(dialog);
            await dialog.LoadAsync();
        }

        public Task<bool> ConfirmAsync(ConfirmRequest request) => Task.FromResult(false);
    }
}
