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
using PlainBytes.LiteDB.Studio.Features.CollectionBrowser;
using PlainBytes.LiteDB.Studio.Features.Workspace;
using PlainBytes.LiteDB.Studio.Services;
using PlainBytes.LiteDB.Studio.Shell;
using PlainBytes.LiteDB.Studio.Tests.Services;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Features.CollectionBrowser;

public sealed class CollectionCommandsTests : IDisposable
{
    private readonly TempFolder _folder = new();
    private readonly FakeBrowserDialogs _dialogs = new();

    public void Dispose() => _folder.Dispose();

    [Theory]
    [InlineData("people", null)]
    [InlineData("_people2", null)]
    [InlineData("a$b", null)]
    [InlineData("Ünïcode", null)]
    [InlineData("", NameDialogViewModel.EmptyMessage)]
    [InlineData("   ", NameDialogViewModel.EmptyMessage)]
    [InlineData("2people", NameDialogViewModel.FirstCharMessage)]
    [InlineData("$people", NameDialogViewModel.FirstCharMessage)]
    [InlineData("my people", NameDialogViewModel.CharsMessage)]
    [InlineData("people-2", NameDialogViewModel.CharsMessage)]
    [InlineData("-people", NameDialogViewModel.CharsMessage)]
    [InlineData(" people", NameDialogViewModel.CharsMessage)]
    [InlineData("people ", NameDialogViewModel.CharsMessage)]
    public void Check_follows_the_engine_s_collection_name_rules(string name, string? message) =>
        NameDialogViewModel.Check(name).Should().Be(message);

    [AvaloniaFact]
    public async Task The_sidebar_offers_the_commands_and_disables_them_on_a_read_only_database()
    {
        var file = CreateDatabase();
        var shell = Shell();
        var window = new MainWindow { DataContext = shell };
        window.Show();
        try
        {
            var writable = await OpenAsync(shell, new ConnectionOptions(file));
            Headers(shell, DatabaseNode(writable)).Should().Contain(CollectionCommands.CreateHeader);
            Headers(shell, CollectionNode(writable, "people")).Should().Equal(
                CollectionBrowserFeature.OpenHeader, CollectionCommands.RenameHeader, CollectionCommands.DropHeader);
            CollectionCommands.CreateHeader.Should().Be("Create collection…");
            Command(shell, DatabaseNode(writable), CollectionCommands.CreateHeader).CanExecute(null).Should().BeTrue();
            Command(shell, CollectionNode(writable, "people"), CollectionCommands.RenameHeader).CanExecute(null).Should().BeTrue();
            Command(shell, CollectionNode(writable, "people"), CollectionCommands.DropHeader).CanExecute(null).Should().BeTrue();
            (await shell.CloseDatabaseAsync(writable)).Should().BeTrue();

            var readOnly = await OpenAsync(shell, new ConnectionOptions(file) { ReadOnly = true });
            Command(shell, DatabaseNode(readOnly), CollectionCommands.CreateHeader).CanExecute(null).Should().BeFalse();
            Command(shell, CollectionNode(readOnly, "people"), CollectionCommands.RenameHeader).CanExecute(null).Should().BeFalse();
            Command(shell, CollectionNode(readOnly, "people"), CollectionCommands.DropHeader).CanExecute(null).Should().BeFalse();

            await new CollectionCommands(_dialogs).CreateAsync(new StudioContext(shell, DatabaseNode(readOnly)));
            await new CollectionCommands(_dialogs).DropAsync(new StudioContext(shell, CollectionNode(readOnly, "people")));
            _dialogs.NameDialogs.Should().BeEmpty();
            _dialogs.Confirms.Should().BeEmpty();
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }

        using var reopened = new LiteDatabase(file);
        reopened.GetCollectionNames().Should().BeEquivalentTo("people", "orders");
    }

    [AvaloniaFact]
    public async Task Create_refuses_invalid_and_taken_names_in_words_then_creates_an_empty_collection()
    {
        var file = CreateDatabase();
        var shell = Shell();
        var window = new MainWindow { DataContext = shell };
        window.Show();
        try
        {
            var database = await OpenAsync(shell, new ConnectionOptions(file));
            foreach (var name in new[] { "", "2nd", "$system", "my items", "people", "PEOPLE", "items" })
            {
                _dialogs.Names.Enqueue(name);
            }

            await Run(shell, DatabaseNode(database), CollectionCommands.CreateHeader);

            var dialog = _dialogs.NameDialogs.Should().ContainSingle().Subject;
            dialog.Title.Should().Be("Create collection");
            dialog.ActionText.Should().Be("Create collection");
            dialog.IsSaved.Should().BeTrue();
            _dialogs.NameErrors.Should().Equal(
                NameDialogViewModel.EmptyMessage,
                NameDialogViewModel.FirstCharMessage,
                NameDialogViewModel.FirstCharMessage,
                NameDialogViewModel.CharsMessage,
                CollectionCommands.TakenMessage("people"),
                CollectionCommands.TakenMessage("PEOPLE"));
            await UiWait.UntilAsync(() => shell.Workspace.Find(CollectionNode(database, "items")) is not null);
            (await database.Worker.RunAsync(db => db.GetCollection("items").Count())).Should().Be(0);
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }

        using var reopened = new LiteDatabase(file);
        reopened.GetCollectionNames().Should().BeEquivalentTo("people", "orders", "items");
        reopened.GetCollection("items").Count().Should().Be(0);
        reopened.GetCollection("people").Count().Should().Be(3);
    }

    [AvaloniaFact]
    public async Task Create_shows_an_engine_error_in_words_and_keeps_the_dialog_open()
    {
        var file = CreateDatabase();
        var shell = Shell();
        var window = new MainWindow { DataContext = shell };
        window.Show();
        try
        {
            var database = await OpenAsync(shell, new ConnectionOptions(file));
            // Too long to fit in the file's header: only the engine knows.
            var tooLong = new string('a', 9000);
            _dialogs.Names.Enqueue(tooLong);

            await Run(shell, DatabaseNode(database), CollectionCommands.CreateHeader);

            _dialogs.NameDialogs.Single().IsSaved.Should().BeFalse();
            _dialogs.NameErrors.Should().ContainSingle()
                .Which.Should().StartWith($"The collection {tooLong} could not be created. ");

            // The transaction ended: the database still takes writes.
            _dialogs.Names.Enqueue("items");
            await Run(shell, DatabaseNode(database), CollectionCommands.CreateHeader);
            _dialogs.NameDialogs[1].IsSaved.Should().BeTrue();
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }

        using var reopened = new LiteDatabase(file);
        reopened.GetCollectionNames().Should().BeEquivalentTo("people", "orders", "items");
    }

    [AvaloniaFact]
    public async Task Rename_refuses_the_same_and_taken_names_then_renames_and_repoints_the_open_tab()
    {
        var file = CreateDatabase();
        var shell = Shell();
        var window = new MainWindow { DataContext = shell };
        window.Show();
        try
        {
            var database = await OpenAsync(shell, new ConnectionOptions(file));
            var browser = await OpenBrowserAsync(shell, database, "people");
            foreach (var name in new[] { "people", "People", "orders", "bad name", "staff" })
            {
                _dialogs.Names.Enqueue(name);
            }

            await Run(shell, CollectionNode(database, "people"), CollectionCommands.RenameHeader);

            var dialog = _dialogs.NameDialogs.Single();
            dialog.Title.Should().Be("Rename collection people");
            dialog.ActionText.Should().Be("Rename collection");
            dialog.IsSaved.Should().BeTrue();
            _dialogs.NameErrors.Should().Equal(
                CollectionCommands.SameNameMessage("people"),
                CollectionCommands.SameNameMessage("people"),
                CollectionCommands.TakenMessage("orders"),
                NameDialogViewModel.CharsMessage);

            shell.Documents.Should().ContainSingle().Which.Should().BeSameAs(browser);
            browser.Title.Should().Be("staff");
            browser.Collection.Should().Be("staff");
            browser.Node.Should().Be(CollectionNode(database, "staff"));
            await browser.RefreshCommand.ExecuteAsync(null);
            browser.Error.Should().BeNull();
            browser.Results.Count.Should().Be(3);

            await UiWait.UntilAsync(() => shell.Workspace.Find(CollectionNode(database, "staff")) is not null);
            shell.Workspace.Find(CollectionNode(database, "people")).Should().BeNull();

            // Opening the renamed node activates the same tab.
            await shell.Sidebar.RunDefaultAsync(CollectionNode(database, "staff"));
            shell.Documents.Should().ContainSingle();
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }

        using var reopened = new LiteDatabase(file);
        reopened.GetCollectionNames().Should().BeEquivalentTo("staff", "orders");
        reopened.GetCollection("staff").Count().Should().Be(3);
    }

    [AvaloniaFact]
    public async Task Drop_asks_first_with_the_name_and_count_then_drops_and_closes_the_tab()
    {
        var file = CreateDatabase();
        var shell = Shell();
        var window = new MainWindow { DataContext = shell };
        window.Show();
        try
        {
            var database = await OpenAsync(shell, new ConnectionOptions(file));
            var browser = await OpenBrowserAsync(shell, database, "people");

            _dialogs.Confirm = false;
            await Run(shell, CollectionNode(database, "people"), CollectionCommands.DropHeader);
            var request = _dialogs.Confirms.Should().ContainSingle().Subject;
            request.Title.Should().Be("Drop collection");
            request.Message.Should().Be("Drop the collection people and its 3 documents? This can't be undone.");
            request.ActionText.Should().Be("Drop collection");
            shell.Documents.Should().Contain(browser);
            (await database.Worker.RunAsync(db => db.CollectionExists("people"))).Should().BeTrue();

            _dialogs.Confirm = true;
            await Run(shell, CollectionNode(database, "people"), CollectionCommands.DropHeader);

            shell.Documents.Should().NotContain(browser);
            await UiWait.UntilAsync(() => shell.Workspace.Find(CollectionNode(database, "people")) is null);
            shell.Workspace.Find(CollectionNode(database, "orders")).Should().NotBeNull();
            shell.ErrorBanner.Message.Should().BeNull();
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }

        using var reopened = new LiteDatabase(file);
        reopened.GetCollectionNames().Should().BeEquivalentTo("orders");
    }

    [AvaloniaFact]
    public async Task A_name_with_spaces_around_it_is_refused_with_the_characters_message_not_trimmed()
    {
        var saved = new List<string>();
        var dialog = new NameDialogViewModel("Create collection", "Create collection", "", name =>
        {
            saved.Add(name);
            return Task.FromResult<string?>(null);
        });

        dialog.Name = " items ";
        await dialog.SaveCommand.ExecuteAsync(null);

        dialog.Error.Should().Be(NameDialogViewModel.CharsMessage);
        dialog.IsSaved.Should().BeFalse();
        saved.Should().BeEmpty();
    }

    [AvaloniaFact]
    public async Task A_rename_refused_because_the_collection_is_gone_reads_the_sidebar_again_when_the_dialog_closes()
    {
        var file = CreateDatabase();
        var shell = Shell();
        var window = new MainWindow { DataContext = shell };
        window.Show();
        try
        {
            var database = await OpenAsync(shell, new ConnectionOptions(file));
            shell.Workspace.Find(CollectionNode(database, "orders")).Should().NotBeNull();
            await database.Worker.RunAsync(db => db.DropCollection("orders"));
            _dialogs.Names.Enqueue("sales");

            await Run(shell, CollectionNode(database, "orders"), CollectionCommands.RenameHeader);

            _dialogs.NameErrors.Should().Equal(CollectionCommands.GoneMessage("orders"));
            _dialogs.NameDialogs.Single().IsSaved.Should().BeFalse();
            await UiWait.UntilAsync(() => shell.Workspace.Find(CollectionNode(database, "orders")) is null);
            shell.Workspace.Find(CollectionNode(database, "people")).Should().NotBeNull();
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }

        using var reopened = new LiteDatabase(file);
        reopened.GetCollectionNames().Should().BeEquivalentTo("people");
    }

    [AvaloniaFact]
    public async Task Opening_a_collection_by_another_letter_case_activates_its_open_tab()
    {
        var file = CreateDatabase();
        var shell = Shell();
        var window = new MainWindow { DataContext = shell };
        window.Show();
        try
        {
            var database = await OpenAsync(shell, new ConnectionOptions(file));
            var browser = await OpenBrowserAsync(shell, database, "people");

            await CollectionBrowserFeature.OpenAsync(new StudioContext(shell, CollectionNode(database, "PEOPLE")), _dialogs);
            Dispatcher.UIThread.RunJobs();

            shell.Documents.Should().ContainSingle().Which.Should().BeSameAs(browser);
            shell.ActiveDocument.Should().BeSameAs(browser);
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [Theory]
    [InlineData(0, "Drop the collection people? It holds no documents. This can't be undone.")]
    [InlineData(1, "Drop the collection people and its 1 document? This can't be undone.")]
    [InlineData(1234, "Drop the collection people and its 1,234 documents? This can't be undone.")]
    public void The_drop_question_names_the_collection_and_its_count(long count, string message) =>
        CollectionCommands.DropMessage("people", count).Should().Be(message);

    [AvaloniaFact]
    public async Task Dropping_a_collection_that_is_gone_says_so_in_words()
    {
        var file = CreateDatabase();
        var shell = Shell();
        var window = new MainWindow { DataContext = shell };
        window.Show();
        try
        {
            var database = await OpenAsync(shell, new ConnectionOptions(file));
            await database.Worker.RunAsync(db => db.DropCollection("orders"));

            await Run(shell, CollectionNode(database, "orders"), CollectionCommands.DropHeader);

            _dialogs.Confirms.Single().Message.Should().Contain("orders");
            shell.ErrorBanner.Message.Should().Be(CollectionCommands.GoneMessage("orders"));
            await UiWait.UntilAsync(() => shell.Workspace.Find(CollectionNode(database, "orders")) is null);
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }

        using var reopened = new LiteDatabase(file);
        reopened.GetCollectionNames().Should().BeEquivalentTo("people");
    }

    [AvaloniaFact]
    public async Task The_name_dialog_is_a_surface_panel_that_shows_a_refusal_in_signal_fail_and_stays_open()
    {
        var saved = new List<string>();
        var dialogModel = new NameDialogViewModel("Rename collection people", "Rename collection", "people", name =>
        {
            saved.Add(name);
            return Task.FromResult<string?>(null);
        });
        var dialog = new NameDialog { DataContext = dialogModel };
        var closed = false;
        dialog.Closed += (_, _) => closed = true;
        dialog.Show();
        try
        {
            dialog.Title.Should().Be("Rename collection people");
            Find<TextBox>(dialog, "NameBox").Text.Should().Be("people");
            Find<Button>(dialog, "SaveButton").Content.Should().Be("Rename collection");
            Find<Button>(dialog, "CancelButton").Content.Should().Be("Cancel");
            Find<TextBlock>(dialog, "ErrorText").IsVisible.Should().BeFalse();
            var panel = dialog.GetVisualDescendants().OfType<Border>().First(border => border.Classes.Contains("dialog"));
            panel.BorderThickness.Should().Be(new Thickness(1));
            panel.Background.Should().BeAssignableTo<ISolidColorBrush>().Which.Color.Should().Be(((ISolidColorBrush)Resource("SurfaceBrush")!).Color);
            panel.BorderBrush.Should().BeAssignableTo<ISolidColorBrush>().Which.Color.Should().Be(((ISolidColorBrush)Resource("LineBrush")!).Color);

            Find<TextBox>(dialog, "NameBox").Text = "my people";
            await dialogModel.SaveCommand.ExecuteAsync(null);
            Dispatcher.UIThread.RunJobs();

            var error = Find<TextBlock>(dialog, "ErrorText");
            error.IsEffectivelyVisible.Should().BeTrue();
            error.Text.Should().Be(NameDialogViewModel.CharsMessage);
            error.Foreground.Should().BeAssignableTo<ISolidColorBrush>().Which.Color.Should().Be(((ISolidColorBrush)Resource("SignalFailBrush")!).Color);
            closed.Should().BeFalse();
            saved.Should().BeEmpty();

            Find<TextBox>(dialog, "NameBox").Text = "staff";
            await dialogModel.SaveCommand.ExecuteAsync(null);
            Dispatcher.UIThread.RunJobs();
            saved.Should().Equal("staff");
            closed.Should().BeTrue();
        }
        finally
        {
            dialog.Close();
        }
    }

    private MainWindowViewModel Shell() =>
        new([new WorkspaceFeature(), new CollectionBrowserFeature(_dialogs)]);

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

    private static SidebarNode DatabaseNode(DatabaseService database) => new(SidebarNodeKind.Database, database);

    private static SidebarNode CollectionNode(DatabaseService database, string collection) =>
        new(SidebarNodeKind.Collection, database, collection);

    private static List<string> Headers(MainWindowViewModel shell, SidebarNode node) =>
        shell.GetSidebarContext(node).Select(item => item.Header).ToList();

    private static IAsyncRelayCommand Command(MainWindowViewModel shell, SidebarNode node, string header) =>
        (IAsyncRelayCommand)shell.GetSidebarContext(node).Single(item => item.Header == header).Command!;

    private static async Task Run(MainWindowViewModel shell, SidebarNode node, string header)
    {
        await Command(shell, node, header).ExecuteAsync(null);
        Dispatcher.UIThread.RunJobs();
    }

    private static T Find<T>(Window window, string name)
        where T : Control =>
        window.GetVisualDescendants().OfType<T>().Single(control => control.Name == name);

    private static object? Resource(string key)
    {
        Application.Current!.TryGetResource(key, ThemeVariant.Light, out var value).Should().BeTrue(key);
        return value;
    }

    /// <summary>People with three documents, and orders with one.</summary>
    private string CreateDatabase()
    {
        var file = _folder.File("shop.db");
        using var database = new LiteDatabase(file);
        database.GetCollection("people").Insert(BrowserQueryTests.People(3));
        database.GetCollection("orders").Insert(new BsonDocument { ["_id"] = 1, ["total"] = 10 });
        return file;
    }
}
