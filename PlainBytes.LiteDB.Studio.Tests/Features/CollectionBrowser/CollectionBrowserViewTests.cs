using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AwesomeAssertions;
using PlainBytes.LiteDB.Studio.Controls.DocumentResults;
using PlainBytes.LiteDB.Studio.Features;
using PlainBytes.LiteDB.Studio.Features.CollectionBrowser;
using PlainBytes.LiteDB.Studio.Features.Workspace;
using PlainBytes.LiteDB.Studio.Services;
using PlainBytes.LiteDB.Studio.Shell;
using PlainBytes.LiteDB.Studio.Tests.Services;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Features.CollectionBrowser;

public sealed class CollectionBrowserViewTests : IDisposable
{
    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [AvaloniaFact]
    public async Task The_open_action_is_the_default_on_collections_only()
    {
        var shell = Shell();
        await using var database = new DatabaseService(new ConnectionOptions(_folder.File("unopened.db")));
        var collection = new SidebarNode(SidebarNodeKind.Collection, database, "people");
        var system = new SidebarNode(SidebarNodeKind.SystemCollection, database, "$cols");
        var databaseNode = new SidebarNode(SidebarNodeKind.Database, database);

        try
        {
            shell.GetSidebarContext(collection).Select(item => item.Header).Should().Contain(CollectionBrowserFeature.OpenHeader);
            shell.GetSidebarContext(system).Select(item => item.Header).Should().NotContain(CollectionBrowserFeature.OpenHeader);
            shell.GetSidebarContext(databaseNode).Select(item => item.Header).Should().NotContain(CollectionBrowserFeature.OpenHeader);

            shell.GetSidebarDefault(collection).Should().NotBeNull();
            shell.GetSidebarDefault(system).Should().BeNull();
            shell.Registry.SidebarContexts.Single(item => item.Header == CollectionBrowserFeature.OpenHeader).IsDefault.Should().BeTrue();
        }
        finally
        {
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task Opening_a_collection_twice_shows_one_tab_with_the_pager_in_the_results_toolbar()
    {
        var shell = Shell();
        var window = new MainWindow { DataContext = shell };
        window.Show();
        try
        {
            var node = await OpenCollectionAsync(shell);
            (await shell.Sidebar.RunDefaultAsync(node)).Should().BeTrue();
            var browser = shell.Documents.Should().ContainSingle().Which.Should().BeOfType<CollectionBrowserViewModel>().Subject;
            await UiWait.UntilAsync(() => browser.CurrentPage is not null);

            shell.ActiveDocument.Should().BeSameAs(browser);
            var results = View(window).GetVisualDescendants().OfType<DocumentResultsView>().Should().ContainSingle().Subject;
            var buttons = results.GetVisualDescendants().OfType<Button>().ToList();
            buttons.Select(button => button.Content).Should().ContainInOrder("Previous", "Next", "Refresh");
            results.GetVisualDescendants().OfType<ComboBox>().Should().ContainSingle(box => box.Name == "PageSizeBox");
            results.GetVisualDescendants().OfType<TextBlock>()
                .Should().Contain(text => text.Text == "Documents 1–100 of 250" && text.IsEffectivelyVisible);
            Button(results, "Previous").IsEffectivelyEnabled.Should().BeFalse();
            Button(results, "Next").IsEffectivelyEnabled.Should().BeTrue();

            (await shell.Sidebar.RunDefaultAsync(node)).Should().BeTrue();
            Dispatcher.UIThread.RunJobs();
            shell.Documents.Should().ContainSingle().Which.Should().BeSameAs(browser);

            (await shell.CloseDatabaseAsync(browser.Database)).Should().BeTrue();
            shell.Documents.Should().BeEmpty();
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task The_pager_buttons_move_through_the_pages()
    {
        var shell = Shell();
        var window = new MainWindow { DataContext = shell };
        window.Show();
        try
        {
            var browser = await OpenBrowserAsync(shell);
            var results = View(window).GetVisualDescendants().OfType<DocumentResultsView>().Single();

            Button(results, "Next").Command!.Execute(null);
            await UiWait.UntilAsync(() => browser.CurrentPage!.PageIndex == 1 && !browser.IsLoading);
            results.GetVisualDescendants().OfType<TextBlock>()
                .Should().Contain(text => text.Text == "Documents 101–200 of 250" && text.IsEffectivelyVisible);

            Button(results, "Next").Command!.Execute(null);
            await UiWait.UntilAsync(() => browser.CurrentPage!.PageIndex == 2 && !browser.IsLoading);
            browser.Results.Caption.Should().Be("Documents 201–250 of 250");
            Button(results, "Next").IsEffectivelyEnabled.Should().BeFalse();
            Button(results, "Previous").IsEffectivelyEnabled.Should().BeTrue();
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaTheory]
    [InlineData("FilterBox", "$.age > 30", "Documents 1–95 of 95")]
    [InlineData("SortBox", "$.name", "Documents 1–100 of 250")]
    public async Task Enter_in_the_filter_or_sort_box_applies_it(string box, string text, string caption)
    {
        var shell = Shell();
        var window = new MainWindow { DataContext = shell };
        window.Show();
        try
        {
            var browser = await OpenBrowserAsync(shell);
            var input = View(window).GetVisualDescendants().OfType<TextBox>().Single(candidate => candidate.Name == box);

            input.Text = text;
            input.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter, Source = input });
            await UiWait.UntilAsync(() => !browser.IsLoading && browser.Results.Caption == caption);

            if (box == "FilterBox")
            {
                browser.Results.Values.Should().OnlyContain(value => value.AsDocument["age"].AsInt32 > 30);
            }
            else
            {
                browser.Results.Values.Select(value => value.AsDocument["name"].AsString).Should().BeInAscendingOrder(StringComparer.Ordinal);
            }
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task An_invalid_filter_shows_its_message_in_words_over_the_last_page()
    {
        var shell = Shell();
        var window = new MainWindow { DataContext = shell };
        window.Show();
        try
        {
            var browser = await OpenBrowserAsync(shell);
            var view = View(window);
            var filter = view.GetVisualDescendants().OfType<TextBox>().Single(candidate => candidate.Name == "FilterBox");

            filter.Text = "$.age >";
            filter.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter, Source = filter });
            await UiWait.UntilAsync(() => browser.HasError);

            view.GetVisualDescendants().OfType<TextBlock>()
                .Should().Contain(text => text.Text == browser.Error && text.IsEffectivelyVisible && text.Classes.Contains("error"));
            view.GetVisualDescendants().OfType<DocumentResultsView>().Single().IsEffectivelyVisible.Should().BeTrue();
            browser.Results.Count.Should().Be(100);
            browser.Results.Caption.Should().Be("Documents 1–100 of 250");
            shell.ErrorBanner.IsVisible.Should().BeFalse();
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    private static MainWindowViewModel Shell() => new([new WorkspaceFeature(), new CollectionBrowserFeature()]);

    private static CollectionBrowserView View(Window window) =>
        window.GetVisualDescendants().OfType<CollectionBrowserView>().Single();

    private static Button Button(Control parent, string content) =>
        parent.GetVisualDescendants().OfType<Button>().Single(button => Equals(button.Content, content));

    /// <summary>Opens a database of 250 people, 95 of them over 30, and returns the collection's node.</summary>
    private async Task<SidebarNode> OpenCollectionAsync(MainWindowViewModel shell)
    {
        var file = _folder.File("people.db");
        using (var database = new LiteDatabase(file))
        {
            database.GetCollection("people").Insert(BrowserQueryTests.People(250));
        }

        await shell.OpenAsync(new ConnectionOptions(file));
        Dispatcher.UIThread.RunJobs();
        return new SidebarNode(SidebarNodeKind.Collection, shell.Workspace.Databases[0].Database, "people");
    }

    private async Task<CollectionBrowserViewModel> OpenBrowserAsync(MainWindowViewModel shell)
    {
        var node = await OpenCollectionAsync(shell);
        await shell.Sidebar.RunDefaultAsync(node);
        var browser = shell.Documents.OfType<CollectionBrowserViewModel>().Single();
        await UiWait.UntilAsync(() => browser.CurrentPage is not null);
        return browser;
    }
}
