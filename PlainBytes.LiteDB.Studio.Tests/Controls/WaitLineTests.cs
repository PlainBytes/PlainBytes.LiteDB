using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AwesomeAssertions;
using PlainBytes.LiteDB.Studio.Controls;
using PlainBytes.LiteDB.Studio.Controls.DocumentResults;
using PlainBytes.LiteDB.Studio.Features;
using PlainBytes.LiteDB.Studio.Features.CollectionBrowser;
using PlainBytes.LiteDB.Studio.Features.DatabaseAdmin;
using PlainBytes.LiteDB.Studio.Features.FileStorage;
using PlainBytes.LiteDB.Studio.Features.ImportExport;
using PlainBytes.LiteDB.Studio.Features.SqlEditor;
using PlainBytes.LiteDB.Studio.Features.SystemCollections;
using PlainBytes.LiteDB.Studio.Services;
using PlainBytes.LiteDB.Studio.Tests.Features.CollectionBrowser;
using PlainBytes.LiteDB.Studio.Tests.Features.ImportExport;
using PlainBytes.LiteDB.Studio.Tests.Services;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Controls;

/// <summary>The waits of the Studio's views: a spinner beside the words, only while they wait, and no empty state meanwhile.</summary>
public sealed class WaitLineTests : IDisposable
{
    private readonly TempFolder _folder = new();
    private DatabaseService? _service;

    public void Dispose() => _folder.Dispose();

    [AvaloniaFact]
    public async Task The_spinner_follows_the_words_after_its_delay_and_goes_with_the_wait()
    {
        var words = new TextBlock { Text = "Reading" };
        var line = new WaitLine { IsWaiting = false, Children = { words } };
        var window = Show(line);
        try
        {
            var clock = Stopwatch.StartNew();
            line.IsWaiting = true;
            Dispatcher.UIThread.RunJobs();
            words.IsEffectivelyVisible.Should().BeTrue();
            Waits.Spinners(window).Should().BeEmpty("a short wait doesn't flash");

            await Waits.SpinnerAsync(window, "Reading");
            clock.Elapsed.Should().BeGreaterThan(WaitLine.SpinnerDelay - TimeSpan.FromMilliseconds(20));

            line.IsWaiting = false;
            Waits.Spinners(window).Should().BeEmpty();
            words.IsEffectivelyVisible.Should().BeTrue();

            // A wait that ended before its delay leaves no spinner behind.
            line.IsWaiting = true;
            line.IsVisible = false;
            line.IsWaiting = false;
            line.IsVisible = true;
            await Task.Delay(WaitLine.SpinnerDelay * 1.5, TestContext.Current.CancellationToken);
            Dispatcher.UIThread.RunJobs();
            Waits.Spinners(window).Should().BeEmpty();
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaTheory]
    [InlineData("files", FilesText)]
    [InlineData("storages", StoragesText)]
    [InlineData("rebuild-read", RebuildViewModel.LoadingText)]
    [InlineData("properties", DatabasePropertiesViewModel.LoadingText)]
    [InlineData("system", SystemCollectionViewModel.LoadingText)]
    [InlineData("export", "Exporting orders to orders.json…")]
    [InlineData("import", "Importing orders.json into orders2…")]
    [InlineData("import-preview", "Reading the first 100 documents of orders.json…")]
    [InlineData("sql", "Running statement 1 of 1")]
    public async Task Each_wait_shows_one_spinner_beside_its_words(string wait, string words)
    {
        await using var service = await ServiceAsync();
        var (window, start) = Open(wait);
        using var gate = new ManualResetEventSlim();
        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            Waits.Spinners(window).Should().BeEmpty();

            var blocker = service.Worker.RunAsync(() => gate.Wait());
            var running = start();
            await Waits.SpinnerAsync(window, words);
            Waits.EmptyTitles(window).Should().BeEmpty();
            Save(window, wait);

            gate.Set();
            await blocker;
            await running;
            Dispatcher.UIThread.RunJobs();
            Waits.Spinners(window).Should().BeEmpty();
        }
        finally
        {
            gate.Set();
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task The_rebuild_shows_a_spinner_beside_its_words()
    {
        await using var service = await ServiceAsync();
        var running = new TaskCompletionSource<RebuildResult>();
        var viewModel = new RebuildViewModel(service, _ => running.Task);
        var dialog = new RebuildDialog { DataContext = viewModel, RequestedThemeVariant = ThemeVariant.Light };
        dialog.Show();
        try
        {
            var rebuild = viewModel.RebuildCommand.ExecuteAsync(null);
            await Waits.SpinnerAsync(dialog, RebuildViewModel.BusyText);
            Save(dialog, "rebuild");

            running.SetResult(new RebuildResult(RebuildOutcome.Rebuilt));
            await rebuild;
            Dispatcher.UIThread.RunJobs();
            Waits.Spinners(dialog).Should().BeEmpty();
        }
        finally
        {
            running.TrySetResult(new RebuildResult(RebuildOutcome.Rebuilt));
            dialog.Close();
        }
    }

    [AvaloniaFact]
    public async Task The_preview_shows_a_spinner_while_it_reads_and_then_no_empty_state_but_the_text()
    {
        await using var service = await ServiceAsync();
        var store = new FileStorageStore(service, FileStorageName.Default);
        foreach (var name in new[] { "notes.txt", "report.pdf" })
        {
            await store.UploadAsync(name, name, new MemoryStream("Milk"u8.ToArray()), stop: TestContext.Current.CancellationToken);
        }

        var files = await store.ListAsync();
        var read = new TaskCompletionSource<byte[]>();
        using var preview = new FilePreviewViewModel((_, _) => read.Task);
        var window = Show(new FilePreviewView { DataContext = preview });
        try
        {
            Waits.EmptyTitles(window).Should().Equal(FilePreviewViewModel.NoSelectionText);

            var showing = preview.ShowAsync(files[0]);
            await Waits.SpinnerAsync(window, FilePreviewViewModel.LoadingText);
            Waits.EmptyTitles(window).Should().BeEmpty();

            read.SetResult("Milk"u8.ToArray());
            await showing;
            Dispatcher.UIThread.RunJobs();
            preview.IsText.Should().BeTrue();
            Waits.Spinners(window).Should().BeEmpty();
            Waits.EmptyTitles(window).Should().BeEmpty();

            await preview.ShowAsync(files[1]);
            Dispatcher.UIThread.RunJobs();
            Waits.EmptyTitles(window).Should().Equal("No preview for application/pdf");
            preview.Hint.Should().Be(FilePreviewViewModel.NoPreviewHint);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task An_empty_collection_says_so_once_it_is_read_and_not_during_a_read_or_after_a_failure()
    {
        await using var service = await ServiceAsync();
        await service.Worker.RunAsync(database => database.GetCollection("orders").DeleteAll());
        var browser = new CollectionBrowserViewModel(new SidebarNode(SidebarNodeKind.Collection, service, "orders"));
        var window = Show(new CollectionBrowserView { DataContext = browser });
        using var gate = new ManualResetEventSlim();
        try
        {
            Waits.EmptyTitles(window).Should().BeEmpty("nothing is read yet");
            browser.FilterText = "$.a = ";
            await browser.LoadAsync();
            Dispatcher.UIThread.RunJobs();
            browser.HasError.Should().BeTrue();
            Waits.EmptyTitles(window).Should().BeEmpty("the read failed");

            browser.FilterText = null;
            _ = service.Worker.RunAsync(() => gate.Wait());
            var load = browser.LoadAsync();
            Dispatcher.UIThread.RunJobs();
            Waits.EmptyTitles(window).Should().BeEmpty("it is still read");

            gate.Set();
            await load;
            Dispatcher.UIThread.RunJobs();
            Waits.EmptyTitles(window).Should().Equal("No documents");
            browser.Results.EmptyText.Should().StartWith("Insert a document");

            gate.Reset();
            _ = service.Worker.RunAsync(() => gate.Wait());
            load = browser.LoadAsync();
            Dispatcher.UIThread.RunJobs();
            Waits.EmptyTitles(window).Should().BeEmpty("it is read again");
            gate.Set();
            await load;

            browser.FilterText = "$.a = 1";
            await browser.LoadAsync();
            browser.Results.EmptyText.Should().Be("Nothing matches the filter. Change it or clear it.");
            browser.Results.Insert(0, new BsonDocument { ["_id"] = 1 });
            Dispatcher.UIThread.RunJobs();
            Waits.EmptyTitles(window).Should().BeEmpty();
        }
        finally
        {
            gate.Set();
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task The_index_list_is_only_empty_once_it_is_read()
    {
        await using var service = await ServiceAsync();
        var indexes = new IndexListViewModel(service, "gone");
        var window = Show(new IndexListView { DataContext = indexes });
        try
        {
            Waits.EmptyTitles(window).Should().BeEmpty();
            await indexes.LoadAsync();
            Dispatcher.UIThread.RunJobs();
            Waits.EmptyTitles(window).Should().Equal("No indexes");

            indexes.Repoint("orders");
            await indexes.LoadAsync();
            Dispatcher.UIThread.RunJobs();
            Waits.EmptyTitles(window).Should().BeEmpty();
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task The_sql_results_and_history_are_empty_until_a_run()
    {
        await using var service = await ServiceAsync();
        await using var query = new SqlEditorViewModel(service, 1, "SELECT 1;", history: new QueryHistoryStore(_folder.File("history.json")));
        query.History.IsOpen = true;
        var window = Show(new SqlEditorView { DataContext = query });
        try
        {
            new QueryHistoryViewModel(new QueryHistoryStore(_folder.File("other.json")), "data.db", _ => Task.CompletedTask, _ => { })
                .IsEmpty.Should().BeFalse("that history is not read yet");
            await query.History.LoadAsync();
            Dispatcher.UIThread.RunJobs();
            Waits.EmptyTitles(window).Should().BeEquivalentTo("No history", "No results");

            await query.RunAsync();
            await query.History.Pending;
            Dispatcher.UIThread.RunJobs();
            Waits.EmptyTitles(window).Should().BeEmpty();
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task The_words_keep_their_place_when_the_spinner_shows()
    {
        var words = new TextBlock { Text = "Reading the first 100 documents of orders.json", TextWrapping = TextWrapping.Wrap };
        var line = new WaitLine { IsWaiting = false, Children = { words } };
        var window = new Window { Content = new StackPanel { Children = { line } }, Width = 330, Height = 300 };
        window.Show();
        try
        {
            Dispatcher.UIThread.RunJobs();
            words.Bounds.X.Should().Be(0, "text that is no wait needs no room for a spinner");

            line.IsWaiting = true;
            Dispatcher.UIThread.RunJobs();
            var (place, height) = (words.Bounds, line.Bounds.Height);
            place.X.Should().BeGreaterThan(0);
            Waits.Spinners(window).Should().BeEmpty();

            await Waits.SpinnerAsync(window, words.Text!);
            Dispatcher.UIThread.RunJobs();
            words.Bounds.Should().Be(place);
            line.Bounds.Height.Should().Be(height);

            line.IsWaiting = false;
            Dispatcher.UIThread.RunJobs();
            words.Bounds.X.Should().Be(0);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task A_failed_read_of_an_empty_result_shows_only_its_error()
    {
        await using var service = await ServiceAsync();
        var browser = new CollectionBrowserViewModel(new SidebarNode(SidebarNodeKind.Collection, service, "orders"));
        var window = Show(new CollectionBrowserView { DataContext = browser });
        try
        {
            browser.FilterText = "$._id = 0";
            await browser.LoadAsync();
            Dispatcher.UIThread.RunJobs();
            Waits.EmptyTitles(window).Should().Equal("No documents");

            browser.FilterText = "$.a = ";
            await browser.LoadAsync();
            Dispatcher.UIThread.RunJobs();
            browser.HasError.Should().BeTrue();
            Waits.EmptyTitles(window).Should().BeEmpty();

            browser.FilterText = "$._id = 0";
            await browser.LoadAsync();
            Dispatcher.UIThread.RunJobs();
            Waits.EmptyTitles(window).Should().Equal("No documents");
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Deleting_the_whole_first_page_shows_the_documents_left()
    {
        await using var service = await ServiceAsync();
        await service.Worker.RunAsync(database => database.GetCollection("orders").Insert(Enumerable.Range(2, 59).Select(id => new BsonDocument { ["_id"] = id })));
        var browser = new CollectionBrowserViewModel(new SidebarNode(SidebarNodeKind.Collection, service, "orders"))
        {
            PageSize = 50,
            Dialogs = new FakeBrowserDialogs(),
        };
        var window = Show(new CollectionBrowserView { DataContext = browser });
        try
        {
            await browser.LoadAsync();
            browser.Results.Select(Enumerable.Range(0, 50));
            await browser.DeleteCommand.ExecuteAsync(null);
            Dispatcher.UIThread.RunJobs();

            browser.Results.Count.Should().Be(10);
            browser.CurrentPage!.Total.Should().Be(10);
            Waits.EmptyTitles(window).Should().BeEmpty();

            browser.Results.Select(Enumerable.Range(0, 10));
            await browser.DeleteCommand.ExecuteAsync(null);
            Dispatcher.UIThread.RunJobs();
            Waits.EmptyTitles(window).Should().Equal("No documents");
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task A_system_collection_shows_neither_its_prompt_nor_an_old_result_under_an_error()
    {
        await using var service = await ServiceAsync();
        var tab = new SystemCollectionViewModel(new SidebarNode(SidebarNodeKind.SystemCollection, service, "$query"));
        var window = Show(new SystemCollectionView { DataContext = tab });
        try
        {
            Waits.EmptyTitles(window).Should().Equal(SystemCollectionViewModel.NeedsParameterText);

            await LoadAsync("SELECT NOSUCH($.a) FROM orders");
            tab.Error.Should().NotBeNull();
            Waits.EmptyTitles(window).Should().BeEmpty("the first load failed");

            await LoadAsync("SELECT $ FROM orders WHERE _id = 0");
            Waits.EmptyTitles(window).Should().Equal("No results");

            await LoadAsync("DELETE orders");
            tab.Error.Should().Be(SystemCollectionViewModel.WriteRefusedMessage);
            Waits.EmptyTitles(window).Should().BeEmpty("the query was refused");
        }
        finally
        {
            window.Close();
        }

        async Task LoadAsync(string sql)
        {
            tab.ParameterText = sql;
            await tab.LoadCommand.ExecuteAsync(null);
            Dispatcher.UIThread.RunJobs();
        }
    }

    [AvaloniaFact]
    public async Task An_empty_import_preview_goes_when_the_file_is_read_again()
    {
        await using var service = await ServiceAsync();
        var json = _folder.File("orders.json");
        await File.WriteAllTextAsync(json, "[]", TestContext.Current.CancellationToken);
        var import = new ImportViewModel(service, new ExportViewModelTests.FakePicker()) { Filename = json };
        var dialog = new ImportDialog { DataContext = import };
        using var gate = new ManualResetEventSlim();
        dialog.Show();
        try
        {
            await import.PreviewCommand.ExecuteAsync(null);
            Dispatcher.UIThread.RunJobs();
            Waits.EmptyTitles(dialog).Should().Equal("The file has no documents");

            await File.WriteAllTextAsync(json, "[{", TestContext.Current.CancellationToken);
            var blocker = service.Worker.RunAsync(() => gate.Wait());
            var preview = import.PreviewCommand.ExecuteAsync(null);
            await Waits.SpinnerAsync(dialog, "Reading the first 100 documents of orders.json…");
            import.HasPreview.Should().BeFalse("the toolbar says it too");
            Waits.EmptyTitles(dialog).Should().BeEmpty();

            gate.Set();
            await blocker;
            await preview;
            Dispatcher.UIThread.RunJobs();
            import.Error.Should().NotBeNull();
            import.HasPreview.Should().BeFalse();
            Waits.EmptyTitles(dialog).Should().BeEmpty();
        }
        finally
        {
            gate.Set();
            dialog.Close();
        }
    }

    [AvaloniaTheory]
    [InlineData("files")]
    [InlineData("indexes")]
    public async Task An_empty_state_stays_below_the_column_heads_in_a_short_pane(string kind)
    {
        await using var service = await ServiceAsync();
        Control view;
        if (kind == "files")
        {
            var files = new FileStorageViewModel(service, FileStorageName.Default);
            await files.LoadAsync();
            view = new DocumentResultsView { DataContext = files.Results };
        }
        else
        {
            var indexes = new IndexListViewModel(service, "gone");
            await indexes.LoadAsync();
            view = new IndexListView { DataContext = indexes };
        }

        var window = new Window { Content = view, Width = 520, Height = 200 };
        window.Show();
        try
        {
            Dispatcher.UIThread.RunJobs();
            var glyph = window.GetVisualDescendants().OfType<StackPanel>().Single(panel => panel.Classes.Contains("empty") && panel.IsEffectivelyVisible).Children[0];
            var heads = window.GetVisualDescendants().OfType<DataGridColumnHeader>().Where(head => head.IsEffectivelyVisible && head.Bounds.Height > 0).ToList();
            heads.Should().NotBeEmpty();
            glyph.TranslatePoint(default, window)!.Value.Y.Should()
                .BeGreaterThanOrEqualTo(heads.Max(head => head.TranslatePoint(new Point(0, head.Bounds.Height), window)!.Value.Y));
            Save(window, $"short-{kind}");
        }
        finally
        {
            window.Close();
        }
    }

    private const string FilesText = "Loading the files";
    private const string StoragesText = "Looking for file storages";

    private (Window Window, Func<Task> Start) Open(string wait)
    {
        var service = _service!;
        switch (wait)
        {
            case "files":
                var files = new FileStorageViewModel(service, FileStorageName.Default);
                return (Window(new FileStorageView { DataContext = files }), files.LoadAsync);
            case "storages":
                var storages = new OpenFileStorageViewModel(service);
                return (new OpenFileStorageDialog { DataContext = storages }, storages.LoadAsync);
            case "rebuild-read":
                var rebuild = new RebuildViewModel(service, _ => Task.FromResult(new RebuildResult(RebuildOutcome.Rebuilt)));
                return (new RebuildDialog { DataContext = rebuild }, rebuild.LoadAsync);
            case "properties":
                var properties = new DatabasePropertiesViewModel(service);
                return (Window(new DatabasePropertiesView { DataContext = properties }), properties.LoadAsync);
            case "system":
                var system = new SystemCollectionViewModel(new SidebarNode(SidebarNodeKind.SystemCollection, service, "$cols"));
                return (Window(new SystemCollectionView { DataContext = system }), system.OpenAsync);
            case "export":
                var export = new ExportViewModel(service, ExportSource.FromCollection("orders"), "orders", new ExportViewModelTests.FakePicker(), _ => Task.FromResult(true))
                {
                    Filename = _folder.File("orders.json"),
                };
                return (new ExportDialog { DataContext = export }, () => export.ExportCommand.ExecuteAsync(null));
            case "import" or "import-preview":
                var json = _folder.File("orders.json");
                File.WriteAllText(json, "[]");
                var import = new ImportViewModel(service, new ExportViewModelTests.FakePicker()) { Filename = json, NewCollectionName = "orders2" };
                return (new ImportDialog { DataContext = import }, () => (wait == "import" ? import.ImportCommand : import.PreviewCommand).ExecuteAsync(null));
            case "sql":
                var query = new SqlEditorViewModel(service, 1, "SELECT 1;");
                return (Window(new SqlEditorView { DataContext = query }), query.RunAsync);
            default:
                throw new ArgumentOutOfRangeException(nameof(wait), wait, null);
        }
    }

    // Shared, so that the SQL editor runs on the same worker as the rest.
    private async Task<DatabaseService> ServiceAsync()
    {
        var file = _folder.File("data.db");
        using (var database = new LiteDatabase(file))
        {
            database.GetCollection("orders").Insert(new BsonDocument { ["_id"] = 1 });
        }

        _service = new DatabaseService(new ConnectionOptions(file) { Connection = ConnectionType.Shared });
        await _service.OpenAsync();
        return _service;
    }

    private static Window Window(Control content) => new() { Content = content, Width = 900, Height = 600 };

    private static Window Show(Control content)
    {
        var window = Window(content);
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return window;
    }

    // Keeps the frame in light and dark when STUDIO_GALLERY_DIR names a folder.
    private static void Save(Window window, string wait)
    {
        if (Environment.GetEnvironmentVariable("STUDIO_GALLERY_DIR") is not { Length: > 0 } folder)
        {
            return;
        }

        Directory.CreateDirectory(folder);
        foreach (var theme in new[] { ThemeVariant.Light, ThemeVariant.Dark })
        {
            window.RequestedThemeVariant = theme;
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            window.CaptureRenderedFrame()!.Save(Path.Combine(folder, $"wait-{wait}-{theme.ToString()!.ToLowerInvariant()}.png"), new PngBitmapEncoderOptions());
        }
    }
}
