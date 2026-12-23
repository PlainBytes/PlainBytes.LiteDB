using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using AwesomeAssertions;
using CommunityToolkit.Mvvm.Input;
using PlainBytes.LiteDB.Studio.Features;
using PlainBytes.LiteDB.Studio.Features.OpenDatabase;
using PlainBytes.LiteDB.Studio.Features.Workspace;
using PlainBytes.LiteDB.Studio.Services;
using PlainBytes.LiteDB.Studio.Shell;
using PlainBytes.LiteDB.Studio.Shell.Sidebar;
using PlainBytes.LiteDB.Studio.Tests.Services;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Shell.Sidebar;

public sealed class WorkspaceTests : IDisposable
{
    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [AvaloniaFact]
    public async Task Two_databases_open_side_by_side_with_their_own_collections()
    {
        var first = _folder.CreateDatabase("first.db", null, "orders", "customers");
        var second = _folder.CreateDatabase("second.db", null, "notes");
        var shell = new MainWindowViewModel([]);
        IDatabaseOpener opener = shell;
        try
        {
            await opener.OpenAsync(new ConnectionOptions(first));
            await opener.OpenAsync(new ConnectionOptions(second));

            shell.Workspace.Databases.Select(database => database.Name).Should().Equal("first.db", "second.db");
            var (a, b) = (shell.Workspace.Databases[0], shell.Workspace.Databases[1]);
            a.Database.Should().NotBeSameAs(b.Database);
            a.Path.Should().Be(FilePaths.Normalize(first));
            a.Collections.Header.Should().Be("Collections");
            a.SystemCollections.Header.Should().Be("System collections");
            a.Collections.Items.Select(item => item.Name).Should().Equal("customers", "orders");
            b.Collections.Items.Select(item => item.Name).Should().Equal("notes");
            a.SystemCollections.Items.Select(item => item.Name).Should().Contain(["$cols", "$database"]).And.BeInAscendingOrder(StringComparer.Ordinal);
            a.SystemCollections.Items.Should().OnlyContain(item => item.Node.Kind == SidebarNodeKind.SystemCollection);
            a.Collections.Items.Should().OnlyContain(item => item.Node == new SidebarNode(SidebarNodeKind.Collection, a.Database, item.Name));
            a.Marker.Should().BeNull();

            shell.SelectedNode.Should().Be(b.Node);
            shell.Sidebar.SelectedItem.Should().BeSameAs(b);
        }
        finally
        {
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task Encrypted_read_only_and_shared_files_list_their_collections()
    {
        var encrypted = _folder.CreateDatabase("secret.db", "s3cret", "notes");
        var readOnly = _folder.CreateDatabase("readonly.db", null, "items");
        var shared = _folder.CreateDatabase("shared.db", null, "events");
        var shell = new MainWindowViewModel([]);
        try
        {
            await shell.OpenAsync(new ConnectionOptions(encrypted) { Password = "s3cret" });
            await shell.OpenAsync(new ConnectionOptions(readOnly) { ReadOnly = true });
            await shell.OpenAsync(new ConnectionOptions(shared) { Connection = ConnectionType.Shared });

            var databases = shell.Workspace.Databases;
            databases.Select(database => database.Collections.Items.Single().Name).Should().Equal("notes", "items", "events");
            databases.Select(database => database.Marker).Should().Equal(null, "read-only", "shared");
            databases.Should().OnlyContain(database => database.SystemCollections.Items.Count > 0);
        }
        finally
        {
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task A_wrong_password_throws_to_the_caller_and_adds_nothing()
    {
        var filename = _folder.CreateDatabase("secret.db", "s3cret", "notes");
        var shell = new MainWindowViewModel([]);
        try
        {
            var open = () => shell.OpenAsync(new ConnectionOptions(filename) { Password = "wrong" });

            (await open.Should().ThrowAsync<DatabaseOpenException>()).Which.Error.Should().Be(DatabaseOpenError.WrongPassword);
            shell.Workspace.Databases.Should().BeEmpty();
            shell.SelectedNode.Should().BeNull();

            // The failed service released the file.
            await shell.OpenAsync(new ConnectionOptions(filename) { Password = "s3cret" });
            shell.Workspace.Databases.Should().ContainSingle();
        }
        finally
        {
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task Opening_an_open_file_selects_it()
    {
        var first = _folder.CreateDatabase("first.db", null, "orders");
        var second = _folder.CreateDatabase("second.db", null, "notes");
        var shell = new MainWindowViewModel([]);
        try
        {
            await shell.OpenAsync(new ConnectionOptions(first));
            await shell.OpenAsync(new ConnectionOptions(second));

            var sameFile = Path.Combine(Path.GetDirectoryName(first)!, ".", Path.GetFileName(first));
            await shell.OpenAsync(new ConnectionOptions(sameFile));

            shell.Workspace.Databases.Should().HaveCount(2);
            shell.SelectedNode.Should().Be(shell.Workspace.Databases[0].Node);
        }
        finally
        {
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task Opening_an_already_open_file_closes_the_dialog_without_an_error()
    {
        var filename = _folder.CreateDatabase("first.db", null, "orders");
        var shell = new MainWindowViewModel([]);
        var recentFiles = new RecentFilesStore(_folder.File("recent-files.json"));
        try
        {
            await shell.OpenAsync(new ConnectionOptions(filename));
            var dialog = new OpenDatabaseViewModel(shell, recentFiles) { Filename = filename };
            var closed = false;
            dialog.CloseRequested += (_, _) => closed = true;

            await dialog.OpenCommand.ExecuteAsync(null);

            dialog.ErrorMessage.Should().BeNull();
            closed.Should().BeTrue();
            shell.Workspace.Databases.Should().ContainSingle();
        }
        finally
        {
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task Closing_a_database_closes_its_documents_and_releases_the_file()
    {
        var first = _folder.CreateDatabase("first.db", null, "orders");
        var second = _folder.CreateDatabase("second.db", null, "notes");
        var shell = new MainWindowViewModel([new TestFeature(), new WorkspaceFeature()]);
        try
        {
            await shell.OpenAsync(new ConnectionOptions(first));
            await shell.OpenAsync(new ConnectionOptions(second));
            var (a, b) = (shell.Workspace.Databases[0], shell.Workspace.Databases[1]);
            var onFirst = (TestDocumentViewModel)shell.OpenDocument(TestFeature.Kind, a.Collections.Items[0].Node);
            var onSecond = (TestDocumentViewModel)shell.OpenDocument(TestFeature.Kind, b.Node);
            shell.SelectedNode = a.Collections.Items[0].Node;

            var close = shell.GetSidebarContext(a.Node).Single(item => item.Header == WorkspaceFeature.CloseHeader);
            await ((IAsyncRelayCommand)close.Command!).ExecuteAsync(null);

            onFirst.IsDisposed.Should().BeTrue();
            onSecond.IsDisposed.Should().BeFalse();
            shell.Documents.Should().Equal(onSecond);
            shell.Workspace.Databases.Should().Equal(b);
            shell.SelectedNode.Should().BeNull();
            a.Database.IsOpen.Should().BeFalse();
            shell.ErrorBanner.Message.Should().BeNull();

            await using var reopened = new DatabaseService(new ConnectionOptions(first));
            await reopened.OpenAsync();
        }
        finally
        {
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task A_document_that_refuses_cancels_closing_its_database()
    {
        var filename = _folder.CreateDatabase("first.db", null, "orders");
        var feature = new GuardedFeature();
        var shell = new MainWindowViewModel([feature]);
        try
        {
            await shell.OpenAsync(new ConnectionOptions(filename));
            var database = shell.Workspace.Databases.Single();
            var document = (GuardedDocumentViewModel)shell.OpenDocument(GuardedFeature.Kind, database.Node);

            (await shell.CloseDatabaseAsync(database.Database)).Should().BeFalse();

            document.Asked.Should().Be(1);
            shell.Documents.Should().Equal(document);
            shell.Workspace.Databases.Should().Equal(database);
            database.Database.IsOpen.Should().BeTrue();

            document.AllowClose = true;
            (await shell.CloseDatabaseAsync(database.Database)).Should().BeTrue();
            shell.Workspace.Databases.Should().BeEmpty();
            database.Database.IsOpen.Should().BeFalse();
        }
        finally
        {
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task Refresh_reads_the_collections_again_and_keeps_the_items_that_stay()
    {
        var filename = _folder.CreateDatabase("first.db", null, "orders", "zebras");
        var shell = new MainWindowViewModel([new WorkspaceFeature()]);
        try
        {
            await shell.OpenAsync(new ConnectionOptions(filename));
            var database = shell.Workspace.Databases.Single();
            var orders = database.Collections.Items[0];
            shell.SelectedNode = orders.Node;
            await database.Database.Worker.RunAsync(db =>
            {
                db.GetCollection("customers").Insert(new BsonDocument { ["name"] = "Ada" });
                db.DropCollection("zebras");
            });

            var refresh = shell.GetSidebarContext(database.Node).Single(item => item.Header == WorkspaceFeature.RefreshHeader);
            await ((IAsyncRelayCommand)refresh.Command!).ExecuteAsync(null);

            database.Collections.Items.Select(item => item.Name).Should().Equal("customers", "orders");
            database.Collections.Items[1].Should().BeSameAs(orders);
            shell.Sidebar.SelectedItem.Should().BeSameAs(orders);
        }
        finally
        {
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public void The_built_in_items_apply_to_database_nodes_only()
    {
        var shell = new MainWindowViewModel([new WorkspaceFeature()]);
        var database = new DatabaseService(new ConnectionOptions(_folder.File("unopened.db")));

        shell.GetSidebarContext(new SidebarNode(SidebarNodeKind.Database, database)).Select(item => item.Header)
            .Should().Equal(WorkspaceFeature.RefreshHeader, WorkspaceFeature.CloseHeader);
        shell.GetSidebarContext(new SidebarNode(SidebarNodeKind.Collection, database, "orders")).Should().BeEmpty();
        shell.GetSidebarContext(new SidebarNode(SidebarNodeKind.SystemCollection, database, "$cols")).Should().BeEmpty();
    }

    [AvaloniaFact]
    public void The_built_in_feature_is_registered()
    {
        FeatureRegistrations.All.Should().ContainSingle(feature => feature is WorkspaceFeature);
    }

    [AvaloniaFact]
    public async Task Shutdown_disposes_every_service()
    {
        var first = _folder.CreateDatabase("first.db", null, "orders");
        var second = _folder.CreateDatabase("second.db", null, "notes");
        var shell = new MainWindowViewModel([new TestFeature()]);
        await shell.OpenAsync(new ConnectionOptions(first));
        await shell.OpenAsync(new ConnectionOptions(second));
        var services = shell.Workspace.Databases.Select(database => database.Database).ToList();
        var document = (TestDocumentViewModel)shell.OpenDocument(TestFeature.Kind, shell.Workspace.Databases[0].Node);

        await shell.ShutdownAsync();

        document.IsDisposed.Should().BeTrue();
        shell.Documents.Should().BeEmpty();
        shell.Workspace.Databases.Should().BeEmpty();
        services.Should().OnlyContain(service => !service.IsOpen);
        await using var reopened = new DatabaseService(new ConnectionOptions(first));
        await reopened.OpenAsync();
    }

    [AvaloniaFact]
    public async Task Closing_the_window_disposes_every_service_before_it_closes()
    {
        var filename = _folder.CreateDatabase("first.db", null, "orders");
        var shell = new MainWindowViewModel([]);
        var window = new MainWindow { DataContext = shell };
        window.Show();
        try
        {
            await shell.OpenAsync(new ConnectionOptions(filename));
            var service = shell.Workspace.Databases.Single().Database;

            window.Close();
            Dispatcher.UIThread.RunJobs();
            await UiWait.UntilAsync(() => !window.IsVisible);

            service.IsOpen.Should().BeFalse();
            shell.Workspace.Databases.Should().BeEmpty();
        }
        finally
        {
            await shell.ShutdownAsync();
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Shutting_down_while_a_file_opens_cancels_it_silently()
    {
        var filename = _folder.CreateDatabase("first.db", null, "orders");
        var shell = new MainWindowViewModel([]);

        var open = shell.OpenAsync(new ConnectionOptions(filename));
        await shell.ShutdownAsync();
        await open;

        shell.Workspace.Databases.Should().BeEmpty();
        shell.SelectedNode.Should().BeNull();
        await using var reopened = new DatabaseService(new ConnectionOptions(filename));
        await reopened.OpenAsync();
    }

    [AvaloniaFact]
    public async Task A_document_opened_by_instance_closes_with_its_database()
    {
        var filename = _folder.CreateDatabase("first.db", null, "orders");
        var shell = new MainWindowViewModel([]);
        try
        {
            await shell.OpenAsync(new ConnectionOptions(filename));
            var database = shell.Workspace.Databases.Single().Database;
            var document = new DatabaseDocument(database);
            var unrelated = new TestDocumentViewModel(null);
            shell.OpenDocument(document);
            shell.OpenDocument(unrelated);

            (await shell.CloseDatabaseAsync(database)).Should().BeTrue();

            document.IsDisposed.Should().BeTrue();
            shell.Documents.Should().Equal(unrelated);
            database.IsOpen.Should().BeFalse();
        }
        finally
        {
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task Closing_a_database_twice_asks_the_guards_once()
    {
        var filename = _folder.CreateDatabase("first.db", null, "orders");
        var shell = new MainWindowViewModel([]);
        try
        {
            await shell.OpenAsync(new ConnectionOptions(filename));
            var database = shell.Workspace.Databases.Single().Database;
            var answer = new TaskCompletionSource<bool>();
            var document = new GuardedDatabaseDocument(database) { Answer = answer };
            shell.OpenDocument(document);

            var first = shell.CloseDatabaseAsync(database);
            var second = shell.CloseDatabaseAsync(database);

            second.Should().BeSameAs(first);
            document.Asked.Should().Be(1);
            answer.SetResult(true);
            (await first).Should().BeTrue();
            document.Asked.Should().Be(1);
            database.IsOpen.Should().BeFalse();
        }
        finally
        {
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task No_document_of_a_closing_database_opens()
    {
        var filename = _folder.CreateDatabase("first.db", null, "orders");
        var other = _folder.CreateDatabase("second.db", null, "notes");
        var shell = new MainWindowViewModel([new TestFeature()]);
        try
        {
            await shell.OpenAsync(new ConnectionOptions(filename));
            await shell.OpenAsync(new ConnectionOptions(other));
            var (database, otherNode) = (shell.Workspace.Databases[0], shell.Workspace.Databases[1]);
            var answer = new TaskCompletionSource<bool>();
            var guarded = new GuardedDatabaseDocument(database.Database) { Answer = answer };
            shell.OpenDocument(guarded);
            var closing = shell.CloseDatabaseAsync(database.Database);

            var late = new DatabaseDocument(database.Database);
            shell.OpenDocument(late);
            shell.Documents.Should().NotContain(late);
            shell.ErrorBanner.Message.Should().Be(MainWindowViewModel.DatabaseClosingMessage);

            shell.ErrorBanner.DismissCommand.Execute(null);
            var byKind = () => shell.OpenDocument(TestFeature.Kind, database.Node);
            byKind.Should().Throw<InvalidOperationException>().WithMessage(MainWindowViewModel.DatabaseClosingMessage);
            shell.ErrorBanner.Message.Should().Be(MainWindowViewModel.DatabaseClosingMessage);
            shell.Documents.Should().Equal(guarded);

            var elsewhere = shell.OpenDocument(TestFeature.Kind, otherNode.Node);

            answer.SetResult(true);
            (await closing).Should().BeTrue();
            shell.Documents.Should().Equal(elsewhere);
        }
        finally
        {
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task Documents_that_appear_while_the_guards_answer_close_too()
    {
        var filename = _folder.CreateDatabase("first.db", null, "orders");
        var shell = new MainWindowViewModel([]);
        try
        {
            await shell.OpenAsync(new ConnectionOptions(filename));
            var database = shell.Workspace.Databases.Single().Database;
            var answer = new TaskCompletionSource<bool>();
            shell.OpenDocument(new GuardedDatabaseDocument(database) { Answer = answer });
            var closing = shell.CloseDatabaseAsync(database);

            // Past the shell, straight into the host.
            var added = new DatabaseDocument(database);
            shell.DocumentHost.Open(added);
            answer.SetResult(true);

            (await closing).Should().BeTrue();
            added.IsDisposed.Should().BeTrue();
            shell.Documents.Should().BeEmpty();
            database.IsOpen.Should().BeFalse();
        }
        finally
        {
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task A_document_that_throws_while_it_closes_does_not_stop_the_close()
    {
        var filename = _folder.CreateDatabase("first.db", null, "orders");
        var shell = new MainWindowViewModel([]);
        try
        {
            await shell.OpenAsync(new ConnectionOptions(filename));
            var database = shell.Workspace.Databases.Single().Database;
            shell.OpenDocument(new DatabaseDocument(database) { DisposeError = new InvalidOperationException("The dispose failed.") });
            var second = new DatabaseDocument(database);
            shell.OpenDocument(second);

            var close = () => shell.CloseDatabaseAsync(database);

            await close.Should().ThrowAsync<InvalidOperationException>().WithMessage("The dispose failed.");
            second.IsDisposed.Should().BeTrue();
            shell.Documents.Should().BeEmpty();
            shell.Workspace.Databases.Should().BeEmpty();
            database.IsOpen.Should().BeFalse();
        }
        finally
        {
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task Nothing_opens_once_the_shutdown_has_started()
    {
        var filename = _folder.CreateDatabase("first.db", null, "orders");
        var shell = new MainWindowViewModel([new TestFeature()]);

        await shell.ShutdownAsync();
        await shell.OpenAsync(new ConnectionOptions(filename));
        shell.OpenDocument(new TestDocumentViewModel(null));
        var byKind = () => shell.OpenDocument(TestFeature.Kind);

        byKind.Should().Throw<InvalidOperationException>().WithMessage(MainWindowViewModel.ShuttingDownMessage);
        shell.Workspace.Databases.Should().BeEmpty();
        shell.Documents.Should().BeEmpty();
        shell.ErrorBanner.Message.Should().Be(MainWindowViewModel.ShuttingDownMessage);
    }

    [AvaloniaFact]
    public async Task A_slow_shutdown_offers_to_quit_at_once()
    {
        var filename = _folder.CreateDatabase("first.db", null, "orders");
        var shell = new MainWindowViewModel([]);
        var window = new MainWindow { DataContext = shell };
        using var gate = new ManualResetEventSlim();
        Task? blocked = null;
        window.Show();
        try
        {
            await shell.OpenAsync(new ConnectionOptions(filename));
            blocked = shell.Workspace.Databases.Single().Database.Worker.RunAsync(() => gate.Wait());

            window.Close();
            await UiWait.UntilAsync(() => shell.ErrorBanner.Message == MainWindow.SlowShutdownMessage);
            window.IsVisible.Should().BeTrue();

            window.Close();
            Dispatcher.UIThread.RunJobs();

            window.IsVisible.Should().BeFalse();
        }
        finally
        {
            gate.Set();
            if (blocked is not null)
            {
                await blocked;
            }

            await shell.ShutdownAsync();
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task No_database_work_runs_on_the_UI_thread()
    {
        var filename = _folder.CreateDatabase("first.db", null, "orders");
        var shell = new MainWindowViewModel([new WorkspaceFeature()]);
        try
        {
            Dispatcher.UIThread.CheckAccess().Should().BeTrue();
            var uiThread = Environment.CurrentManagedThreadId;

            await shell.OpenAsync(new ConnectionOptions(filename));
            var database = shell.Workspace.Databases.Single();
            await shell.RefreshDatabaseAsync(database.Database);
            var workerThread = await database.Database.Worker.RunAsync(() => Environment.CurrentManagedThreadId);

            database.Database.Worker.ManagedThreadId.Should().NotBe(uiThread);
            workerThread.Should().NotBe(uiThread);
        }
        finally
        {
            await shell.ShutdownAsync();
        }
    }

    private class DatabaseDocument(DatabaseService database) : IDocument, IDatabaseDocument, IDisposable
    {
        public DatabaseService Database { get; } = database;

        public string Title => "Database document";

        public bool IsDisposed { get; private set; }

        public Exception? DisposeError { get; init; }

        public void Dispose()
        {
            IsDisposed = true;
            if (DisposeError is not null)
            {
                throw DisposeError;
            }
        }
    }

    private sealed class GuardedDatabaseDocument(DatabaseService database) : DatabaseDocument(database), ICloseGuard
    {
        public TaskCompletionSource<bool>? Answer { get; init; }

        public int Asked { get; private set; }

        public Task<bool> CanCloseAsync()
        {
            Asked++;
            return Answer?.Task ?? Task.FromResult(true);
        }
    }

    private sealed class GuardedFeature : IStudioFeature
    {
        public const string Kind = "guarded";

        public void Register(IStudioRegistrar registrar) => registrar.AddDocument(Kind, _ => new GuardedDocumentViewModel());
    }
}
