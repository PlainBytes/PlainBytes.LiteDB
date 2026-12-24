using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.LogicalTree;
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
    [InlineData(1600, false)]
    [InlineData(800, true)]
    public async Task The_pager_moves_under_the_edit_buttons_when_the_toolbar_is_narrow(double width, bool wraps)
    {
        var shell = Shell();
        var window = new MainWindow { DataContext = shell, Width = width, Height = 720 };
        window.Show();
        try
        {
            await OpenBrowserAsync(shell);
            Dispatcher.UIThread.RunJobs();
            var results = View(window).GetVisualDescendants().OfType<DocumentResultsView>().Single();
            var edit = results.GetVisualDescendants().OfType<StackPanel>().Single(panel => panel.Name == "EditButtons");
            var pager = results.GetVisualDescendants().OfType<StackPanel>().Single(panel => panel.Name == "Pager");

            var origin = edit.Parent as Visual;
            var editTop = edit.TranslatePoint(default, origin!)!.Value.Y;
            var pagerTop = pager.TranslatePoint(default, origin!)!.Value.Y;
            if (wraps)
            {
                pagerTop.Should().BeGreaterThanOrEqualTo(editTop + edit.Bounds.Height);
            }
            else
            {
                pagerTop.Should().Be(editTop);
            }

            var toolbar = results.GetVisualDescendants().OfType<Border>().Single(border => border.Name == "Toolbar");
            var right = pager.TranslatePoint(new Point(pager.Bounds.Width, 0), toolbar)!.Value.X;
            right.Should().BeLessThanOrEqualTo(toolbar.Bounds.Width, "the pager fits in the toolbar");
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    // The query bar takes its own row when the switch and it don't fit on one, and the order
    // switch its own when the query bar alone doesn't fit.
    [AvaloniaTheory]
    [InlineData(800)]
    [InlineData(1000)]
    [InlineData(1600)]
    public async Task Nothing_in_the_toolbars_overlaps_or_overflows(double width)
    {
        var shell = Shell();
        var window = new MainWindow { DataContext = shell, Width = width, Height = 720 };
        window.Show();
        try
        {
            await OpenBrowserAsync(shell);
            Dispatcher.UIThread.RunJobs();
            var view = View(window);
            var toolbar = view.GetVisualDescendants().OfType<Border>().Single(border => border.Name == "BrowserToolbar");
            string[] names = ["DocumentsOption", "IndexesOption", "FilterBox", "SortBox", "AscendingOption", "DescendingOption"];
            ExpectApartAndInside(toolbar, names.Select(name => toolbar.GetVisualDescendants().OfType<Control>().Single(c => c.Name == name)).ToList());

            var results = view.GetVisualDescendants().OfType<DocumentResultsView>().Single();
            var resultsToolbar = results.GetVisualDescendants().OfType<Border>().Single(border => border.Name == "Toolbar");
            var parts = resultsToolbar.GetVisualDescendants().OfType<Control>()
                .Where(c => c is Avalonia.Controls.Button or ComboBox or TabStripItem || c.Name == "CountText")
                .Where(c => c.IsEffectivelyVisible && c.TemplatedParent is null)
                .ToList();
            ExpectApartAndInside(resultsToolbar, parts);
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    // The real window, with layout rounding on, at every width from the toolbar's floor to 1400px
    // in 10px steps, and in 0.5px steps across each width where the layout changes, going down
    // and then up: the toolbar is tall enough for every part, and no part overlaps another or
    // leaves the toolbar.
    [AvaloniaTheory]
    [InlineData(260)]
    [InlineData(420)]
    public async Task The_browser_toolbar_holds_its_parts_at_every_width(double sidebar)
    {
        var shell = Shell();
        var window = new MainWindow { DataContext = shell, Width = 1800, Height = 720 };
        window.Show();
        try
        {
            var columns = window.GetVisualDescendants().OfType<Grid>().First(grid => grid.ColumnDefinitions.Count == 3).ColumnDefinitions;
            columns[0].Width.Value.Should().Be(260, "the default sidebar");
            columns[0].Width = new GridLength(sidebar);
            await OpenBrowserAsync(shell);
            Settle(window);

            var view = View(window);
            var toolbar = view.GetVisualDescendants().OfType<Border>().Single(border => border.Name == "BrowserToolbar");
            var panel = view.GetVisualDescendants().OfType<BrowserToolbarPanel>().Single();
            toolbar.UseLayoutRounding.Should().BeTrue();
            string[] names = ["DocumentsOption", "IndexesOption", "FilterBox", "SortBox", "AscendingOption", "DescendingOption"];
            var controls = names.Select(name => toolbar.GetVisualDescendants().OfType<Control>().Single(c => c.Name == name)).ToList();

            // The toolbar's width follows the window's less a fixed amount: the sidebar and splitter.
            var offset = window.Bounds.Width - toolbar.Bounds.Width;
            var padding = toolbar.Padding.Left + toolbar.Padding.Right;
            double[] thresholds = [panel.OneRowWidth + padding, panel.TwoRowsWidth + padding];
            var parts = toolbar.GetVisualDescendants().OfType<Control>().Where(c => c.Name is "ViewSwitch" or "OrderSwitch").Select(c => c.DesiredSize.Width);
            var floor = Math.Ceiling(parts.Append(controls[2].MinWidth).Max() + padding);

            var seen = new HashSet<BrowserToolbarLayout>();
            void Check(double toolbarWidth)
            {
                window.Width = toolbarWidth + offset;
                Settle(window);
                seen.Add(panel.Layout);
                ExpectApartAndInside(toolbar, controls, $"at window {window.Width}px, toolbar {toolbar.Bounds.Width}px, {panel.Layout}");
            }

            for (var width = floor; width <= 1400; width += 10)
            {
                Check(width);
            }

            foreach (var threshold in thresholds)
            {
                for (var width = threshold + 2; width >= threshold - 2; width -= 0.5)
                {
                    Check(width);
                }

                for (var width = threshold - 2; width <= threshold + 2; width += 0.5)
                {
                    Check(width);
                }
            }

            seen.Should().BeEquivalentTo(Enum.GetValues<BrowserToolbarLayout>(), "the sweep crosses every layout");
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    private static void Settle(Window window)
    {
        for (var pass = 0; pass < 3; pass++)
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
        }
    }

    private static void ExpectApartAndInside(Control container, IReadOnlyList<Control> controls, string where = "")
    {
        var bounds = controls.Select(c => (c.Name ?? c.GetType().Name, Rect: new Rect(c.TranslatePoint(default, container)!.Value, c.Bounds.Size))).ToList();
        // Inside the toolbar's padding: a control in the padding has overflowed its row.
        var padding = container is Border border ? border.Padding : default;
        foreach (var (name, rect) in bounds)
        {
            rect.Left.Should().BeGreaterThanOrEqualTo(padding.Left - 0.01, $"{name} fits the toolbar {where}");
            rect.Right.Should().BeLessThanOrEqualTo(container.Bounds.Width - padding.Right + 0.01, $"{name} fits the toolbar {where}");
            rect.Bottom.Should().BeLessThanOrEqualTo(container.Bounds.Height - padding.Bottom + 0.01, $"{name} fits the toolbar {where}");
        }

        for (int i = 0; i < bounds.Count; i++)
        {
            for (int j = i + 1; j < bounds.Count; j++)
            {
                var overlap = bounds[i].Rect.Intersect(bounds[j].Rect);
                (overlap.Width > 0.01 && overlap.Height > 0.01).Should().BeFalse($"{bounds[i].Item1} and {bounds[j].Item1} overlap by {overlap} {where}");
            }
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

    [AvaloniaFact]
    public async Task Choosing_the_order_in_one_tab_leaves_another_tab_s_order_alone()
    {
        var shell = Shell();
        var window = new MainWindow { DataContext = shell };
        window.Show();
        try
        {
            var file = _folder.File("two.db");
            using (var database = new LiteDatabase(file))
            {
                database.GetCollection("people").Insert(BrowserQueryTests.People(20));
                database.GetCollection("staff").Insert(BrowserQueryTests.People(20));
            }

            await shell.OpenAsync(new ConnectionOptions(file));
            Dispatcher.UIThread.RunJobs();
            var service = shell.Workspace.Databases[0].Database;
            await shell.Sidebar.RunDefaultAsync(new SidebarNode(SidebarNodeKind.Collection, service, "people"));
            await shell.Sidebar.RunDefaultAsync(new SidebarNode(SidebarNodeKind.Collection, service, "staff"));
            var browsers = shell.Documents.OfType<CollectionBrowserViewModel>().ToList();
            browsers.Should().HaveCount(2);
            await UiWait.UntilAsync(() => browsers.All(browser => browser.CurrentPage is not null && !browser.IsLoading));
            var people = browsers.Single(browser => browser.Collection == "people");
            var staff = browsers.Single(browser => browser.Collection == "staff");

            // Show each tab once, so both views are built.
            shell.OpenDocument(people);
            Dispatcher.UIThread.RunJobs();
            shell.OpenDocument(staff);
            Dispatcher.UIThread.RunJobs();
            var staffView = window.GetVisualDescendants().OfType<CollectionBrowserView>().Single(view => view.DataContext == staff);
            var staffAscending = OrderOption(staffView, "AscendingOption");
            var staffDescending = OrderOption(staffView, "DescendingOption");
            staffAscending.IsSelected.Should().BeTrue();

            shell.OpenDocument(people);
            Dispatcher.UIThread.RunJobs();
            var peopleView = window.GetVisualDescendants().OfType<CollectionBrowserView>().Single(view => view.DataContext == people);
            OrderOption(peopleView, "DescendingOption").Click();
            await UiWait.UntilAsync(() => people.IsDescending && !people.IsLoading);

            OrderOption(peopleView, "AscendingOption").IsSelected.Should().BeFalse();
            staff.IsDescending.Should().BeFalse();
            staffAscending.IsSelected.Should().BeTrue();
            staffDescending.IsSelected.Should().BeFalse();
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    // The view on another browser, then on none: a switch that wrote back would change either one,
    // and changing the order reads the page again.
    [AvaloniaFact]
    public async Task A_reused_view_shows_each_browser_s_choices_and_changes_none()
    {
        var shell = Shell();
        Window? host = null;
        try
        {
            var node = await OpenCollectionAsync(shell);
            var first = new CollectionBrowserViewModel(node) { IsDescending = true };
            first.Results.Mode = DocumentResultsMode.Json;
            var second = new CollectionBrowserViewModel(node) { IsIndexesShown = true };
            await UiWait.UntilAsync(() => !first.IsLoading && !second.Indexes.IsLoading);
            var changes = new List<string?>();
            foreach (var browser in new[] { first, second })
            {
                browser.PropertyChanged += (_, e) => changes.Add(e.PropertyName);
                browser.Results.PropertyChanged += (_, e) => changes.Add(e.PropertyName);
            }

            var view = new CollectionBrowserView { DataContext = first };
            host = new Window { Content = view, Width = 900, Height = 500 };
            host.Show();
            foreach (var (browser, chosen) in new[] { (first, new[] { "Documents", "Descending", "JSON" }), (second, ["Indexes", "Ascending", "Grid"]), (first, ["Documents", "Descending", "JSON"]) })
            {
                view.DataContext = browser;
                Dispatcher.UIThread.RunJobs();
                view.GetLogicalDescendants().OfType<TabStrip>().Select(strip => ((TabStripItem?)strip.SelectedItem)?.Content).Should().BeEquivalentTo(chosen);
            }

            view.DataContext = null;
            Dispatcher.UIThread.RunJobs();
            host.Content = null;
            Dispatcher.UIThread.RunJobs();
            changes.Should().BeEmpty();
        }
        finally
        {
            host?.Close();
            await shell.ShutdownAsync();
        }
    }

    private static TabStripItem OrderOption(CollectionBrowserView view, string name) =>
        view.GetVisualDescendants().OfType<TabStripItem>().Single(option => option.Name == name);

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
