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

/// <summary>Tools > Export query… and <see cref="ImportExportFeature.ExportQueryAsync"/>, over a real temporary database.</summary>
public sealed class ExportQueryTests : IAsyncLifetime
{
    private readonly TempFolder _folder = new();
    private readonly ExportViewModelTests.FakePicker _picker = new();
    private readonly FakeDialogs _dialogs = new();
    private DatabaseService _database = null!;

    public async ValueTask InitializeAsync()
    {
        _database = new DatabaseService(new ConnectionOptions(_folder.File("data.db")));
        await _database.OpenAsync();
        await _database.Worker.RunAsync(database => database.GetCollection("many")
            .InsertBulk(Enumerable.Range(1, 2500).Select(i => new BsonDocument { ["_id"] = i, ["even"] = i % 2 == 0 })));
    }

    public async ValueTask DisposeAsync()
    {
        await _database.DisposeAsync();
        _folder.Dispose();
    }

    [AvaloniaFact]
    public async Task Export_query_is_in_tools_and_works_on_the_selected_nodes_database()
    {
        var shell = new MainWindowViewModel([new ImportExportFeature(_dialogs, _picker)]);
        var item = shell.Menus.Single(menu => menu.Header == ImportExportFeature.ToolsMenu).Items
            .Single(item => item.Header == ImportExportFeature.ExportQueryHeader);
        var command = item.Command.Should().BeAssignableTo<IAsyncRelayCommand>().Subject;

        shell.SelectedNode = null;
        command.CanExecute(null).Should().BeFalse();

        shell.SelectedNode = new SidebarNode(SidebarNodeKind.Collection, _database, "many");
        command.CanExecute(null).Should().BeTrue();
        await command.ExecuteAsync(null);

        var dialog = _dialogs.Shown.Should().ContainSingle().Subject;
        dialog.IsQuery.Should().BeTrue();
        dialog.Title.Should().Be("Export query");
        dialog.Sql.Should().BeEmpty("a new query from the menu starts empty");

        await using var closed = new DatabaseService(new ConnectionOptions(_folder.File("closed.db")));
        shell.SelectedNode = new SidebarNode(SidebarNodeKind.Database, closed);
        command.CanExecute(null).Should().BeFalse();
    }

    [AvaloniaFact]
    public async Task Export_query_async_starts_with_the_sql_it_is_given()
    {
        var shell = new MainWindowViewModel([]);

        await ImportExportFeature.ExportQueryAsync(new StudioContext(shell, null), _database, "SELECT $ FROM many", _dialogs, _picker);

        var dialog = _dialogs.Shown.Should().ContainSingle().Subject;
        dialog.Sql.Should().Be("SELECT $ FROM many");
        dialog.IsQuery.Should().BeTrue();
    }

    [AvaloniaFact]
    public async Task Export_query_async_on_a_closed_database_says_so()
    {
        var shell = new MainWindowViewModel([]);
        await using var closed = new DatabaseService(new ConnectionOptions(_folder.File("closed.db")));

        await ImportExportFeature.ExportQueryAsync(new StudioContext(shell, null), closed, "SELECT $ FROM many", _dialogs, _picker);

        _dialogs.Shown.Should().BeEmpty();
        shell.ErrorBanner.Message.Should().Be(ImportExportFeature.DatabaseClosedMessage);
    }

    [Fact]
    public async Task The_whole_result_is_exported_with_no_row_cap()
    {
        var viewModel = Query("SELECT $ FROM many WHERE even = true");
        viewModel.Filename = _folder.File("even.json");

        await viewModel.ExportCommand.ExecuteAsync(null);

        viewModel.Error.Should().BeNull();
        viewModel.Exported.Should().Be(1250);
        viewModel.ResultText.Should().Be("Exported 1,250 documents to even.json.");
        var text = await File.ReadAllTextAsync(_folder.File("even.json"), TestContext.Current.CancellationToken);
        JsonSerializer.DeserializeArray(text).Should().HaveCount(1250);
    }

    [Fact]
    public async Task A_query_suggests_query_as_the_file_name_and_says_what_it_exports()
    {
        var viewModel = Query("SELECT $ FROM many");

        await viewModel.BrowseCommand.ExecuteAsync(null);

        _picker.Asked.Should().Equal(("query.json", TransferFormat.Json));
    }

    [Fact]
    public async Task Invalid_sql_shows_the_engines_message()
    {
        const string sql = "SELECT $ FROM many WHERE";
        var engine = await _database.Worker.RunAsync(database =>
        {
            try
            {
                database.Execute(sql).Dispose();
                return null;
            }
            catch (LiteException ex)
            {
                return ex.Message;
            }
        });
        var viewModel = Query(sql);
        viewModel.Filename = _folder.File("bad.json");

        await viewModel.ExportCommand.ExecuteAsync(null);

        engine.Should().NotBeNullOrEmpty();
        viewModel.Error.Should().Be($"The export failed. {engine}");
        File.Exists(_folder.File("bad.json")).Should().BeFalse();
    }

    [Theory]
    [InlineData("DELETE many", "An export query must be one SELECT statement.")]
    [InlineData("SELECT $ FROM many; SELECT $ FROM many", "An export query must be one SELECT statement.")]
    [InlineData("SELECT $ FROM $query('DELETE many')", "An export query can't use $query, which can run any command.")]
    public async Task A_refused_query_shows_its_own_message(string sql, string message)
    {
        var viewModel = Query(sql);
        viewModel.Filename = _folder.File("refused.json");

        await viewModel.ExportCommand.ExecuteAsync(null);

        viewModel.Error.Should().Be(message);
        (await _database.Worker.RunAsync(database => database.GetCollection("many").Count())).Should().Be(2500);
    }

    [Theory]
    [MemberData(nameof(ReadOnlySqlTests.Bypasses), MemberType = typeof(ReadOnlySqlTests))]
    public async Task Every_bypass_is_refused_in_words_and_writes_nothing(string sql, ReadOnlySqlRefusal refusal)
    {
        await _database.Worker.RunAsync(database =>
        {
            database.GetCollection("people").InsertBulk(Enumerable.Range(1, 4).Select(id => new BsonDocument { ["_id"] = id, ["name"] = $"p{id}" }));
            database.GetCollection("orders").Insert(new BsonDocument { ["_id"] = 1, ["a"] = 1 });
            return 0;
        });
        var documents = await _database.Worker.RunAsync(ReadOnlySqlTests.Documents);
        var files = Files();
        var viewModel = Query(ReadOnlySqlTests.WithVictimFile(sql, _folder.File("victim.json")));
        viewModel.Filename = _folder.File("refused.json");

        await viewModel.ExportCommand.ExecuteAsync(null);

        // Empty SQL is asked for before it is checked.
        viewModel.Error.Should().Be(string.IsNullOrWhiteSpace(sql) ? ExportViewModel.NoSqlMessage : Message(refusal));
        (await _database.Worker.RunAsync(database => database.GetCollection("many").Count())).Should().Be(2500);
        (await _database.GetCollectionsAsync()).User.Should().Equal("many", "orders", "people");
        (await _database.Worker.RunAsync(ReadOnlySqlTests.Documents)).Should().Be(documents);
        Files().Should().Equal(files);
    }

    [Theory]
    [MemberData(nameof(ReadOnlySqlTests.NowRefused), MemberType = typeof(ReadOnlySqlTests))]
    public async Task A_field_named_into_outside_a_path_is_refused_with_the_into_message(string sql)
    {
        var viewModel = Query(sql);
        viewModel.Filename = _folder.File("refused.json");

        await viewModel.ExportCommand.ExecuteAsync(null);

        viewModel.Error.Should().Be(ExportSource.IntoMessage).And.Contain("$.into");
        File.Exists(_folder.File("refused.json")).Should().BeFalse();
    }

    [Fact]
    public async Task An_empty_query_asks_for_one()
    {
        var viewModel = Query("  ");
        viewModel.Filename = _folder.File("empty.json");

        await viewModel.ExportCommand.ExecuteAsync(null);

        viewModel.Error.Should().Be(ExportViewModel.NoSqlMessage);
    }

    [AvaloniaFact]
    public void The_dialog_shows_the_query_in_a_mono_box_only_for_a_query()
    {
        var query = Show(Query("SELECT $ FROM many"));
        var collection = Show(new ExportViewModel(_database, ExportSource.FromCollection("many"), "many", _picker, _dialogs.ConfirmAsync));
        try
        {
            query.Title.Should().Be("Export query");
            Find<StackPanel>(query, "QueryFields").IsEffectivelyVisible.Should().BeTrue();
            var box = Find<TextBox>(query, "SqlBox");
            box.Text.Should().Be("SELECT $ FROM many");
            box.Classes.Should().Contain("mono");
            box.FontFamily.Should().Be((FontFamily)Resource("FontMono")!);

            box.Text = "SELECT _id FROM many";
            Dispatcher.UIThread.RunJobs();
            ((ExportViewModel)query.DataContext!).Sql.Should().Be("SELECT _id FROM many");

            Find<StackPanel>(collection, "QueryFields").IsVisible.Should().BeFalse();
        }
        finally
        {
            query.Close();
            collection.Close();
        }
    }

    private static string Message(ReadOnlySqlRefusal refusal) => refusal switch
    {
        ReadOnlySqlRefusal.NotOneSelect => ExportSource.NotOneSelectMessage,
        ReadOnlySqlRefusal.NestedQuery => ExportSource.NestedQueryMessage,
        ReadOnlySqlRefusal.Into => ExportSource.IntoMessage,
        _ => throw new ArgumentOutOfRangeException(nameof(refusal)),
    };

    private List<string> Files() =>
        [.. Directory.GetFiles(Path.GetDirectoryName(_folder.File("x"))!).Select(file => Path.GetFileName(file)).Order(StringComparer.Ordinal)];

    private ExportViewModel Query(string sql) => ExportViewModel.ForQuery(_database, sql, _picker, _dialogs.ConfirmAsync);

    private static ExportDialog Show(ExportViewModel viewModel)
    {
        var dialog = new ExportDialog { RequestedThemeVariant = ThemeVariant.Light, DataContext = viewModel };
        dialog.Show();
        Dispatcher.UIThread.RunJobs();
        return dialog;
    }

    private static T Find<T>(Window window, string name)
        where T : Control =>
        window.GetVisualDescendants().OfType<T>().Single(control => control.Name == name);

    private static object? Resource(string key)
    {
        Application.Current!.TryGetResource(key, ThemeVariant.Light, out var value).Should().BeTrue(key);
        return value;
    }

    /// <summary>Records each export dialog instead of showing it, and keeps every file.</summary>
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
