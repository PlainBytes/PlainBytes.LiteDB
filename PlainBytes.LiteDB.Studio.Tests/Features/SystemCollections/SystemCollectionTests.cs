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
using PlainBytes.LiteDB.Studio.Features.SystemCollections;
using PlainBytes.LiteDB.Studio.Features.Workspace;
using PlainBytes.LiteDB.Studio.Services;
using PlainBytes.LiteDB.Studio.Shell;
using PlainBytes.LiteDB.Studio.Tests.Services;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Features.SystemCollections;

/// <summary>Browsing the $system collections of real temporary files in a headless main window.</summary>
public sealed class SystemCollectionTests : IDisposable
{
    private static readonly string[] EngineCollections =
    [
        "$cols", "$database", "$dump", "$file", "$indexes", "$open_cursors", "$page_list", "$query", "$sequences", "$snapshots", "$transactions",
    ];

    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [AvaloniaFact]
    public async Task Opening_is_the_default_action_of_a_system_collection_node()
    {
        var (shell, window) = Show();
        try
        {
            var node = await OpenAsync(shell, "$cols");

            shell.Registry.SidebarContexts.Should().ContainSingle(registration => registration.Header == SystemCollectionsFeature.OpenHeader)
                .Which.IsDefault.Should().BeTrue();
            var open = shell.GetSidebarDefault(node);
            open.Should().NotBeNull();

            await open!.ExecuteAsync(null);

            var tab = shell.ActiveDocument.Should().BeOfType<SystemCollectionViewModel>().Subject;
            tab.Title.Should().Be("$cols · data.db");
            tab.Should().BeAssignableTo<IDatabaseDocument>().Which.Database.Should().BeSameAs(node.Database);
            tab.Error.Should().BeNull();
            tab.Results.Values.Select(value => value["name"].AsString).Should().Contain("people").And.Contain("$cols");
            shell.GetSidebarContext(new SidebarNode(SidebarNodeKind.Collection, node.Database, "people"))
                .Should().NotContain(item => item.Header == SystemCollectionsFeature.OpenHeader);
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task Each_node_keeps_one_tab()
    {
        var (shell, window) = Show();
        try
        {
            var cols = await OpenAsync(shell, "$cols");
            var database = new SidebarNode(SidebarNodeKind.SystemCollection, cols.Database, "$database");

            await RunDefaultAsync(shell, cols);
            var first = shell.ActiveDocument;
            await RunDefaultAsync(shell, database);
            await RunDefaultAsync(shell, cols with { Collection = "$COLS" });

            shell.Documents.OfType<SystemCollectionViewModel>().Select(tab => tab.Name).Should().Equal("$cols", "$database");
            shell.ActiveDocument.Should().BeSameAs(first);
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Every_system_collection_that_cols_lists_opens_or_asks_for_its_parameter(bool readOnly)
    {
        var (shell, window) = Show();
        try
        {
            var any = await OpenAsync(shell, "$cols", readOnly);
            var names = await any.Database.Worker.RunAsync(db =>
                db.Execute("SELECT name FROM $cols WHERE type = 'system'").ToEnumerable().Select(doc => doc["name"].AsString).ToList());
            names.Should().BeEquivalentTo(EngineCollections);

            foreach (var name in names)
            {
                await RunDefaultAsync(shell, new SidebarNode(SidebarNodeKind.SystemCollection, any.Database, name));
                var tab = shell.ActiveDocument.Should().BeOfType<SystemCollectionViewModel>().Subject;

                tab.Error.Should().BeNull(name);
                if (tab.NeedsParameter)
                {
                    tab.ShowsPrompt.Should().BeTrue(name);
                    tab.HasLoaded.Should().BeFalse(name);
                }
                else
                {
                    tab.HasLoaded.Should().BeTrue(name);
                }
            }

            shell.Documents.OfType<SystemCollectionViewModel>().Where(tab => tab.NeedsParameter).Select(tab => tab.Name)
                .Should().BeEquivalentTo("$query", "$file");
            shell.ErrorBanner.IsVisible.Should().BeFalse();
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task Query_asks_for_its_parameter_then_returns_rows()
    {
        var (shell, window) = Show();
        try
        {
            var tab = await OpenTabAsync(shell, "$query");
            tab.ShowsPrompt.Should().BeTrue();
            tab.Results.Count.Should().Be(0);

            await tab.LoadCommand.ExecuteAsync(null);
            tab.Error.Should().Be(SystemCollectionViewModel.EmptyQueryMessage);

            // Quotes, a backslash and a closing parenthesis reach the engine as typed.
            tab.ParameterText = """SELECT $ FROM people WHERE name = 'O\'Hara "Jr" )\\'""";
            await tab.LoadCommand.ExecuteAsync(null);

            tab.Error.Should().BeNull();
            tab.ShowsPrompt.Should().BeFalse();
            tab.Results.Values.Should().ContainSingle().Which["_id"].AsInt32.Should().Be(4);

            tab.ParameterText = "SELECT $ FROM people";
            await tab.LoadCommand.ExecuteAsync(null);
            tab.Results.Count.Should().Be(4);
            tab.Results.Caption.Should().BeNull();
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task File_reads_rows_from_a_json_file()
    {
        var json = _folder.File("rows (o'k).json");
        File.WriteAllText(json, """[{ "a": 1 }, { "a": 2 }]""");
        var (shell, window) = Show();
        try
        {
            var tab = await OpenTabAsync(shell, "$file");
            tab.ShowsPrompt.Should().BeTrue();
            tab.ParameterLabel.Should().Be("File");
            tab.ParameterHint.Should().Be(SystemCollectionViewModel.FileHint).And.Contain("slow network share");
            Dispatcher.UIThread.RunJobs();
            Find<TextBlock>(window, "ParameterHintText").IsEffectivelyVisible.Should().BeTrue();

            await tab.LoadCommand.ExecuteAsync(null);
            tab.Error.Should().Be(SystemCollectionViewModel.EmptyFileMessage);

            tab.ParameterText = json;
            await tab.LoadCommand.ExecuteAsync(null);

            tab.Error.Should().BeNull();
            tab.Results.Values.Select(value => value["a"].AsInt32).Should().Equal(1, 2);
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaTheory]
    [MemberData(nameof(ReadOnlySqlTests.Bypasses), MemberType = typeof(ReadOnlySqlTests))]
    public async Task A_query_that_writes_is_refused_in_words_also_on_a_read_only_database(string sql, ReadOnlySqlRefusal refusal)
    {
        // Every collection the bypasses write to or read from, so the checks below bite.
        CreateDatabase();
        using (var database = new LiteDatabase(new ConnectionString { Filename = _folder.File("data.db") }))
        {
            database.GetCollection("orders").Insert(new BsonDocument { ["_id"] = 1, ["a"] = 1 });
        }

        foreach (var readOnly in new[] { false, true })
        {
            var (shell, window) = Show();
            try
            {
                var tab = await OpenTabAsync(shell, "$query", readOnly);
                var documents = await tab.Database.Worker.RunAsync(ReadOnlySqlTests.Documents);
                var files = Files();
                tab.ParameterText = ReadOnlySqlTests.WithVictimFile(sql, _folder.File("victim.json"));

                await tab.LoadCommand.ExecuteAsync(null);

                // Empty SQL is asked for before it is checked.
                tab.Error.Should().Be(
                    string.IsNullOrWhiteSpace(sql) ? SystemCollectionViewModel.EmptyQueryMessage : SystemCollectionViewModel.WriteRefusedMessage,
                    $"the check refuses it as {refusal}");
                tab.HasLoaded.Should().BeFalse();
                (await tab.Database.Worker.RunAsync(db => db.GetCollection("people").Count())).Should().Be(4);
                (await tab.Database.Worker.RunAsync(db => db.CollectionExists("copy"))).Should().BeFalse();
                (await tab.Database.Worker.RunAsync(ReadOnlySqlTests.Documents)).Should().Be(documents);
                Files().Should().Equal(files);
            }
            finally
            {
                window.Close();
                await shell.ShutdownAsync();
            }
        }
    }

    [Theory]
    [MemberData(nameof(ReadOnlySqlTests.ReadOnly), MemberType = typeof(ReadOnlySqlTests))]
    public void A_select_that_only_mentions_a_write_in_a_string_or_comment_is_allowed(string sql) =>
        SystemCollectionViewModel.QueryRefusal(sql).Should().BeNull();

    [Theory]
    [MemberData(nameof(ReadOnlySqlTests.NowRefused), MemberType = typeof(ReadOnlySqlTests))]
    public void A_field_named_into_outside_a_path_is_refused(string sql) =>
        SystemCollectionViewModel.QueryRefusal(sql).Should().Be(SystemCollectionViewModel.WriteRefusedMessage)
            .And.Contain("A field named into can be read as $.into.");

    [Fact]
    public void A_later_select_does_not_make_into_a_field_name() =>
        SystemCollectionViewModel.QueryRefusal("SELECT select INTO copy FROM people").Should().Be(SystemCollectionViewModel.WriteRefusedMessage);

    [Fact]
    public void A_file_must_be_a_full_path_to_a_regular_json_or_csv_file_with_data()
    {
        var empty = _folder.File("empty.json");
        File.WriteAllText(empty, "");
        var folder = _folder.File("folder.json");
        Directory.CreateDirectory(folder);
        var text = _folder.File("rows.txt");
        File.WriteAllText(text, "[]");
        var good = _folder.File("rows.csv");
        File.WriteAllText(good, "a\n1\n");

        SystemCollectionViewModel.FileRefusal("rows.json").Should().Be(SystemCollectionViewModel.FullPathMessage);
        SystemCollectionViewModel.FileRefusal(text).Should().Be(SystemCollectionViewModel.FileTypeMessage);
        SystemCollectionViewModel.FileRefusal(_folder.File("missing.json")).Should().Be(SystemCollectionViewModel.FileMissingMessage);
        SystemCollectionViewModel.FileRefusal(empty).Should().Be(SystemCollectionViewModel.NotRegularFileMessage);
        SystemCollectionViewModel.FileRefusal(folder).Should().Be(SystemCollectionViewModel.FileMissingMessage);
        SystemCollectionViewModel.FileRefusal(good).Should().BeNull();
    }

    [Fact]
    public void A_pipe_is_refused_without_opening_it()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        var pipe = _folder.File("pipe.json");
        using (var mkfifo = System.Diagnostics.Process.Start("mkfifo", [pipe]))
        {
            mkfifo.WaitForExit();
            mkfifo.ExitCode.Should().Be(0);
        }

        SystemCollectionViewModel.FileRefusal(pipe).Should().Be(SystemCollectionViewModel.NotRegularFileMessage);

        var link = _folder.File("link.json");
        File.CreateSymbolicLink(link, pipe);
        SystemCollectionViewModel.FileRefusal(link).Should().Be(SystemCollectionViewModel.NotRegularFileMessage);
    }

    [AvaloniaFact]
    public async Task A_file_path_that_is_refused_shows_why_and_does_not_load()
    {
        var (shell, window) = Show();
        try
        {
            var tab = await OpenTabAsync(shell, "$file");
            tab.ParameterText = "rows.json";

            await tab.LoadCommand.ExecuteAsync(null);

            tab.Error.Should().Be(SystemCollectionViewModel.FullPathMessage);
            tab.HasLoaded.Should().BeFalse();
            tab.IsBusy.Should().BeFalse();
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task Dump_and_page_list_take_an_optional_page_id()
    {
        var (shell, window) = Show();
        try
        {
            foreach (var name in new[] { "$dump", "$page_list" })
            {
                var tab = await OpenTabAsync(shell, name);
                tab.TakesPageId.Should().BeTrue();
                tab.ShowsPrompt.Should().BeFalse();
                tab.HasLoaded.Should().BeTrue();
                tab.Results.Count.Should().BeGreaterThan(1, name);

                tab.ParameterText = "0";
                await tab.LoadCommand.ExecuteAsync(null);
                tab.Error.Should().BeNull();
                tab.Results.Values.Should().ContainSingle().Which["pageID"].AsInt32.Should().Be(0);

                tab.ParameterText = "first";
                await tab.LoadCommand.ExecuteAsync(null);
                tab.Error.Should().Be(SystemCollectionViewModel.PageIdMessage);
            }
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task At_most_a_thousand_rows_show_with_a_caption()
    {
        var (shell, window) = Show();
        try
        {
            var tab = await OpenTabAsync(shell, "$query");
            await tab.Database.Worker.RunAsync(db =>
                db.GetCollection("many").InsertBulk(Enumerable.Range(1, 1200).Select(id => new BsonDocument { ["_id"] = id })));
            tab.ParameterText = "SELECT $ FROM many";

            await tab.LoadCommand.ExecuteAsync(null);

            tab.Results.Count.Should().Be(SystemCollectionViewModel.Limit);
            tab.Results.CountText.Should().Be("First 1,000 documents");
            tab.BuildStatement().Sql.Should().Be("SELECT $ FROM $query(\"SELECT $ FROM many\") LIMIT 1001");
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task The_tab_shows_the_prompt_with_its_field_and_an_error_in_the_signal_fail_colour()
    {
        var (shell, window) = Show();
        try
        {
            var tab = await OpenTabAsync(shell, "$query");
            Dispatcher.UIThread.RunJobs();

            Find<TextBlock>(window, "PromptText").IsEffectivelyVisible.Should().BeTrue();
            Find<TextBlock>(window, "PromptText").Text.Should().Be("This collection needs a parameter");
            Find<TextBox>(window, "ParameterBox").IsEffectivelyVisible.Should().BeTrue();
            Find<Button>(window, "LoadButton").Content.Should().Be("Load documents");
            Find<ContentControl>(window, "Results").IsVisible.Should().BeFalse();

            Find<TextBox>(window, "ParameterBox").Text = "DELETE people";
            await tab.LoadCommand.ExecuteAsync(null);
            Dispatcher.UIThread.RunJobs();
            var error = Find<TextBlock>(window, "ParameterErrorText");
            error.IsEffectivelyVisible.Should().BeTrue();
            error.Foreground.Should().BeAssignableTo<ISolidColorBrush>().Which.Color.Should().Be(((ISolidColorBrush)Resource("SignalFailBrush")!).Color);

            Find<TextBox>(window, "ParameterBox").Text = "SELECT $ FROM people";
            await tab.LoadCommand.ExecuteAsync(null);
            Dispatcher.UIThread.RunJobs();
            Find<TextBlock>(window, "PromptText").IsEffectivelyVisible.Should().BeFalse();
            Find<ContentControl>(window, "Results").IsEffectivelyVisible.Should().BeTrue();
            error.IsVisible.Should().BeFalse();
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task A_collection_without_a_parameter_shows_its_rows_without_the_bar()
    {
        var (shell, window) = Show();
        try
        {
            await OpenTabAsync(shell, "$database");
            Dispatcher.UIThread.RunJobs();

            Find<TextBox>(window, "ParameterBox").IsEffectivelyVisible.Should().BeFalse();
            Find<TextBlock>(window, "ParameterHintText").IsVisible.Should().BeFalse();
            Find<TextBlock>(window, "PromptText").IsEffectivelyVisible.Should().BeFalse();
            Find<ContentControl>(window, "Results").IsEffectivelyVisible.Should().BeTrue();
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    private async Task<SystemCollectionViewModel> OpenTabAsync(MainWindowViewModel shell, string name, bool readOnly = false)
    {
        var node = await OpenAsync(shell, name, readOnly);
        await RunDefaultAsync(shell, node);
        Dispatcher.UIThread.RunJobs();
        return shell.ActiveDocument.Should().BeOfType<SystemCollectionViewModel>().Subject;
    }

    private static async Task RunDefaultAsync(MainWindowViewModel shell, SidebarNode node)
    {
        var command = shell.GetSidebarDefault(node);
        command.Should().NotBeNull();
        await command!.ExecuteAsync(null);
    }

    /// <summary>Opens the test database, creating it on first use, and returns a node of the system collection.</summary>
    private async Task<SidebarNode> OpenAsync(MainWindowViewModel shell, string name, bool readOnly = false)
    {
        var file = _folder.File("data.db");
        if (shell.Workspace.Find(file) is not { } open)
        {
            if (!File.Exists(file))
            {
                CreateDatabase();
            }

            await shell.OpenAsync(new ConnectionOptions(file) { ReadOnly = readOnly });
            Dispatcher.UIThread.RunJobs();
            open = shell.Workspace.Find(file)!;
        }

        return new SidebarNode(SidebarNodeKind.SystemCollection, open.Database, name);
    }

    /// <summary>Creates the test database with four people.</summary>
    private void CreateDatabase()
    {
        using var database = new LiteDatabase(new ConnectionString { Filename = _folder.File("data.db") });
        var people = database.GetCollection("people");
        people.Insert(new BsonDocument { ["_id"] = 1, ["name"] = "Ann" });
        people.Insert(new BsonDocument { ["_id"] = 2, ["name"] = "Bea" });
        people.Insert(new BsonDocument { ["_id"] = 3, ["name"] = "Cid" });
        people.Insert(new BsonDocument { ["_id"] = 4, ["name"] = "O'Hara \"Jr\" )\\" });
    }

    private List<string> Files() =>
        [.. Directory.GetFiles(Path.GetDirectoryName(_folder.File("x"))!).Select(file => Path.GetFileName(file)).Order(StringComparer.Ordinal)];

    private static (MainWindowViewModel Shell, MainWindow Window) Show()
    {
        var shell = new MainWindowViewModel([new WorkspaceFeature(), new SystemCollectionsFeature()]);
        var window = new MainWindow { RequestedThemeVariant = ThemeVariant.Light, DataContext = shell };
        window.Show();
        return (shell, window);
    }

    private static T Find<T>(Window window, string name)
        where T : Control =>
        window.GetVisualDescendants().OfType<T>().Single(control => control.Name == name);

    private static object? Resource(string key)
    {
        Application.Current!.TryGetResource(key, ThemeVariant.Light, out var value).Should().BeTrue(key);
        return value;
    }
}
