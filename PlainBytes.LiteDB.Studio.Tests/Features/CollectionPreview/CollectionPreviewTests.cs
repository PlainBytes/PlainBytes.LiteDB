using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AwesomeAssertions;
using PlainBytes.LiteDB.Studio.Controls.DocumentResults;
using PlainBytes.LiteDB.Studio.Features;
using PlainBytes.LiteDB.Studio.Features.CollectionPreview;
using PlainBytes.LiteDB.Studio.Features.Workspace;
using PlainBytes.LiteDB.Studio.Services;
using PlainBytes.LiteDB.Studio.Shell;
using PlainBytes.LiteDB.Studio.Shell.Sidebar;
using PlainBytes.LiteDB.Studio.Tests.Services;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Features.CollectionPreview;

public sealed class CollectionPreviewTests : IDisposable
{
    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [AvaloniaFact]
    public async Task Double_clicking_a_collection_opens_its_first_100_documents_once()
    {
        var file = CreateDatabase("orders.db", 150);
        var shell = new MainWindowViewModel([new WorkspaceFeature(), new CollectionPreviewFeature()]);
        var window = new MainWindow { DataContext = shell };
        window.Show();
        try
        {
            await shell.OpenAsync(new ConnectionOptions(file));
            Dispatcher.UIThread.RunJobs();

            DoubleClick(window, "orders");
            var preview = shell.Documents.Should().ContainSingle().Which.Should().BeOfType<CollectionPreviewViewModel>().Subject;
            await UiWait.UntilAsync(() => preview.IsLoaded);

            preview.Title.Should().Be("orders");
            preview.Results.Count.Should().Be(CollectionPreviewViewModel.Limit);
            preview.Results.Columns.Should().Equal("_id", "n", "name");
            shell.ActiveDocument.Should().BeSameAs(preview);
            shell.SelectedNode.Should().Be(preview.Node);

            var view = window.GetVisualDescendants().OfType<CollectionPreviewView>().Single();
            view.GetVisualDescendants().OfType<DocumentResultsView>().Should().ContainSingle();
            view.GetVisualDescendants().OfType<TextBlock>().Should().Contain(text => text.Text == "First 100 documents" && text.IsEffectivelyVisible);

            DoubleClick(window, "orders");
            Dispatcher.UIThread.RunJobs();
            shell.Documents.Should().ContainSingle().Which.Should().BeSameAs(preview);

            (await shell.CloseDatabaseAsync(preview.Database)).Should().BeTrue();
            shell.Documents.Should().BeEmpty();
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task Double_clicking_a_system_collection_opens_it()
    {
        var file = CreateDatabase("orders.db", 1);
        var shell = new MainWindowViewModel([new WorkspaceFeature(), new CollectionPreviewFeature()]);
        var window = new MainWindow { DataContext = shell };
        window.Show();
        try
        {
            await shell.OpenAsync(new ConnectionOptions(file));
            shell.Workspace.Databases[0].SystemCollections.IsExpanded = true;
            Dispatcher.UIThread.RunJobs();

            DoubleClick(window, "$cols");
            var preview = shell.Documents.OfType<CollectionPreviewViewModel>().Should().ContainSingle().Subject;
            await UiWait.UntilAsync(() => preview.IsLoaded);

            preview.Node.Kind.Should().Be(SidebarNodeKind.SystemCollection);
            preview.Results.Columns.Should().Contain(["name", "type"]);
            preview.Results.Values.Should().Contain(value => value.AsDocument["name"] == "orders");

            DoubleClick(window, "$cols");
            shell.Documents.Should().ContainSingle();
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaTheory]
    [InlineData("$cols")]
    [InlineData("$database")]
    [InlineData("$indexes")]
    [InlineData("$transactions")]
    [InlineData("$snapshots")]
    [InlineData("$open_cursors")]
    [InlineData("$dump")]
    [InlineData("$page_list")]
    public async Task System_collections_without_parameters_load(string name)
    {
        await using var database = await OpenAsync(CreateDatabase("system.db", 3));
        var preview = new CollectionPreviewViewModel(new SidebarNode(SidebarNodeKind.SystemCollection, database, name));

        await preview.LoadAsync();

        preview.Error.Should().BeNull();
        preview.IsLoaded.Should().BeTrue();
        preview.Results.Count.Should().BeGreaterThan(0).And.BeLessThanOrEqualTo(CollectionPreviewViewModel.Limit);
    }

    [AvaloniaFact]
    public async Task A_failed_load_shows_an_error_in_words()
    {
        var file = CreateDatabase("orders.db", 1);
        var shell = new MainWindowViewModel([new WorkspaceFeature(), new CollectionPreviewFeature()]);
        var window = new MainWindow { DataContext = shell };
        window.Show();
        try
        {
            await shell.OpenAsync(new ConnectionOptions(file));
            var node = new SidebarNode(SidebarNodeKind.SystemCollection, shell.Workspace.Databases[0].Database, "$file");

            await shell.GetSidebarContext(node).Single(item => item.Header == CollectionPreviewFeature.OpenHeader)
                .Command.Should().BeAssignableTo<CommunityToolkit.Mvvm.Input.IAsyncRelayCommand>().Subject.ExecuteAsync(null);
            Dispatcher.UIThread.RunJobs();

            var preview = shell.Documents.OfType<CollectionPreviewViewModel>().Single();
            preview.HasError.Should().BeTrue();
            preview.IsLoaded.Should().BeFalse();
            preview.Error.Should().StartWith("The documents of $file could not be loaded.");
            var view = window.GetVisualDescendants().OfType<CollectionPreviewView>().Single();
            view.GetVisualDescendants().OfType<TextBlock>()
                .Should().Contain(text => text.Text == preview.Error && text.IsEffectivelyVisible && text.Classes.Contains("error"));
            shell.ErrorBanner.IsVisible.Should().BeFalse();
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task The_load_runs_on_the_database_worker_and_shows_its_state()
    {
        var file = CreateDatabase("orders.db", 5);
        var shell = new MainWindowViewModel([new WorkspaceFeature(), new CollectionPreviewFeature()]);
        var window = new MainWindow { DataContext = shell };
        window.Show();
        using var gate = new ManualResetEventSlim();
        Task? blocker = null;
        try
        {
            await shell.OpenAsync(new ConnectionOptions(file));
            var database = shell.Workspace.Databases[0].Database;

            // Hold the worker: a load that ran on the UI thread would finish anyway.
            blocker = database.Worker.RunAsync(() => gate.Wait());
            var opening = shell.Sidebar.RunDefaultAsync(new SidebarNode(SidebarNodeKind.Collection, database, "orders"));
            Dispatcher.UIThread.RunJobs();

            var preview = shell.Documents.OfType<CollectionPreviewViewModel>().Single();
            preview.IsLoading.Should().BeTrue();
            opening.IsCompleted.Should().BeFalse();
            var view = window.GetVisualDescendants().OfType<CollectionPreviewView>().Single();
            view.GetVisualDescendants().OfType<TextBlock>()
                .Should().Contain(text => text.Text == "Loading the first 100 documents" && text.IsEffectivelyVisible);

            gate.Set();
            (await opening).Should().BeTrue();

            preview.IsLoaded.Should().BeTrue();
            preview.Results.Count.Should().Be(5);
        }
        finally
        {
            gate.Set();
            if (blocker is not null)
            {
                await blocker;
            }

            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task The_context_entry_applies_to_collections_and_is_their_default()
    {
        var shell = new MainWindowViewModel([new WorkspaceFeature(), new CollectionPreviewFeature()]);
        await using var database = new DatabaseService(new ConnectionOptions(_folder.File("unopened.db")));
        var collection = new SidebarNode(SidebarNodeKind.Collection, database, "orders");
        var system = new SidebarNode(SidebarNodeKind.SystemCollection, database, "$cols");
        var databaseNode = new SidebarNode(SidebarNodeKind.Database, database);

        shell.GetSidebarContext(collection).Select(item => item.Header).Should().Equal(CollectionPreviewFeature.OpenHeader);
        shell.GetSidebarContext(system).Select(item => item.Header).Should().Equal(CollectionPreviewFeature.OpenHeader);
        shell.GetSidebarContext(databaseNode).Select(item => item.Header).Should().NotContain(CollectionPreviewFeature.OpenHeader);

        shell.GetSidebarDefault(collection).Should().NotBeNull();
        shell.GetSidebarDefault(system).Should().NotBeNull();
        shell.GetSidebarDefault(databaseNode).Should().BeNull();
        shell.Registry.SidebarContexts.Single(item => item.Header == CollectionPreviewFeature.OpenHeader).IsDefault.Should().BeTrue();
        FeatureRegistrations.All.Should().ContainSingle(feature => feature is CollectionPreviewFeature);
    }

    [AvaloniaFact]
    public async Task The_first_default_that_can_execute_runs()
    {
        var calls = new List<string>();
        var shell = new MainWindowViewModel([new DefaultsFeature(calls)]);
        await using var database = new DatabaseService(new ConnectionOptions(_folder.File("unopened.db")));

        (await shell.Sidebar.RunDefaultAsync(new SidebarNode(SidebarNodeKind.Collection, database, "orders"))).Should().BeTrue();
        (await shell.Sidebar.RunDefaultAsync(new SidebarNode(SidebarNodeKind.Database, database))).Should().BeFalse();

        calls.Should().Equal("second");
    }

    [AvaloniaFact]
    public async Task Enter_on_a_selected_collection_runs_its_default()
    {
        var file = CreateDatabase("orders.db", 1);
        var shell = new MainWindowViewModel([new WorkspaceFeature(), new CollectionPreviewFeature()]);
        var window = new MainWindow { DataContext = shell };
        window.Show();
        try
        {
            await shell.OpenAsync(new ConnectionOptions(file));
            Dispatcher.UIThread.RunJobs();
            shell.SelectedNode = shell.Workspace.Databases[0].Collections.Items[0].Node;
            Dispatcher.UIThread.RunJobs();

            var item = FindItem(window, "orders");
            item.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter, Source = item });

            var preview = shell.Documents.OfType<CollectionPreviewViewModel>().Should().ContainSingle().Subject;
            await UiWait.UntilAsync(() => preview.IsLoaded);
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    private string CreateDatabase(string name, int count)
    {
        var file = _folder.File(name);
        using var database = new LiteDatabase(file);
        var orders = database.GetCollection("orders");
        orders.Insert(Enumerable.Range(1, count).Select(i => new BsonDocument { ["_id"] = i, ["n"] = i, ["name"] = $"order {i}" }));
        return file;
    }

    private static async Task<DatabaseService> OpenAsync(string file)
    {
        var database = new DatabaseService(new ConnectionOptions(file));
        await database.OpenAsync();
        return database;
    }

    private static TreeViewItem FindItem(Window window, string name) =>
        window.GetVisualDescendants().OfType<TreeViewItem>()
            .First(item => item.DataContext is CollectionNodeViewModel collection && collection.Name == name);

    /// <summary>Double-clicks the sidebar item of the collection, on its text.</summary>
    private static void DoubleClick(Window window, string name)
    {
        var text = FindItem(window, name).GetVisualDescendants().OfType<TextBlock>().First(text => text.Text == name);
        var pointer = new Pointer(Pointer.GetNextFreeId(), PointerType.Mouse, isPrimary: true);
        var press = new PointerEventArgs(InputElement.PointerPressedEvent, text, pointer, window, default, 0, PointerPointProperties.None, KeyModifiers.None);
        text.RaiseEvent(new TappedEventArgs(InputElement.DoubleTappedEvent, press));
        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>Two default actions on collections: the first can't execute, so the second runs.</summary>
    private sealed class DefaultsFeature(List<string> calls) : IStudioFeature
    {
        public void Register(IStudioRegistrar registrar)
        {
            registrar.AddSidebarContext(node => node.Kind == SidebarNodeKind.Collection, "Not now", _ =>
            {
                calls.Add("first");
                return Task.CompletedTask;
            }, _ => false, isDefault: true);
            registrar.AddSidebarContext(node => node.Kind == SidebarNodeKind.Collection, "Plain", _ =>
            {
                calls.Add("plain");
                return Task.CompletedTask;
            });
            registrar.AddSidebarContext(node => node.Kind == SidebarNodeKind.Collection, "Open", _ =>
            {
                calls.Add("second");
                return Task.CompletedTask;
            }, isDefault: true);
            registrar.AddSidebarContext(node => node.Kind == SidebarNodeKind.Collection, "Later", _ =>
            {
                calls.Add("third");
                return Task.CompletedTask;
            }, isDefault: true);
        }
    }
}
