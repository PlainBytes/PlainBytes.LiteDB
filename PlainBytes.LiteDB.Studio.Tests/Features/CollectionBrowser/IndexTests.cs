using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AwesomeAssertions;
using CommunityToolkit.Mvvm.Input;
using PlainBytes.LiteDB.Studio.Features;
using PlainBytes.LiteDB.Studio.Features.CollectionBrowser;
using PlainBytes.LiteDB.Studio.Features.Workspace;
using PlainBytes.LiteDB.Studio.Services;
using PlainBytes.LiteDB.Studio.Shell;
using PlainBytes.LiteDB.Studio.Tests.Services;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Features.CollectionBrowser;

public sealed class IndexTests : IDisposable
{
    private readonly TempFolder _folder = new();
    private readonly FakeBrowserDialogs _dialogs = new();

    public void Dispose() => _folder.Dispose();

    [Theory]
    [InlineData("name_idx", null)]
    [InlineData("_name", null)]
    [InlineData("a$b", null)]
    [InlineData("Ünïcode", null)]
    [InlineData("", CreateIndexViewModel.EmptyNameMessage)]
    [InlineData("   ", CreateIndexViewModel.EmptyNameMessage)]
    [InlineData("2nd", CreateIndexViewModel.FirstCharMessage)]
    [InlineData("$name", CreateIndexViewModel.FirstCharMessage)]
    [InlineData("name idx", CreateIndexViewModel.CharsMessage)]
    [InlineData("name-idx", CreateIndexViewModel.CharsMessage)]
    [InlineData(" name", CreateIndexViewModel.CharsMessage)]
    [InlineData("name ", CreateIndexViewModel.CharsMessage)]
    [InlineData("abcdefghijabcdefghijabcdefghij12", null)]
    [InlineData("abcdefghijabcdefghijabcdefghij123", CreateIndexViewModel.LongNameMessage)]
    public void CheckName_follows_the_engine_s_index_name_rules(string name, string? message) =>
        CreateIndexViewModel.CheckName(name).Should().Be(message);

    [AvaloniaFact]
    public async Task The_indexes_switch_lists_this_collection_s_indexes_from_the_indexes_system_collection()
    {
        var file = CreateDatabase();
        var shell = Shell();
        var window = new MainWindow { DataContext = shell };
        window.Show();
        try
        {
            var database = await OpenAsync(shell, new ConnectionOptions(file));
            var browser = await OpenBrowserAsync(shell, database, "people");
            var view = window.GetVisualDescendants().OfType<CollectionBrowserView>().Single();
            QueryParts(view).Should().OnlyContain(part => part.IsEffectivelyVisible);
            Find<Control>(view, "IndexesPanel").IsVisible.Should().BeFalse();

            Find<TabStripItem>(view, "IndexesOption").Click();
            await UiWait.UntilAsync(() => browser.Indexes.IsLoaded && !browser.Indexes.IsLoading);

            browser.IsIndexesShown.Should().BeTrue();
            browser.Indexes.Indexes.Should().Equal(
                new IndexItem("_id", "$._id", true),
                new IndexItem("name_idx", "$.name", true));
            browser.Indexes.Caption.Should().Be("2 indexes");
            QueryParts(view).Should().OnlyContain(part => !part.IsVisible);
            Find<Control>(view, "DocumentsPanel").IsVisible.Should().BeFalse();
            var list = Find<IndexListView>(view, "IndexList");
            list.IsEffectivelyVisible.Should().BeTrue();
            Find<Button>(list, "CreateIndexButton").Content.Should().Be("Create index…");
            Find<Button>(list, "DropIndexButton").Content.Should().Be("Drop index…");

            // The expression is in mono type.
            var expression = list.GetVisualDescendants().OfType<TextBlock>().First(text => text.Text == "$.name");
            expression.FontFamily.Should().Be(Resource("FontMono"));

            Find<TabStripItem>(view, "DocumentsOption").Click();
            Dispatcher.UIThread.RunJobs();
            browser.IsDocumentsShown.Should().BeTrue();
            QueryParts(view).Should().OnlyContain(part => part.IsEffectivelyVisible);
            Find<Control>(view, "IndexesPanel").IsVisible.Should().BeFalse();
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task Create_refuses_invalid_input_and_engine_errors_in_words_then_creates_the_index()
    {
        var file = CreateDatabase();
        var shell = Shell();
        var window = new MainWindow { DataContext = shell };
        window.Show();
        try
        {
            var database = await OpenAsync(shell, new ConnectionOptions(file));
            var browser = await OpenBrowserAsync(shell, database, "people");
            browser.IsIndexesShown = true;
            await UiWait.UntilAsync(() => browser.Indexes.IsLoaded);
            foreach (var index in new[]
            {
                ("", "$.age", false),
                ("$age", "$.age", false),
                (" age_idx", "$.age", false),
                ("age_idx", "  ", false),
                ("age_idx", "$.age >", false),
                ("name_idx", "$.age", false),
                ("age_idx", "$._id", false),
                ("age_idx", "$.tags[*]", true),
                ("city_idx", "$.city", true),
                ("age_idx", "$.age", true),
            })
            {
                _dialogs.NewIndexes.Enqueue(index);
            }

            await browser.Indexes.CreateCommand.ExecuteAsync(null);

            var dialog = _dialogs.IndexDialogs.Should().ContainSingle().Subject;
            dialog.Title.Should().Be("Create index on people");
            dialog.ActionText.Should().Be("Create index");
            dialog.IsSaved.Should().BeTrue();
            _dialogs.IndexErrors.Should().HaveCount(9);
            _dialogs.IndexErrors.Take(4).Should().Equal(
                CreateIndexViewModel.EmptyNameMessage,
                CreateIndexViewModel.FirstCharMessage,
                CreateIndexViewModel.CharsMessage,
                CreateIndexViewModel.EmptyExpressionMessage);
            _dialogs.IndexErrors[4].Should().StartWith("The expression is not valid. ").And.NotBe("The expression is not valid. ");
            _dialogs.IndexErrors[5].Should().Be(IndexListViewModel.TakenMessage("name_idx", "$.name"));
            _dialogs.IndexErrors[6].Should().Be(IndexListViewModel.IdExpressionMessage);
            _dialogs.IndexErrors[7].Should().StartWith("The index age_idx could not be created. ").And.NotBe("The index age_idx could not be created. ");
            _dialogs.IndexErrors[8].Should().StartWith("The index city_idx could not be created. ").And.NotBe("The index city_idx could not be created. ");

            browser.Indexes.Indexes.Select(index => index.Name).Should().Equal("_id", "age_idx", "name_idx");
            browser.Indexes.SelectedIndex!.Name.Should().Be("age_idx");
            browser.Indexes.Error.Should().BeNull();
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }

        using var reopened = new LiteDatabase(file);
        IndexListViewModel.ReadIndexes(reopened, "people").Should().Equal(
            new IndexItem("_id", "$._id", true),
            new IndexItem("age_idx", "$.age", true),
            new IndexItem("name_idx", "$.name", true));
        IndexListViewModel.ReadIndexes(reopened, "orders").Select(index => index.Name).Should().Equal("_id", "total_idx");
    }

    [AvaloniaFact]
    public async Task Drop_asks_first_and_the_id_index_can_t_be_dropped_with_a_reason()
    {
        var file = CreateDatabase();
        var shell = Shell();
        var window = new MainWindow { DataContext = shell };
        window.Show();
        try
        {
            var database = await OpenAsync(shell, new ConnectionOptions(file));
            var browser = await OpenBrowserAsync(shell, database, "people");
            browser.IsIndexesShown = true;
            await UiWait.UntilAsync(() => browser.Indexes.IsLoaded);
            var indexes = browser.Indexes;
            var list = window.GetVisualDescendants().OfType<IndexListView>().Single();

            indexes.SelectedIndex = indexes.Indexes.Single(index => index.Name == "_id");
            Dispatcher.UIThread.RunJobs();
            indexes.DropCommand.CanExecute(null).Should().BeFalse();
            indexes.DropReason.Should().Be(IndexListViewModel.PrimaryKeyReason);
            Find<Button>(list, "DropIndexButton").IsEffectivelyEnabled.Should().BeFalse();
            var reason = Find<TextBlock>(list, "DropReasonText");
            reason.IsEffectivelyVisible.Should().BeTrue();
            reason.Text.Should().Be(IndexListViewModel.PrimaryKeyReason);
            Find<Button>(list, "CreateIndexButton").IsEffectivelyEnabled.Should().BeTrue();

            indexes.SelectedIndex = indexes.Indexes.Single(index => index.Name == "name_idx");
            Dispatcher.UIThread.RunJobs();
            indexes.DropReason.Should().BeNull();
            reason.IsVisible.Should().BeFalse();
            Find<Button>(list, "DropIndexButton").IsEffectivelyEnabled.Should().BeTrue();

            _dialogs.Confirm = false;
            await indexes.DropCommand.ExecuteAsync(null);
            var request = _dialogs.Confirms.Should().ContainSingle().Subject;
            request.Title.Should().Be("Drop index");
            request.Message.Should().Be("Drop the index name_idx on $.name from people? Documents stay; only the index goes.");
            request.ActionText.Should().Be("Drop index");
            indexes.Indexes.Should().HaveCount(2);

            _dialogs.Confirm = true;
            await indexes.DropCommand.ExecuteAsync(null);
            indexes.Indexes.Select(index => index.Name).Should().Equal("_id");
            indexes.Error.Should().BeNull();
            indexes.SelectedIndex.Should().BeNull();
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }

        using var reopened = new LiteDatabase(file);
        IndexListViewModel.ReadIndexes(reopened, "people").Select(index => index.Name).Should().Equal("_id");
        reopened.GetCollection("people").Count().Should().Be(3);
    }

    [AvaloniaFact]
    public async Task Read_only_disables_create_and_drop_with_a_reason()
    {
        var file = CreateDatabase();
        var shell = Shell();
        var window = new MainWindow { DataContext = shell };
        window.Show();
        try
        {
            var database = await OpenAsync(shell, new ConnectionOptions(file) { ReadOnly = true });
            var browser = await OpenBrowserAsync(shell, database, "people");
            browser.IsIndexesShown = true;
            await UiWait.UntilAsync(() => browser.Indexes.IsLoaded);
            var indexes = browser.Indexes;
            indexes.Indexes.Should().HaveCount(2);

            indexes.SelectedIndex = indexes.Indexes.Single(index => index.Name == "name_idx");
            Dispatcher.UIThread.RunJobs();
            var list = window.GetVisualDescendants().OfType<IndexListView>().Single();
            indexes.CreateCommand.CanExecute(null).Should().BeFalse();
            indexes.DropCommand.CanExecute(null).Should().BeFalse();
            Find<Button>(list, "CreateIndexButton").IsEffectivelyEnabled.Should().BeFalse();
            Find<Button>(list, "DropIndexButton").IsEffectivelyEnabled.Should().BeFalse();
            Find<TextBlock>(list, "DropReasonText").Text.Should().Be(IndexListViewModel.ReadOnlyReason);

            await indexes.CreateCommand.ExecuteAsync(null);
            await indexes.DropCommand.ExecuteAsync(null);
            _dialogs.IndexDialogs.Should().BeEmpty();
            _dialogs.Confirms.Should().BeEmpty();
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }

        using var reopened = new LiteDatabase(file);
        IndexListViewModel.ReadIndexes(reopened, "people").Select(index => index.Name).Should().Equal("_id", "name_idx");
    }

    [AvaloniaFact]
    public async Task After_a_rename_the_index_list_follows_the_new_name()
    {
        var file = CreateDatabase();
        var shell = Shell();
        var window = new MainWindow { DataContext = shell };
        window.Show();
        try
        {
            var database = await OpenAsync(shell, new ConnectionOptions(file));
            var browser = await OpenBrowserAsync(shell, database, "people");
            browser.IsIndexesShown = true;
            await UiWait.UntilAsync(() => browser.Indexes.IsLoaded);

            _dialogs.Names.Enqueue("staff");
            await Command(shell, CollectionNode(database, "people"), CollectionCommands.RenameHeader).ExecuteAsync(null);
            Dispatcher.UIThread.RunJobs();

            browser.Indexes.Collection.Should().Be("staff");
            await browser.Indexes.LoadCommand.ExecuteAsync(null);
            browser.Indexes.Indexes.Select(index => index.Name).Should().Equal("_id", "name_idx");

            _dialogs.NewIndexes.Enqueue(("age_idx", "$.age", false));
            await browser.Indexes.CreateCommand.ExecuteAsync(null);
            _dialogs.IndexDialogs.Single().Title.Should().Be("Create index on staff");
            _dialogs.IndexErrors.Should().BeEmpty();
            browser.Indexes.Indexes.Select(index => index.Name).Should().Equal("_id", "age_idx", "name_idx");
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }

        using var reopened = new LiteDatabase(file);
        reopened.CollectionExists("people").Should().BeFalse();
        IndexListViewModel.ReadIndexes(reopened, "staff").Should().Equal(
            new IndexItem("_id", "$._id", true),
            new IndexItem("age_idx", "$.age", false),
            new IndexItem("name_idx", "$.name", true));
    }

    [AvaloniaFact]
    public async Task Creating_an_index_on_a_collection_that_is_gone_is_refused_without_creating_it_again()
    {
        var file = CreateDatabase();
        var shell = Shell();
        var window = new MainWindow { DataContext = shell };
        window.Show();
        try
        {
            var database = await OpenAsync(shell, new ConnectionOptions(file));
            var browser = await OpenBrowserAsync(shell, database, "orders");
            await database.Worker.RunAsync(db => db.DropCollection("orders"));

            _dialogs.NewIndexes.Enqueue(("total2_idx", "$.total", false));
            await browser.Indexes.CreateCommand.ExecuteAsync(null);

            _dialogs.IndexErrors.Should().Equal(IndexListViewModel.GoneMessage("orders"));
            _dialogs.IndexDialogs.Single().IsSaved.Should().BeFalse();
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }

        using var reopened = new LiteDatabase(file);
        reopened.CollectionExists("orders").Should().BeFalse();
    }

    [AvaloniaFact]
    public async Task The_create_index_dialog_is_a_surface_panel_with_a_mono_expression_and_a_refusal_in_signal_fail()
    {
        var saved = new List<(string Name, string Expression, bool Unique)>();
        var dialogModel = new CreateIndexViewModel("people", (name, expression, unique) =>
        {
            saved.Add((name, expression.Source, unique));
            return Task.FromResult<string?>(null);
        });
        var dialog = new CreateIndexDialog { DataContext = dialogModel };
        var closed = false;
        dialog.Closed += (_, _) => closed = true;
        dialog.Show();
        try
        {
            dialog.Title.Should().Be("Create index on people");
            Find<Button>(dialog, "SaveButton").Content.Should().Be("Create index");
            Find<Button>(dialog, "CancelButton").Content.Should().Be("Cancel");
            Find<TextBlock>(dialog, "ErrorText").IsVisible.Should().BeFalse();
            Find<TextBox>(dialog, "ExpressionBox").FontFamily.Should().Be(Resource("FontMono"));
            var panel = dialog.GetVisualDescendants().OfType<Border>().First(border => border.Classes.Contains("dialog"));
            panel.BorderThickness.Should().Be(new Thickness(1));
            panel.Background.Should().BeAssignableTo<ISolidColorBrush>().Which.Color.Should().Be(((ISolidColorBrush)Resource("SurfaceBrush")!).Color);
            panel.BorderBrush.Should().BeAssignableTo<ISolidColorBrush>().Which.Color.Should().Be(((ISolidColorBrush)Resource("LineBrush")!).Color);

            Find<TextBox>(dialog, "NameBox").Text = "name_idx";
            Find<TextBox>(dialog, "ExpressionBox").Text = "$.name ==";
            await dialogModel.SaveCommand.ExecuteAsync(null);
            Dispatcher.UIThread.RunJobs();

            var error = Find<TextBlock>(dialog, "ExpressionErrorText");
            error.IsEffectivelyVisible.Should().BeTrue();
            error.Text.Should().StartWith("The expression is not valid. ");
            error.Foreground.Should().BeAssignableTo<ISolidColorBrush>().Which.Color.Should().Be(((ISolidColorBrush)Resource("SignalFailBrush")!).Color);
            closed.Should().BeFalse();
            saved.Should().BeEmpty();

            Find<TextBox>(dialog, "ExpressionBox").Text = "name";
            Find<CheckBox>(dialog, "UniqueBox").IsChecked = true;
            await dialogModel.SaveCommand.ExecuteAsync(null);
            Dispatcher.UIThread.RunJobs();
            saved.Should().Equal(("name_idx", "$.name", true));
            closed.Should().BeTrue();
        }
        finally
        {
            dialog.Close();
        }
    }

    private MainWindowViewModel Shell() =>
        new([new WorkspaceFeature(), new CollectionBrowserFeature(_dialogs)]);

    // The query bar's parts: shown with the documents only.
    private static Control[] QueryParts(Control view) =>
        [Find<Control>(view, "FilterBox"), Find<Control>(view, "SortBox"), Find<Control>(view, "OrderSwitch")];

    private static async Task<DatabaseService> OpenAsync(MainWindowViewModel shell, ConnectionOptions options)
    {
        await shell.OpenAsync(options);
        Dispatcher.UIThread.RunJobs();
        return shell.Workspace.Databases[^1].Database;
    }

    private static async Task<CollectionBrowserViewModel> OpenBrowserAsync(MainWindowViewModel shell, DatabaseService database, string collection)
    {
        await shell.Sidebar.RunDefaultAsync(CollectionNode(database, collection));
        var browser = shell.Documents.OfType<CollectionBrowserViewModel>().Single();
        await UiWait.UntilAsync(() => browser.CurrentPage is not null);
        return browser;
    }

    private static SidebarNode CollectionNode(DatabaseService database, string collection) =>
        new(SidebarNodeKind.Collection, database, collection);

    private static IAsyncRelayCommand Command(MainWindowViewModel shell, SidebarNode node, string header) =>
        (IAsyncRelayCommand)shell.GetSidebarContext(node).Single(item => item.Header == header).Command!;

    private static T Find<T>(Visual parent, string name)
        where T : Control =>
        parent.GetVisualDescendants().OfType<T>().Single(control => control.Name == name);

    private static object? Resource(string key)
    {
        Application.Current!.TryGetResource(key, ThemeVariant.Light, out var value).Should().BeTrue(key);
        return value;
    }

    /// <summary>People with three documents in one city and a unique name index; orders with one document and a total index.</summary>
    private string CreateDatabase()
    {
        var file = _folder.File("shop.db");
        using var database = new LiteDatabase(file);
        var people = database.GetCollection("people");
        people.Insert(BrowserQueryTests.People(3).Select(person =>
        {
            person["city"] = "Budapest";
            return person;
        }));
        people.EnsureIndex("name_idx", "$.name", unique: true);
        var orders = database.GetCollection("orders");
        orders.Insert(new BsonDocument { ["_id"] = 1, ["total"] = 10 });
        orders.EnsureIndex("total_idx", "$.total");
        return file;
    }
}
