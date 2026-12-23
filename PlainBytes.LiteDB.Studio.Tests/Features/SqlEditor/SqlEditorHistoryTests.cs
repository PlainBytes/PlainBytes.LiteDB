using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AwesomeAssertions;
using PlainBytes.LiteDB.Studio.Features.SqlEditor;
using PlainBytes.LiteDB.Studio.Features.Workspace;
using PlainBytes.LiteDB.Studio.Services;
using PlainBytes.LiteDB.Studio.Shell;
using PlainBytes.LiteDB.Studio.Tests.Services;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Features.SqlEditor;

public sealed class SqlEditorHistoryTests : IDisposable
{
    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    private string HistoryPath => _folder.File("query-history.json");

    [AvaloniaFact]
    public async Task Every_run_records_what_ran_once_with_its_outcome_and_never_the_parameters()
    {
        var (shell, window, store) = await ShowAsync();
        try
        {
            var (query, view) = OpenQuery(shell, window, "SELECT @name;\nSELECT 2;");
            await query.History.Pending;
            query.ParametersText = "{\"name\": \"p4ram-value\"}";

            await query.RunAsync();
            await query.History.Pending;
            Sqls(query).Should().Equal("SELECT @name;\nSELECT 2;");
            query.History.Entries[0].Failed.Should().BeFalse();

            // The selection is what ran.
            view.Editor.Select("SELECT @name;\n".Length, "SELECT 2;".Length);
            await query.RunAsync();
            await query.History.Pending;
            Sqls(query)[0].Should().Be("SELECT 2;");

            // So is the current statement.
            view.Editor.Select(0, 0);
            query.CaretOffset = 3;
            await query.RunCurrentStatementAsync();
            await query.History.Pending;
            Sqls(query)[0].Should().Be("SELECT @name;");

            query.Text = "SELECT 1;\nSELECT $ FROM orders LIMIT ten;";
            await query.RunAsync();
            await query.History.Pending;
            query.History.Entries[0].Sql.Should().Be(query.Text);
            query.History.Entries[0].Failed.Should().BeTrue();

            Sqls(query).Should().HaveCount(4, "a run is recorded once, not per statement");
            File.ReadAllText(store.Path).Should().NotContain("p4ram-value");
            store.Load(query.Database.Options.Filename).Select(entry => entry.Sql).Should().Equal(Sqls(query));
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task The_history_and_statement_rows_say_what_they_show_to_a_screen_reader()
    {
        var (shell, window, _) = await ShowAsync();
        try
        {
            var (query, view) = OpenQuery(shell, window, "SELECT 1;");
            query.History.IsOpen = true;
            await query.RunAsync();
            query.Text = "SELECT $ FROM orders;\nSELECT $ FROM orders LIMIT ten;";
            await query.RunAsync();
            await query.History.Pending;
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            Names("StatementList").Should().Equal("1, SELECT, 1 document", "2, SELECT, Failed");
            Names("HistoryList").Should().Equal(
                $"{query.History.Entries[0].TimeText}, failed, SELECT $ FROM orders; …",
                $"{query.History.Entries[1].TimeText}, SELECT 1;");

            IEnumerable<string> Names(string name)
            {
                var list = view.GetVisualDescendants().OfType<ListBox>().Single(box => box.Name == name);
                return Enumerable.Range(0, list.ItemCount).Select(index => ControlAutomationPeer.CreatePeerForElement(list.ContainerFromIndex(index)!).GetName());
            }
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    // The same gap on both sides of the box, and none for a check box that doesn't show.
    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task The_parameters_box_stands_clear_of_its_label_and_the_history_check_box(bool hasHistory)
    {
        var (shell, window, _) = await ShowAsync(hasHistory: hasHistory);
        try
        {
            var (_, view) = OpenQuery(shell, window, "SELECT 1;");
            var bar = view.GetVisualDescendants().OfType<Border>().Single(border => border.Name == "ParametersBar");
            var box = At(bar.GetVisualDescendants().OfType<TextBox>().Single());
            var label = At(bar.GetVisualDescendants().OfType<Label>().Single());
            var toggle = bar.GetVisualDescendants().OfType<CheckBox>().Single(check => check.Name == "HistoryToggle");
            var end = bar.Bounds.Width - bar.Padding.Right;

            (box.Left - label.Right).Should().BeApproximately(12, 0.5);
            toggle.IsVisible.Should().Be(hasHistory);
            if (hasHistory)
            {
                (At(toggle).Left - box.Right).Should().BeApproximately(12, 0.5);
                At(toggle).Right.Should().BeApproximately(end, 0.5, "the bar's padding is room enough on the right");
            }
            else
            {
                box.Right.Should().BeApproximately(end, 0.5);
            }

            Rect At(Control control) => new(control.TranslatePoint(default, bar)!.Value, control.Bounds.Size);
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task A_run_refused_before_it_starts_records_nothing()
    {
        var (shell, window, store) = await ShowAsync(ConnectionType.Shared);
        try
        {
            var (query, _) = OpenQuery(shell, window, "BEGIN;\nSELECT 1;");

            await query.RunAsync();
            query.RunError.Should().Be(SqlEditorViewModel.SharedTransactionsText);

            query.Text = "SELECT 1;";
            query.ParametersText = "{not json";
            await query.RunAsync();
            query.RunError.Should().NotBeNull();

            query.ParametersText = string.Empty;
            query.Text = "-- nothing";
            await query.RunAsync();
            query.Status.Should().Be(SqlEditorViewModel.NothingToRunText);

            await query.History.Pending;
            query.History.Entries.Should().BeEmpty();
            store.Load(query.Database.Options.Filename).Should().BeEmpty();
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task Run_again_replaces_the_text_as_one_undoable_edit_and_runs_it()
    {
        var (shell, window, _) = await ShowAsync();
        try
        {
            var (query, view) = OpenQuery(shell, window, "INSERT INTO orders VALUES {a: 1};");
            await query.RunAsync();
            await query.History.Pending;

            view.TextArea.Focus();
            view.Editor.Document.Replace(0, view.Editor.Document.TextLength, "SELECT 'draft';");
            Dispatcher.UIThread.RunJobs();
            view.Editor.Select(0, 6);
            query.History.Selected = query.History.Entries[0];

            await query.History.RunAgainCommand.ExecuteAsync(null);

            view.Editor.Text.Should().Be("INSERT INTO orders VALUES {a: 1};");
            query.Text.Should().Be(view.Editor.Text);
            query.StatementResults.Should().ContainSingle().Which.Summary.Should().Be("1 document affected", "the whole text ran, not the old selection");
            (await query.Database.Worker.RunAsync(database => database.GetCollection("orders").Count())).Should().Be(3);

            view.Editor.Undo().Should().BeTrue();
            view.Editor.Text.Should().Be("SELECT 'draft';", "one undo takes the whole replacement back");
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task Insert_puts_the_entry_at_the_caret()
    {
        var (shell, window, _) = await ShowAsync();
        try
        {
            var (query, view) = OpenQuery(shell, window, "SELECT 1;");
            await query.RunAsync();
            await query.History.Pending;

            view.Editor.Document.Text = "-- a\n-- b";
            view.Editor.CaretOffset = "-- a\n".Length;
            query.History.Selected = query.History.Entries[0];
            query.History.InsertCommand.CanExecute(null).Should().BeTrue();

            query.History.InsertCommand.Execute(null);

            view.Editor.Text.Should().Be("-- a\nSELECT 1;-- b");
            query.Text.Should().Be(view.Editor.Text);
            query.StatementResults.Should().ContainSingle("inserting doesn't run");
            view.Editor.Undo().Should().BeTrue();
            view.Editor.Text.Should().Be("-- a\n-- b");
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task The_history_survives_into_a_new_tab_on_a_new_store()
    {
        var (shell, window, _) = await ShowAsync();
        string database;
        try
        {
            var (query, _) = OpenQuery(shell, window, "SELECT 'kept';");
            database = query.Database.Options.Filename;
            await query.RunAsync();
            await query.History.Pending;
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }

        (shell, window, _) = await ShowAsync(database: database);
        try
        {
            var (query, _) = OpenQuery(shell, window, string.Empty);
            await query.History.Pending;

            Sqls(query).Should().Equal("SELECT 'kept';");
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task A_history_file_that_cannot_be_read_now_leaves_the_list_as_it_is()
    {
        var (shell, window, store) = await ShowAsync();
        try
        {
            var (query, _) = OpenQuery(shell, window, "SELECT 1;");
            await query.RunAsync();
            await query.History.Pending;
            Sqls(query).Should().Equal("SELECT 1;");

            using (new FileStream(store.Path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                query.Text = "SELECT 2;";
                await query.RunAsync();
                await query.History.Pending;
            }

            Sqls(query).Should().Equal("SELECT 1;");
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task Tabs_on_one_database_share_its_history()
    {
        var (shell, window, _) = await ShowAsync();
        try
        {
            var (first, _) = OpenQuery(shell, window, "SELECT 'first';");
            await first.RunAsync();
            await first.History.Pending;

            var (second, _) = OpenQuery(shell, window, "SELECT 'second';");
            await second.History.Pending;
            Sqls(second).Should().Equal("SELECT 'first';");

            await second.RunAsync();
            await second.History.Pending;
            Sqls(second).Should().Equal("SELECT 'second';", "SELECT 'first';");
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task Run_again_is_off_while_the_tab_runs()
    {
        var (shell, window, _) = await ShowAsync();
        try
        {
            var (query, _) = OpenQuery(shell, window, "SELECT 1;");
            await query.RunAsync();
            await query.History.Pending;
            query.History.Selected = query.History.Entries[0];
            query.History.RunAgainCommand.CanExecute(null).Should().BeTrue();
            var changes = 0;
            query.History.RunAgainCommand.CanExecuteChanged += (_, _) => changes++;

            var run = query.RunAsync();
            query.IsRunning.Should().BeTrue();
            query.History.RunAgainCommand.CanExecute(null).Should().BeFalse();
            await run;

            query.History.RunAgainCommand.CanExecute(null).Should().BeTrue();
            changes.Should().BeGreaterThanOrEqualTo(2, "the button is told when the run starts and ends");
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task The_picked_query_stays_picked_when_its_run_again_merges_with_it()
    {
        var (shell, window, _) = await ShowAsync();
        try
        {
            var (query, _) = OpenQuery(shell, window, "SELECT 1;");
            await query.RunAsync();
            await query.History.Pending;
            var first = query.History.Entries[0];
            query.History.Selected = first;

            await query.History.RunAgainCommand.ExecuteAsync(null);
            await query.History.Pending;

            query.History.Entries.Should().ContainSingle("the store merges a run of the newest query again");
            query.History.Entries[0].Should().NotBeSameAs(first);
            query.History.Selected.Should().BeSameAs(query.History.Entries[0]);

            // A pick that is gone from the list is dropped.
            query.Text = "SELECT 2;";
            await query.RunAsync();
            await query.History.Pending;
            query.History.Selected.Should().BeSameAs(query.History.Entries[1], "the picked entry is still there, now second");
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    private static List<string> Sqls(SqlEditorViewModel query) => query.History.Entries.Select(item => item.Sql).ToList();

    private async Task<(MainWindowViewModel Shell, MainWindow Window, QueryHistoryStore Store)> ShowAsync(
        ConnectionType connection = ConnectionType.Direct,
        string? database = null,
        bool hasHistory = true)
    {
        var file = database ?? _folder.CreateDatabase("orders.db", null, "orders");
        var store = new QueryHistoryStore(HistoryPath);
        var shell = new MainWindowViewModel([new WorkspaceFeature(), new SqlEditorFeature(null, hasHistory ? store : null, confirmSave: SqlEditorPrompts.DontSave)]);
        var window = new MainWindow { DataContext = shell, RequestedThemeVariant = ThemeVariant.Light };
        window.Show();
        try
        {
            await shell.OpenAsync(new ConnectionOptions(file) { Connection = connection });
            Dispatcher.UIThread.RunJobs();
            return (shell, window, store);
        }
        catch
        {
            window.Close();
            await shell.ShutdownAsync();
            throw;
        }
    }

    private static (SqlEditorViewModel Query, SqlEditorView View) OpenQuery(MainWindowViewModel shell, MainWindow window, string text)
    {
        var query = (SqlEditorViewModel)shell.OpenDocument(SqlEditorFeature.DocumentKind, shell.Workspace.Databases[0].Node);
        query.Text = text;
        Dispatcher.UIThread.RunJobs();
        var view = window.GetVisualDescendants().OfType<SqlEditorView>().Single(view => view.DataContext == query);
        return (query, view);
    }
}
