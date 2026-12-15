using System.Collections.Specialized;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AvaloniaEdit;
using AvaloniaEdit.Editing;
using AwesomeAssertions;
using CommunityToolkit.Mvvm.Input;
using PlainBytes.LiteDB.Studio.Features.SqlEditor;
using PlainBytes.LiteDB.Studio.Features.Workspace;
using PlainBytes.LiteDB.Studio.Services;
using PlainBytes.LiteDB.Studio.Shell;
using PlainBytes.LiteDB.Studio.Tests.Services;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Features.SqlEditor;

public sealed class SqlEditorRunTests : IDisposable
{
    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [AvaloniaFact]
    public async Task F5_in_the_editor_runs_every_statement_and_shows_the_picked_result()
    {
        var (shell, window) = await ShowAsync();
        try
        {
            var (query, view) = OpenQuery(shell, window, "SELECT $ FROM orders;\nINSERT INTO orders VALUES {a: 1};\nPRAGMA USER_VERSION;");
            view.TextArea.Focus().Should().BeTrue();

            Press(window, SqlEditorFeature.RunGesture);
            await UiWait.UntilAsync(() => !query.IsRunning);

            query.StatementResults.Select(result => (result.CommandText, result.Summary)).Should().Equal(
                ("SELECT", "1 document"),
                ("INSERT", "1 document affected"),
                ("PRAGMA", "1 value"));
            query.Status.Should().Be("Ran 3 statements");
            query.Worker.Should().NotBeNull().And.NotBeSameAs(query.Database.Worker, "a direct connection gives the tab its own worker");
            (await query.Database.Worker.RunAsync(database => database.GetCollection("orders").Count()))
                .Should().Be(2, "the key ran the statements once");

            query.SelectedResult.Should().BeSameAs(query.StatementResults[2]);
            query.Results.IsScalar.Should().BeTrue();
            query.Results.Values.Should().Equal(new BsonValue(0));

            query.SelectedResult = query.StatementResults[0];
            Dispatcher.UIThread.RunJobs();
            query.Results.IsScalar.Should().BeFalse();
            query.Results.Values.Single()["name"].AsString.Should().Be("orders");
            Named<ContentControl>(view, "Results").IsVisible.Should().BeTrue();

            query.SelectedResult = query.StatementResults[1];
            Dispatcher.UIThread.RunJobs();
            Named<ContentControl>(view, "Results").IsVisible.Should().BeFalse();
            var affected = Named<TextBlock>(view, "AffectedText");
            affected.IsVisible.Should().BeTrue();
            affected.Text.Should().Be("1 document affected");
            affected.FontFamily.Name.Should().Be("JetBrains Mono");

            var list = Named<ListBox>(view, "StatementList");
            list.SelectedItem.Should().BeSameAs(query.StatementResults[1]);
            list.SelectedItem = query.StatementResults[0];
            query.SelectedResult.Should().BeSameAs(query.StatementResults[0], "the user picks the result from the list");
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task Run_takes_the_selection_and_the_shortcut_for_the_current_statement_takes_the_caret()
    {
        var (shell, window) = await ShowAsync();
        try
        {
            const string sql = "SELECT 1;\nSELECT 2;\nSELECT 3;";
            var (query, view) = OpenQuery(shell, window, sql);
            view.TextArea.Focus();

            var second = sql.IndexOf("SELECT 2", StringComparison.Ordinal);
            view.Editor.Select(second, sql.Length - second);
            Press(window, SqlEditorFeature.RunGesture);
            await UiWait.UntilAsync(() => !query.IsRunning);

            query.StatementResults.Select(Expression).Should().Equal(2, 3);

            view.Editor.Select(second + 3, 0);
            view.Editor.CaretOffset = second + 3;
            Press(window, SqlEditorFeature.RunCurrentStatementGesture);
            await UiWait.UntilAsync(() => !query.IsRunning);

            query.StatementResults.Select(Expression).Should().Equal(2);
            query.Status.Should().Be("Ran 1 statement");
            query.Text.Should().Be(sql, "the shortcut did not reach the editor as a new line");

            // A rectangular selection is no run of text: Run takes everything.
            view.TextArea.Selection = new RectangleSelection(view.TextArea, new TextViewPosition(2, 1), new TextViewPosition(3, 4));
            Dispatcher.UIThread.RunJobs();
            view.TextArea.Selection.IsEmpty.Should().BeFalse();
            Press(window, SqlEditorFeature.RunGesture);
            await UiWait.UntilAsync(() => !query.IsRunning);
            query.StatementResults.Select(Expression).Should().Equal(1, 2, 3);

            query.Text = "-- nothing here";
            await query.RunAsync();
            query.StatementResults.Should().BeEmpty();
            query.Status.Should().Be(SqlEditorViewModel.NothingToRunText);
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task A_bad_statement_stops_the_run_with_the_error_underlined_and_the_next_run_works()
    {
        var (shell, window) = await ShowAsync();
        try
        {
            const string sql = "INSERT INTO orders VALUES {a: 1};\nSELECT $ FROM orders LIMIT ten;\nINSERT INTO orders VALUES {a: 2};";
            var (query, view) = OpenQuery(shell, window, sql);

            await query.RunAsync();

            query.StatementResults.Should().HaveCount(2);
            query.StatementResults[0].Kind.Should().Be(StatementResultKind.Affected);
            query.Status.Should().Be("Stopped at statement 2 of 3");
            query.SelectedResult.Should().BeSameAs(query.StatementResults[1]);
            var error = Named<TextBlock>(view, "ErrorText");
            error.IsVisible.Should().BeTrue();
            error.Text.Should().StartWith("Statement 2 failed. Unexpected token `ten`");
            error.Classes.Should().Contain("error");
            Named<ContentControl>(view, "Results").IsVisible.Should().BeFalse();

            view.UnderlinedError.Should().NotBeNull();
            var underlined = view.UnderlinedError!.Value;
            sql.Substring(underlined.Offset, underlined.Length).Should().Be("ten");
            underlined.Offset.Should().Be(sql.IndexOf("ten", StringComparison.Ordinal));
            (await query.Database.Worker.RunAsync(database => database.GetCollection("orders").Count())).Should().Be(2);
            shell.ErrorBanner.IsVisible.Should().BeFalse("the error shows in the tab");

            // A selection's error is underlined where it sits in the whole text.
            var start = sql.IndexOf("SELECT", StringComparison.Ordinal);
            view.Editor.Select(start, sql.Length - start);
            await query.RunAsync();
            query.StatementResults.Should().ContainSingle().Which.IsError.Should().BeTrue();
            view.UnderlinedError!.Value.Offset.Should().Be(sql.IndexOf("ten", StringComparison.Ordinal));

            view.Editor.Select(0, 0);
            view.Editor.Document.Replace(sql.IndexOf("ten", StringComparison.Ordinal), 3, "10");
            Dispatcher.UIThread.RunJobs();
            view.UnderlinedError.Should().BeNull("editing clears the underline");

            await query.RunAsync();
            query.StatementResults.Should().HaveCount(3).And.OnlyContain(result => !result.IsError);
            query.Status.Should().Be("Ran 3 statements");
            Named<TextBlock>(view, "ErrorText").IsVisible.Should().BeFalse();
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task While_running_the_run_commands_are_disabled_and_the_tab_says_which_statement_runs()
    {
        var (shell, window) = await ShowAsync(ConnectionType.Shared);
        var first = new ManualResetEventSlim();
        var second = new ManualResetEventSlim();
        try
        {
            var (query, view) = OpenQuery(shell, window, "SELECT 1;\nSELECT 2;\nSELECT 3;\nSELECT 4;\nSELECT 5;");
            var run = MenuCommand(shell, SqlEditorFeature.RunHeader);
            var current = MenuCommand(shell, SqlEditorFeature.RunCurrentStatementHeader);
            run.CanExecute(null).Should().BeTrue();
            current.CanExecute(null).Should().BeTrue();

            var database = query.Database.Worker;
            _ = database.RunAsync(first.Wait);
            var running = run.ExecuteAsync(null);
            Dispatcher.UIThread.RunJobs();
            _ = database.RunAsync(second.Wait);

            query.Worker.Should().BeSameAs(database, "a shared connection runs everything on the database's worker");
            query.IsRunning.Should().BeTrue();
            run.CanExecute(null).Should().BeFalse();
            current.CanExecute(null).Should().BeFalse();
            query.Status.Should().Be("Running statement 1 of 5");
            Named<TextBlock>(view, "StatusText").Text.Should().Be("Running statement 1 of 5");

            first.Set();
            await UiWait.UntilAsync(() => query.StatementResults.Count == 1);
            query.Status.Should().Be("Running statement 2 of 5");
            run.CanExecute(null).Should().BeFalse();

            second.Set();
            await running;
            await UiWait.UntilAsync(() => run.CanExecute(null));
            current.CanExecute(null).Should().BeTrue();
            query.StatementResults.Should().HaveCount(5);
            query.Status.Should().Be("Ran 5 statements");
        }
        finally
        {
            first.Set();
            second.Set();
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task The_query_menu_runs_the_active_sql_tab_and_is_disabled_without_one()
    {
        var (shell, window) = await ShowAsync();
        try
        {
            var items = shell.Menus.Single(menu => menu.Header == SqlEditorFeature.QueryMenu).Items;
            items.Select(item => item.Header).Should().Equal(SqlEditorFeature.RunHeader, SqlEditorFeature.RunCurrentStatementHeader);
            items[0].Gesture.Should().Be(new KeyGesture(Key.F5));
            items[1].Gesture.Should().Be(SqlEditorFeature.RunCurrentStatementGesture);
            var run = MenuCommand(shell, SqlEditorFeature.RunHeader);
            var current = MenuCommand(shell, SqlEditorFeature.RunCurrentStatementHeader);

            run.CanExecute(null).Should().BeFalse("no tab is open");
            current.CanExecute(null).Should().BeFalse();

            var (query, _) = OpenQuery(shell, window, "SELECT 1;\nSELECT 2;");
            run.CanExecute(null).Should().BeTrue();

            var other = new OtherDocument();
            shell.OpenDocument(other);
            run.CanExecute(null).Should().BeFalse("the active tab is not a SQL tab");
            current.CanExecute(null).Should().BeFalse();

            shell.OpenDocument(query);
            await run.ExecuteAsync(null);
            query.StatementResults.Should().HaveCount(2);

            query.CaretOffset = query.Text.Length;
            await current.ExecuteAsync(null);
            query.StatementResults.Should().ContainSingle().Which.Statement.Text.Should().Be("SELECT 2;");
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task Closing_a_tab_waits_for_the_statement_in_progress_then_ends_its_worker()
    {
        var (shell, window) = await ShowAsync();
        var gate = new ManualResetEventSlim();
        try
        {
            var (query, _) = OpenQuery(shell, window, "INSERT INTO orders VALUES {a: 1};\nINSERT INTO orders VALUES {a: 2};");
            var running = query.RunAsync();
            var worker = query.Worker!;
            _ = worker.RunAsync(gate.Wait);

            var closing = shell.CloseDocumentAsync(query);
            Dispatcher.UIThread.RunJobs();
            closing.IsCompleted.Should().BeFalse("the tab waits for its run");
            worker.IsRunning.Should().BeTrue();

            gate.Set();
            (await closing).Should().BeTrue();

            running.IsCompleted.Should().BeTrue();
            query.StatementResults.Should().ContainSingle("closing stopped the run before statement 2");
            worker.IsRunning.Should().BeFalse("the tab ended its worker");
            query.Worker.Should().BeNull();
            query.CanRun.Should().BeFalse();
            query.Database.Worker.IsRunning.Should().BeTrue("the database stays open");
            (await query.Database.Worker.RunAsync(database => database.GetCollection("orders").Count())).Should().Be(2);
        }
        finally
        {
            gate.Set();
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task Closing_a_tab_stops_its_run_after_the_statement_in_progress()
    {
        var (shell, window) = await ShowAsync();
        var gate = new ManualResetEventSlim();
        try
        {
            var (query, _) = OpenQuery(
                shell,
                window,
                string.Join('\n', Enumerable.Range(1, 4).Select(i => $"INSERT INTO orders VALUES {{a: {i}}};")));
            var running = query.RunAsync();
            var worker = query.Worker!;
            _ = worker.RunAsync(gate.Wait);
            await UiWait.UntilAsync(() => query.StatementResults.Count == 1);
            query.Status.Should().Be("Running statement 2 of 4");

            var closing = shell.CloseDocumentAsync(query);
            Dispatcher.UIThread.RunJobs();
            closing.IsCompleted.Should().BeFalse("statement 2 is in progress");

            gate.Set();
            (await closing).Should().BeTrue();

            running.IsCompleted.Should().BeTrue();
            query.StatementResults.Should().HaveCount(2);
            query.Status.Should().Be("Stopped after statement 2 of 4. 2 statements did not run");
            worker.IsRunning.Should().BeFalse();
            (await query.Database.Worker.RunAsync(database => database.GetCollection("orders").Count()))
                .Should().Be(3, "statements 3 and 4 did not write");
        }
        finally
        {
            gate.Set();
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task Closing_a_tab_as_a_statement_finishes_stops_the_run_before_the_next_one()
    {
        var (shell, window) = await ShowAsync();
        try
        {
            var (query, _) = OpenQuery(shell, window, "INSERT INTO orders VALUES {a: 1};\nINSERT INTO orders VALUES {a: 2};");
            ValueTask closing = default;
            var closed = false;

            // The results grow inside the run's finished callback, on the UI thread, just before
            // the run checks its token for the next statement: the tab closes right there.
            query.StatementResults.CollectionChanged += (_, e) =>
            {
                if (!closed && e.Action == NotifyCollectionChangedAction.Add)
                {
                    closed = true;
                    closing = query.DisposeAsync();
                }
            };

            await query.RunAsync();
            await closing;

            query.StatementResults.Should().ContainSingle("closing stopped the run before statement 2");
            (await query.Database.Worker.RunAsync(database => database.GetCollection("orders").Count()))
                .Should().Be(2, "statement 2 did not write");
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task Closing_a_shared_tab_leaves_the_database_worker_running()
    {
        var (shell, window) = await ShowAsync(ConnectionType.Shared);
        try
        {
            var (query, _) = OpenQuery(shell, window, "SELECT 1;");
            await query.RunAsync();

            (await shell.CloseDocumentAsync(query)).Should().BeTrue();

            query.Database.Worker.IsRunning.Should().BeTrue();
            (await query.Database.Worker.RunAsync(database => database.GetCollection("orders").Count())).Should().Be(1);
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    private async Task<(MainWindowViewModel Shell, MainWindow Window)> ShowAsync(ConnectionType connection = ConnectionType.Direct)
    {
        var file = _folder.CreateDatabase("orders.db", null, "orders");
        var shell = new MainWindowViewModel([new WorkspaceFeature(), new SqlEditorFeature(null, confirmSave: SqlEditorPrompts.DontSave)]);
        var window = new MainWindow { DataContext = shell, RequestedThemeVariant = ThemeVariant.Light };
        window.Show();
        try
        {
            await shell.OpenAsync(new ConnectionOptions(file) { Connection = connection });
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

    /// <summary>Opens a SQL tab with the text on the open database, activates it and returns its view.</summary>
    private static (SqlEditorViewModel Query, SqlEditorView View) OpenQuery(MainWindowViewModel shell, MainWindow window, string text)
    {
        var query = (SqlEditorViewModel)shell.OpenDocument(SqlEditorFeature.DocumentKind, shell.Workspace.Databases[0].Node);
        query.Text = text;
        Dispatcher.UIThread.RunJobs();
        var view = window.GetVisualDescendants().OfType<SqlEditorView>().Single(view => view.DataContext == query);
        return (query, view);
    }

    private static void Press(MainWindow window, KeyGesture gesture)
    {
        var modifiers = (RawInputModifiers)gesture.KeyModifiers;
        window.KeyPress(gesture.Key, modifiers, PhysicalKey.None, null);
        window.KeyRelease(gesture.Key, modifiers, PhysicalKey.None, null);
        Dispatcher.UIThread.RunJobs();
    }

    private static IAsyncRelayCommand MenuCommand(MainWindowViewModel shell, string header) =>
        (IAsyncRelayCommand)shell.Menus.Single(menu => menu.Header == SqlEditorFeature.QueryMenu).Items
            .Single(item => item.Header == header).Command!;

    private static T Named<T>(SqlEditorView view, string name)
        where T : Control =>
        view.GetVisualDescendants().OfType<T>().Single(control => control.Name == name);

    /// <summary>The value of a <c>SELECT n</c> result.</summary>
    private static int Expression(StatementResult result) => result.Values.Single()["expr"].AsInt32;

    private sealed class OtherDocument : IDocument
    {
        public string Title => "Other";
    }
}
