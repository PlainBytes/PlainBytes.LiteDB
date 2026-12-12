using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AwesomeAssertions;
using PlainBytes.LiteDB.Studio.Controls.DocumentResults;
using PlainBytes.LiteDB.Studio.Features;
using PlainBytes.LiteDB.Studio.Features.CollectionBrowser;
using PlainBytes.LiteDB.Studio.Features.SystemCollections;
using PlainBytes.LiteDB.Studio.Services;
using PlainBytes.LiteDB.Studio.Shell;
using PlainBytes.LiteDB.Studio.Shell.Sidebar;
using PlainBytes.LiteDB.Studio.Tests.Services;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Features.CollectionBrowser;

/// <summary>The collection browser in the whole app: a main window built with every registered feature.</summary>
public sealed class CollectionBrowserShellTests : IDisposable
{
    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [AvaloniaFact]
    public async Task Double_clicking_a_collection_opens_its_browser_once()
    {
        var file = CreateDatabase();
        var shell = new MainWindowViewModel(FeatureRegistrations.All);
        var window = new MainWindow { DataContext = shell };
        window.Show();
        try
        {
            await shell.OpenAsync(new ConnectionOptions(file));
            Dispatcher.UIThread.RunJobs();

            DoubleClick(window, "people");
            var browser = shell.Documents.Should().ContainSingle().Which.Should().BeOfType<CollectionBrowserViewModel>().Subject;
            await UiWait.UntilAsync(() => browser.CurrentPage is not null && !browser.IsLoading);

            browser.Title.Should().Be("people");
            browser.Results.Count.Should().Be(3);
            shell.ActiveDocument.Should().BeSameAs(browser);
            window.GetVisualDescendants().OfType<CollectionBrowserView>().Should().ContainSingle();

            DoubleClick(window, "people");
            shell.Documents.Should().ContainSingle().Which.Should().BeSameAs(browser);
            shell.ErrorBanner.IsVisible.Should().BeFalse();
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task Enter_on_a_selected_collection_opens_its_browser()
    {
        var file = CreateDatabase();
        var shell = new MainWindowViewModel(FeatureRegistrations.All);
        var window = new MainWindow { DataContext = shell };
        window.Show();
        try
        {
            await shell.OpenAsync(new ConnectionOptions(file));
            Dispatcher.UIThread.RunJobs();
            shell.SelectedNode = shell.Workspace.Databases[0].Collections.Items.Single(item => item.Name == "people").Node;
            Dispatcher.UIThread.RunJobs();

            PressEnter(window, "people");

            var browser = shell.Documents.Should().ContainSingle().Which.Should().BeOfType<CollectionBrowserViewModel>().Subject;
            await UiWait.UntilAsync(() => browser.CurrentPage is not null && !browser.IsLoading);
            browser.Collection.Should().Be("people");
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task A_system_collection_opens_in_its_own_tab_not_the_browser()
    {
        var file = CreateDatabase();
        var shell = new MainWindowViewModel(FeatureRegistrations.All);
        var window = new MainWindow { DataContext = shell };
        window.Show();
        try
        {
            await shell.OpenAsync(new ConnectionOptions(file));
            var database = shell.Workspace.Databases[0];
            database.SystemCollections.IsExpanded = true;
            Dispatcher.UIThread.RunJobs();
            var node = database.SystemCollections.Items.Single(item => item.Name == "$cols").Node;

            shell.GetSidebarDefault(node).Should().NotBeNull();

            DoubleClick(window, "$cols");
            Dispatcher.UIThread.RunJobs();

            shell.Documents.Should().ContainSingle().Which.Should().BeOfType<SystemCollectionViewModel>();
            shell.Documents.Should().NotContain(document => document is CollectionBrowserViewModel);
            shell.ErrorBanner.IsVisible.Should().BeFalse();
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task A_read_only_database_disables_every_write_button_and_context_item()
    {
        var file = CreateDatabase();
        var shell = new MainWindowViewModel(FeatureRegistrations.All);
        var window = new MainWindow { DataContext = shell };
        window.Show();
        try
        {
            await shell.OpenAsync(new ConnectionOptions(file) { ReadOnly = true });
            Dispatcher.UIThread.RunJobs();
            var database = shell.Workspace.Databases[0];
            var collection = database.Collections.Items.Single(item => item.Name == "people").Node;

            Command(shell, database.Node, CollectionCommands.CreateHeader).CanExecute(null).Should().BeFalse();
            Command(shell, collection, CollectionCommands.RenameHeader).CanExecute(null).Should().BeFalse();
            Command(shell, collection, CollectionCommands.DropHeader).CanExecute(null).Should().BeFalse();
            Command(shell, collection, CollectionBrowserFeature.OpenHeader).CanExecute(null).Should().BeTrue();

            DoubleClick(window, "people");
            var browser = shell.Documents.OfType<CollectionBrowserViewModel>().Should().ContainSingle().Subject;
            await UiWait.UntilAsync(() => browser.CurrentPage is not null && !browser.IsLoading);
            var results = window.GetVisualDescendants().OfType<DocumentResultsView>().Single();
            results.GetVisualDescendants().OfType<DataGrid>().Single().SelectedIndex = 0;
            Dispatcher.UIThread.RunJobs();

            browser.Results.SelectedIndexes.Should().Equal(0);
            Find<Button>(results, "InsertButton").IsEffectivelyEnabled.Should().BeFalse();
            Find<Button>(results, "EditButton").IsEffectivelyEnabled.Should().BeFalse();
            Find<Button>(results, "DeleteButton").IsEffectivelyEnabled.Should().BeFalse();

            browser.IsIndexesShown = true;
            await UiWait.UntilAsync(() => browser.Indexes.IsLoaded);
            browser.Indexes.SelectedIndex = browser.Indexes.Indexes.Single(index => index.Name == "name_idx");
            Dispatcher.UIThread.RunJobs();

            var list = window.GetVisualDescendants().OfType<IndexListView>().Single();
            Find<Button>(list, "CreateIndexButton").IsEffectivelyEnabled.Should().BeFalse();
            Find<Button>(list, "DropIndexButton").IsEffectivelyEnabled.Should().BeFalse();
            shell.ErrorBanner.IsVisible.Should().BeFalse();
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task The_first_default_that_can_execute_runs()
    {
        var calls = new List<string>();
        var shell = new MainWindowViewModel([new DefaultsFeature(calls)]);
        await using var database = new DatabaseService(new ConnectionOptions(_folder.File("unopened.db")));
        try
        {
            (await shell.Sidebar.RunDefaultAsync(new SidebarNode(SidebarNodeKind.Collection, database, "orders"))).Should().BeTrue();
            (await shell.Sidebar.RunDefaultAsync(new SidebarNode(SidebarNodeKind.Database, database))).Should().BeFalse();

            calls.Should().Equal("second");
        }
        finally
        {
            await shell.ShutdownAsync();
        }
    }

    private string CreateDatabase()
    {
        var file = _folder.File("people.db");
        using var database = new LiteDatabase(file);
        var people = database.GetCollection("people");
        people.Insert(Enumerable.Range(1, 3).Select(i => new BsonDocument { ["_id"] = i, ["name"] = $"person {i}" }));
        people.EnsureIndex("name_idx", "$.name");
        return file;
    }

    private static System.Windows.Input.ICommand Command(MainWindowViewModel shell, SidebarNode node, string header) =>
        shell.GetSidebarContext(node).Single(item => item.Header == header).Command!;

    private static T Find<T>(Visual parent, string name)
        where T : Control =>
        parent.GetVisualDescendants().OfType<T>().Single(control => control.Name == name);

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

    /// <summary>Presses Enter on the sidebar item of the collection.</summary>
    private static void PressEnter(Window window, string name)
    {
        var item = FindItem(window, name);
        item.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter, Source = item });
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
