using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AwesomeAssertions;
using CommunityToolkit.Mvvm.Input;
using PlainBytes.LiteDB.Studio.Features;
using PlainBytes.LiteDB.Studio.Features.SqlEditor;
using PlainBytes.LiteDB.Studio.Features.Workspace;
using PlainBytes.LiteDB.Studio.Services;
using PlainBytes.LiteDB.Studio.Shell;
using PlainBytes.LiteDB.Studio.Tests.Services;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Features.SqlEditor;

public sealed class SqlEditorViewTests : IDisposable
{
    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [AvaloniaFact]
    public async Task Typing_into_the_editor_reaches_the_view_model_and_back()
    {
        var (shell, window) = await ShowAsync();
        try
        {
            var query = (SqlEditorViewModel)shell.OpenDocument(SqlEditorFeature.DocumentKind, DatabaseNode(shell));
            Dispatcher.UIThread.RunJobs();
            var view = ShowView(shell, window, query);

            view.TextArea.Focus().Should().BeTrue();
            window.KeyTextInput("SELECT 1");
            Dispatcher.UIThread.RunJobs();

            query.Text.Should().Be("SELECT 1");
            query.IsModified.Should().BeTrue();

            query.Text = "SELECT 2";
            view.Editor.Text.Should().Be("SELECT 2");

            query.MarkSaved();
            query.IsModified.Should().BeFalse();
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task The_focus_comes_back_to_the_editor_on_a_tab_switch()
    {
        var (shell, window) = await ShowAsync();
        try
        {
            var first = (SqlEditorViewModel)shell.OpenDocument(SqlEditorFeature.DocumentKind, DatabaseNode(shell));
            Dispatcher.UIThread.RunJobs();
            var firstView = ShowView(shell, window, first);
            firstView.TextArea.Focus();
            window.KeyTextInput("abc");

            var second = (SqlEditorViewModel)shell.OpenDocument(SqlEditorFeature.DocumentKind, DatabaseNode(shell));
            Dispatcher.UIThread.RunJobs();
            firstView.TextArea.IsKeyboardFocusWithin.Should().BeFalse();

            shell.OpenDocument(first);
            Dispatcher.UIThread.RunJobs();

            firstView.TextArea.IsKeyboardFocusWithin.Should().BeTrue();
            window.KeyTextInput("d");
            Dispatcher.UIThread.RunJobs();
            first.Text.Should().Be("abcd");
            second.Text.Should().BeEmpty();
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task The_window_closes_cleanly_with_queries_open()
    {
        var (shell, window) = await ShowAsync();
        var closed = false;
        window.Closed += (_, _) => closed = true;
        try
        {
            var query = (SqlEditorViewModel)shell.OpenDocument(SqlEditorFeature.DocumentKind, DatabaseNode(shell));
            Dispatcher.UIThread.RunJobs();
            ShowView(shell, window, query).TextArea.Focus();
            window.KeyTextInput("SELECT $ FROM orders;");

            window.Close();
            await UiWait.UntilAsync(() => closed);

            shell.Documents.Should().BeEmpty();
            shell.Workspace.Databases.Should().BeEmpty();
            shell.ErrorBanner.IsVisible.Should().BeFalse();
        }
        finally
        {
            if (!closed)
            {
                window.Close();
            }

            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task A_query_tab_is_titled_by_its_number_and_database_and_closes_with_it()
    {
        var (shell, window) = await ShowAsync();
        try
        {
            var first = shell.OpenDocument(SqlEditorFeature.DocumentKind, DatabaseNode(shell)).Should().BeOfType<SqlEditorViewModel>().Subject;
            var second = shell.OpenDocument(SqlEditorFeature.DocumentKind, DatabaseNode(shell)).Should().BeOfType<SqlEditorViewModel>().Subject;
            Dispatcher.UIThread.RunJobs();

            first.Title.Should().Be("Query 1 · orders.db");
            second.Title.Should().Be("Query 2 · orders.db");
            first.Should().BeAssignableTo<IDatabaseDocument>().Which.Database.Should().BeSameAs(shell.Workspace.Databases[0].Database);
            first.Text.Should().BeEmpty();
            first.IsModified.Should().BeFalse();
            first.FilePath.Should().BeNull();
            ShowView(shell, window, first).Editor.FontFamily.Name.Should().Be("JetBrains Mono");

            (await shell.CloseDatabaseAsync(first.Database)).Should().BeTrue();
            shell.Documents.Should().BeEmpty();
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task New_query_opens_on_the_selected_database_and_is_disabled_without_one()
    {
        var (shell, window) = await ShowAsync();
        try
        {
            var newQuery = shell.Menus.Single(menu => menu.Header == SqlEditorFeature.Menu).Items
                .Single(item => item.Header == SqlEditorFeature.NewQueryHeader).Command
                .Should().BeAssignableTo<IAsyncRelayCommand>().Subject;

            shell.SelectedNode = null;
            newQuery.CanExecute(null).Should().BeFalse();

            shell.SelectedNode = shell.Workspace.Databases[0].Collections.Items[0].Node;
            newQuery.CanExecute(null).Should().BeTrue();
            await newQuery.ExecuteAsync(null);
            await newQuery.ExecuteAsync(null);

            var queries = shell.Documents.OfType<SqlEditorViewModel>().ToList();
            queries.Should().HaveCount(2);
            queries.Should().AllSatisfy(query =>
            {
                query.Database.Should().BeSameAs(shell.Workspace.Databases[0].Database);
                query.Text.Should().BeEmpty("a new query from the menu starts empty");
            });
            shell.ActiveDocument.Should().BeSameAs(queries[1]);
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task Open_SQL_editor_sits_on_databases_and_collections_and_opens_a_new_tab_each_time()
    {
        var (shell, window) = await ShowAsync();
        try
        {
            var database = shell.Workspace.Databases[0];
            var collection = database.Collections.Items[0].Node!;
            var system = new SidebarNode(SidebarNodeKind.SystemCollection, database.Database, "$cols");

            Headers(shell, database.Node).Should().Contain(SqlEditorFeature.OpenHeader);
            Headers(shell, collection).Should().Contain(SqlEditorFeature.OpenHeader);
            Headers(shell, system).Should().Contain(SqlEditorFeature.OpenHeader);
            shell.Registry.SidebarContexts.Single(item => item.Header == SqlEditorFeature.OpenHeader).IsDefault.Should().BeFalse();
            shell.GetSidebarDefault(collection).Should().BeNull();

            await RunAsync(shell, collection);
            await RunAsync(shell, collection);
            await RunAsync(shell, database.Node);
            await RunAsync(shell, system);
            await RunAsync(shell, system with { Collection = "$query" });

            var queries = shell.Documents.OfType<SqlEditorViewModel>().ToList();
            queries.Select(query => query.Text).Should().Equal(
                "SELECT $ FROM orders LIMIT 100;",
                "SELECT $ FROM orders LIMIT 100;",
                string.Empty,
                "SELECT $ FROM $cols LIMIT 100;",
                "-- $query needs a parameter: fill it in and remove the --\n-- SELECT $ FROM $query('SELECT $ FROM collection');");
            queries[0].IsModified.Should().BeFalse("the prefilled query is where the tab starts");
            Dispatcher.UIThread.RunJobs();
            ShowView(shell, window, queries[0]).Editor.Text.Should().Be("SELECT $ FROM orders LIMIT 100;");
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task A_detached_view_stops_listening_and_catches_up_when_attached_again()
    {
        var (shell, window) = await ShowAsync();
        var other = new Window { RequestedThemeVariant = ThemeVariant.Light };
        try
        {
            var query = (SqlEditorViewModel)shell.OpenDocument(SqlEditorFeature.DocumentKind, DatabaseNode(shell));
            var view = new SqlEditorView { DataContext = query };
            other.Content = view;
            other.Show();
            Dispatcher.UIThread.RunJobs();

            other.Content = null;
            Dispatcher.UIThread.RunJobs();
            query.Text = "SELECT 1";
            view.Editor.Text.Should().BeEmpty("a detached view does not follow its view model");

            other.Content = view;
            Dispatcher.UIThread.RunJobs();
            view.Editor.Text.Should().Be("SELECT 1");

            query.Text = "SELECT 2";
            view.Editor.Text.Should().Be("SELECT 2");
        }
        finally
        {
            other.Close();
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public void The_query_on_each_system_collection_runs_unless_it_needs_a_parameter()
    {
        using var database = new LiteDatabase(_folder.CreateDatabase("system.db", null, "orders"));
        var names = database.Execute("SELECT name FROM $cols WHERE type = 'system'").ToEnumerable()
            .Select(document => document["name"].AsString).ToList();

        names.Should().Contain(SqlLanguage.ParameterCollections);
        foreach (var name in names)
        {
            var sql = SqlLanguage.SelectFirst(name);
            if (SqlLanguage.NeedsParameter(name))
            {
                sql.Should().StartWith($"-- {name} needs a parameter");
                SqlScript.Split(sql).Statements.Should().BeEmpty("the example is commented out, so running it does nothing");
                FluentActions.Invoking(() => database.Execute($"SELECT $ FROM {name};").ToEnumerable().ToList())
                    .Should().Throw<LiteException>(name + " reads nothing without a parameter");
            }
            else
            {
                sql.Should().Be($"SELECT $ FROM {name} LIMIT 100;");
                FluentActions.Invoking(() => database.Execute(sql).ToEnumerable().ToList())
                    .Should().NotThrow(name + " reads without a parameter");
            }
        }
    }

    [AvaloniaFact]
    public async Task The_history_toggle_shows_each_run_with_its_time_and_first_line()
    {
        var (shell, window) = await ShowAsync(new QueryHistoryStore(_folder.File("query-history.json")));
        try
        {
            var query = (SqlEditorViewModel)shell.OpenDocument(SqlEditorFeature.DocumentKind, DatabaseNode(shell));
            Dispatcher.UIThread.RunJobs();
            var view = ShowView(shell, window, query);
            var toggle = Named<CheckBox>(view, "HistoryToggle");
            var panel = Named<DockPanel>(view, "HistoryPanel");
            toggle.IsVisible.Should().BeTrue();
            panel.IsVisible.Should().BeFalse("the panel is off until toggled");

            query.Text = "\n  SELECT 1\n  + 1;";
            await query.RunAsync();
            query.Text = "SELECT $ FROM orders LIMIT ten;";
            await query.RunAsync();
            await query.History.Pending;

            toggle.IsChecked = true;
            Dispatcher.UIThread.RunJobs();
            panel.IsVisible.Should().BeTrue();
            query.History.IsOpen.Should().BeTrue();

            var list = Named<ListBox>(view, "HistoryList");
            list.ItemCount.Should().Be(2);
            var texts = list.GetVisualDescendants().OfType<TextBlock>().ToList();
            var time = query.History.Entries[0].Entry.RanAt.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture);
            texts.Should().Contain(text => text.Text == time && text.Classes.Contains("muted"));
            texts.Should().Contain(text => text.Text == "SELECT $ FROM orders LIMIT ten;" && text.Classes.Contains("error"), "a failed run shows in signal-fail");
            texts.Should().Contain(text => text.Text == "SELECT 1 …" && !text.Classes.Contains("error"));
            texts.Where(text => text.Text == QueryHistoryItem.FailedText && text.IsEffectivelyVisible)
                .Should().ContainSingle("a failed run says so in words, not only in colour")
                .Which.Classes.Should().Contain("error");

            var runAgain = Named<Button>(view, "RunAgainButton");
            var insert = Named<Button>(view, "InsertButton");
            runAgain.IsEffectivelyEnabled.Should().BeFalse("nothing is picked");
            list.SelectedIndex = 1;
            Dispatcher.UIThread.RunJobs();
            query.History.Selected.Should().BeSameAs(query.History.Entries[1]);
            runAgain.IsEffectivelyEnabled.Should().BeTrue();
            insert.IsEffectivelyEnabled.Should().BeTrue();

            toggle.IsChecked = false;
            Dispatcher.UIThread.RunJobs();
            panel.IsVisible.Should().BeFalse();
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task The_history_panel_can_be_dragged_wider_and_keeps_its_width_while_hidden()
    {
        var (shell, window) = await ShowAsync(new QueryHistoryStore(_folder.File("query-history.json")));
        try
        {
            var query = (SqlEditorViewModel)shell.OpenDocument(SqlEditorFeature.DocumentKind, DatabaseNode(shell));
            Dispatcher.UIThread.RunJobs();
            var view = ShowView(shell, window, query);
            var column = Named<Grid>(view, "EditorGrid").ColumnDefinitions[2];
            column.Width.Should().Be(new GridLength(0), "the panel is off");

            query.History.IsOpen = true;
            Dispatcher.UIThread.RunJobs();
            column.Width.Should().Be(new GridLength(SqlEditorView.HistoryStartWidth));
            column.MinWidth.Should().Be(SqlEditorView.HistoryMinWidth);
            Named<DockPanel>(view, "HistoryPanel").Bounds.Width.Should().Be(SqlEditorView.HistoryStartWidth);

            // What the splitter does when dragged.
            column.Width = new GridLength(410);
            query.History.IsOpen = false;
            Dispatcher.UIThread.RunJobs();
            column.Width.Should().Be(new GridLength(0));
            column.MinWidth.Should().Be(0);

            query.History.IsOpen = true;
            Dispatcher.UIThread.RunJobs();
            column.Width.Should().Be(new GridLength(410));
            Named<DockPanel>(view, "HistoryPanel").Bounds.Width.Should().Be(410);
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task Enter_or_a_double_click_on_a_history_entry_runs_it_again()
    {
        var (shell, window) = await ShowAsync(new QueryHistoryStore(_folder.File("query-history.json")));
        try
        {
            var query = (SqlEditorViewModel)shell.OpenDocument(SqlEditorFeature.DocumentKind, DatabaseNode(shell));
            Dispatcher.UIThread.RunJobs();
            var view = ShowView(shell, window, query);
            query.Text = "INSERT INTO orders VALUES {n: 1};";
            await query.RunAsync();
            query.Text = "SELECT COUNT(*) FROM orders;";
            await query.RunAsync();
            await query.History.Pending;
            query.History.IsOpen = true;
            Dispatcher.UIThread.RunJobs();

            var list = Named<ListBox>(view, "HistoryList");
            list.SelectedIndex = 1;
            Dispatcher.UIThread.RunJobs();
            list.ContainerFromIndex(1)!.Focus();
            window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.None, null);
            window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.None, null);
            await UiWait.UntilAsync(() => !query.IsRunning && query.Text == "INSERT INTO orders VALUES {n: 1};" && query.StatementResults.Count == 1);
            await query.History.Pending;
            (await query.Database.Worker.RunAsync(database => database.GetCollection("orders").Count())).Should().Be(3);

            Dispatcher.UIThread.RunJobs();
            var second = list.ContainerFromIndex(1).Should().BeOfType<ListBoxItem>().Subject;
            list.SelectedIndex = 1;
            Dispatcher.UIThread.RunJobs();
            var text = second.GetVisualDescendants().OfType<TextBlock>().First();
            var pointer = new Pointer(Pointer.GetNextFreeId(), PointerType.Mouse, isPrimary: true);
            var press = new PointerEventArgs(InputElement.PointerPressedEvent, text, pointer, window, default, 0, PointerPointProperties.None, KeyModifiers.None);
            text.RaiseEvent(new TappedEventArgs(InputElement.DoubleTappedEvent, press));
            await UiWait.UntilAsync(() => !query.IsRunning && query.Text == "SELECT COUNT(*) FROM orders;");
            query.StatementResults.Should().ContainSingle().Which.IsError.Should().BeFalse();
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task Without_a_history_store_there_is_no_history_toggle()
    {
        var (shell, window) = await ShowAsync();
        try
        {
            var query = (SqlEditorViewModel)shell.OpenDocument(SqlEditorFeature.DocumentKind, DatabaseNode(shell));
            Dispatcher.UIThread.RunJobs();
            var view = ShowView(shell, window, query);

            Named<CheckBox>(view, "HistoryToggle").IsVisible.Should().BeFalse();
            await query.RunAsync();
            query.History.Entries.Should().BeEmpty();
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public void The_feature_registers_the_sql_editor_document()
    {
        var registry = new StudioRegistry([new SqlEditorFeature(null)]);

        registry.Documents.Should().ContainKey("sql-editor");
        registry.Menus.Should().ContainSingle(menu => menu.Menu == "File" && menu.Header == "New query" && menu.Gesture == null);
        registry.SidebarContexts.Should().ContainSingle(item => item.Header == "Open SQL editor");
    }

    private async Task<(MainWindowViewModel Shell, MainWindow Window)> ShowAsync(QueryHistoryStore? history = null)
    {
        var file = _folder.CreateDatabase("orders.db", null, "orders");
        var shell = new MainWindowViewModel([new WorkspaceFeature(), new SqlEditorFeature(null, history, confirmSave: SqlEditorPrompts.DontSave)]);
        var window = new MainWindow { DataContext = shell, RequestedThemeVariant = ThemeVariant.Light };
        window.Show();
        try
        {
            await shell.OpenAsync(new ConnectionOptions(file));
            Dispatcher.UIThread.RunJobs();
            return (shell, window);
        }
        catch
        {
            window.Close();
            await shell.ShutdownAsync();
            throw;
        }
    }

    private static T Named<T>(SqlEditorView view, string name)
        where T : Control =>
        view.GetVisualDescendants().OfType<T>().Single(control => control.Name == name);

    private static SidebarNode DatabaseNode(MainWindowViewModel shell) => shell.Workspace.Databases[0].Node;

    /// <summary>Activates the query's tab, since a hidden tab's view is built when it first shows, and returns its view.</summary>
    private static SqlEditorView ShowView(MainWindowViewModel shell, MainWindow window, SqlEditorViewModel query)
    {
        shell.OpenDocument(query);
        Dispatcher.UIThread.RunJobs();
        return window.GetVisualDescendants().OfType<SqlEditorView>().Single(view => view.DataContext == query);
    }

    private static List<string> Headers(MainWindowViewModel shell, SidebarNode node) =>
        shell.GetSidebarContext(node).Select(item => item.Header).ToList();

    private static Task RunAsync(MainWindowViewModel shell, SidebarNode node) =>
        ((IAsyncRelayCommand)shell.GetSidebarContext(node).Single(item => item.Header == SqlEditorFeature.OpenHeader).Command!).ExecuteAsync(null);
}
