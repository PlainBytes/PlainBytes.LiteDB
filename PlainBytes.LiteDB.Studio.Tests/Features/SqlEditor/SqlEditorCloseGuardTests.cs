using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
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

public sealed class SqlEditorCloseGuardTests : IDisposable
{
    private const string OpenTransaction = "BEGIN;\nINSERT INTO orders VALUES {_id: 100, by: 'tab'};";

    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [AvaloniaFact]
    public async Task A_tab_without_a_transaction_closes_without_asking()
    {
        var confirm = new ConfirmSpy();
        var (shell, window, _) = await ShowAsync(confirm);
        try
        {
            var query = OpenQuery(shell);
            await RunAsync(query, "BEGIN;\nINSERT INTO orders VALUES {a: 1};\nCOMMIT;");

            (await shell.CloseDocumentAsync(query)).Should().BeTrue();

            confirm.Asks.Should().Be(0);
            shell.Documents.Should().BeEmpty();
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task Cancel_keeps_the_tab_and_its_transaction_and_rolling_back_closes_it()
    {
        var confirm = new ConfirmSpy();
        var (shell, window, file) = await ShowAsync(confirm);
        try
        {
            var query = OpenQuery(shell);
            await RunAsync(query, OpenTransaction);

            var closing = shell.CloseDocumentAsync(query);
            Dispatcher.UIThread.RunJobs();
            confirm.Asks.Should().Be(1);
            closing.IsCompleted.Should().BeFalse("the tab waits for the answer");
            confirm.Answer(false);

            (await closing).Should().BeFalse();
            shell.Documents.Should().Contain(query);
            query.IsInTransaction.Should().BeTrue("Cancel keeps the transaction");
            await RunAsync(query, "SELECT $ FROM orders;");
            query.StatementResults.Single().Values.Should().HaveCount(2, "the insert is still there");

            closing = shell.CloseDocumentAsync(query);
            Dispatcher.UIThread.RunJobs();
            confirm.Asks.Should().Be(2);
            confirm.Answer(true);

            (await closing).Should().BeTrue();
            confirm.Asks.Should().Be(2, "the close asked once");
            shell.Documents.Should().BeEmpty();
            query.IsInTransaction.Should().BeFalse();

            (await shell.CloseDatabaseAsync(shell.Workspace.Databases[0].Database)).Should().BeTrue();
            CountInFile(file).Should().Be(1, "the insert was rolled back");
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task Closing_the_tab_and_its_database_at_once_shares_one_question_and_rolls_back()
    {
        var confirm = new ConfirmSpy();
        var (shell, window, file) = await ShowAsync(confirm);
        try
        {
            var query = OpenQuery(shell);
            var other = OpenQuery(shell);
            await RunAsync(query, OpenTransaction);
            var database = query.Database;

            var closingTab = shell.CloseDocumentAsync(query);
            var closingDatabase = shell.CloseDatabaseAsync(database);
            Dispatcher.UIThread.RunJobs();

            confirm.Asks.Should().Be(1, "concurrent asks share one dialog");
            confirm.Answer(true);

            (await closingTab).Should().BeTrue();
            (await closingDatabase).Should().BeTrue();
            confirm.Asks.Should().Be(1);
            shell.Documents.Should().NotContain(other);
            shell.Workspace.Databases.Should().BeEmpty();

            CountInFile(file).Should().Be(1, "rolling back undid the insert");
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task Cancel_keeps_the_database_open_with_the_tab_and_its_transaction()
    {
        var confirm = new ConfirmSpy();
        var (shell, window, _) = await ShowAsync(confirm);
        try
        {
            var query = OpenQuery(shell);
            await RunAsync(query, OpenTransaction);

            var closing = shell.CloseDatabaseAsync(query.Database);
            Dispatcher.UIThread.RunJobs();
            confirm.Asks.Should().Be(1);
            confirm.Answer(false);

            (await closing).Should().BeFalse();
            shell.Workspace.Databases.Should().ContainSingle();
            shell.Documents.Should().Contain(query);
            query.IsInTransaction.Should().BeTrue();

            await RunAsync(query, "COMMIT;");
            (await shell.CloseDatabaseAsync(query.Database)).Should().BeTrue();
            confirm.Asks.Should().Be(1, "after the commit there is nothing to ask");
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task Rolling_back_stops_a_running_script_before_its_next_statement()
    {
        var confirm = new ConfirmSpy();
        var (shell, window, file) = await ShowAsync(confirm);
        var gate = new ManualResetEventSlim();
        try
        {
            var query = OpenQuery(shell);
            await RunAsync(query, OpenTransaction);

            // The first statement waits behind the gate until the answer is in.
            _ = query.Worker!.RunAsync(gate.Wait);
            query.Text = "INSERT INTO orders VALUES {_id: 101};\nCOMMIT;";
            var running = query.RunAsync();

            var closing = shell.CloseDocumentAsync(query);
            Dispatcher.UIThread.RunJobs();
            confirm.Answer(true);
            Dispatcher.UIThread.RunJobs();
            closing.IsCompleted.Should().BeFalse("the statement in progress finishes first");

            gate.Set();
            (await closing).Should().BeTrue();
            running.IsCompleted.Should().BeTrue();
            query.StatementResults.Should().ContainSingle("the COMMIT did not run");

            (await shell.CloseDatabaseAsync(query.Database)).Should().BeTrue();
            CountInFile(file).Should().Be(1, "both inserts were rolled back");
        }
        finally
        {
            gate.Set();
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task Closing_the_window_asks_once_then_rolls_back()
    {
        var confirm = new ConfirmSpy();
        var (shell, window, file) = await ShowAsync(confirm);
        var closed = false;
        window.Closed += (_, _) => closed = true;
        try
        {
            var query = OpenQuery(shell);
            await RunAsync(query, OpenTransaction);

            window.Close();
            Dispatcher.UIThread.RunJobs();
            window.Close();
            Dispatcher.UIThread.RunJobs();
            confirm.Asks.Should().Be(1, "closing again while it asks does not ask twice");
            closed.Should().BeFalse();

            confirm.Answer(true);
            await UiWait.UntilAsync(() => closed);

            confirm.Asks.Should().Be(1);
            shell.Workspace.Databases.Should().BeEmpty();
            CountInFile(file).Should().Be(1, "the transaction was rolled back");
        }
        finally
        {
            confirm.AnswerAll(true);
            if (!closed)
            {
                window.Close();
            }

            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task The_dialog_names_the_tab_and_answers_with_its_buttons()
    {
        var rolledBack = new ConfirmCloseDialog("Query 1 · orders.db") { RequestedThemeVariant = ThemeVariant.Light };
        rolledBack.Show();
        try
        {
            Named<TextBlock>(rolledBack, "MessageText").Text.Should().Be("Query 1 · orders.db has an open transaction. Closing rolls back its changes.");
            rolledBack.GetVisualDescendants().OfType<Border>().Should().Contain(border => border.Classes.Contains("dialog"));
            var rollBack = Named<Button>(rolledBack, "RollBackButton");
            rollBack.Content.Should().Be("Roll back and close");
            Named<Button>(rolledBack, "CancelButton").Content.Should().Be("Cancel");

            rollBack.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            (await rolledBack.Result).Should().BeTrue();
            rolledBack.IsVisible.Should().BeFalse("the dialog closed");
        }
        finally
        {
            rolledBack.Close();
        }

        var cancelled = new ConfirmCloseDialog("Query 2 · orders.db");
        cancelled.Show();
        Named<Button>(cancelled, "CancelButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        (await cancelled.Result).Should().BeFalse();

        var dismissed = new ConfirmCloseDialog("Query 3 · orders.db");
        dismissed.Show();
        dismissed.Close();
        (await dismissed.Result).Should().BeFalse("closing the dialog keeps the tab");
    }

    private async Task<(MainWindowViewModel Shell, MainWindow Window, string File)> ShowAsync(ConfirmSpy confirm)
    {
        var file = _folder.CreateDatabase("orders.db", null, "orders");
        var shell = new MainWindowViewModel([new WorkspaceFeature(), new SqlEditorFeature(confirm.AskAsync)]);
        var window = new MainWindow { DataContext = shell, RequestedThemeVariant = ThemeVariant.Light };
        window.Show();
        try
        {
            await shell.OpenAsync(new ConnectionOptions(file));
            Dispatcher.UIThread.RunJobs();
            return (shell, window, file);
        }
        catch
        {
            window.Close();
            await shell.ShutdownAsync();
            throw;
        }
    }

    private static SqlEditorViewModel OpenQuery(MainWindowViewModel shell)
    {
        var query = (SqlEditorViewModel)shell.OpenDocument(SqlEditorFeature.DocumentKind, shell.Workspace.Databases[0].Node);
        Dispatcher.UIThread.RunJobs();
        return query;
    }

    private static async Task RunAsync(SqlEditorViewModel query, string sql)
    {
        query.Text = sql;
        query.SelectionLength = 0;
        await query.RunAsync();
        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>Opens the closed file again and counts its orders, to see what was written to it.</summary>
    private static int CountInFile(string file)
    {
        using var database = new LiteDatabase(file);
        return database.GetCollection("orders").Count();
    }

    private static T Named<T>(Control root, string name)
        where T : Control =>
        root.GetVisualDescendants().OfType<T>().Single(control => control.Name == name);

    /// <summary>The close prompt: counts the asks and answers each when the test says.</summary>
    private sealed class ConfirmSpy
    {
        private TaskCompletionSource<bool> _answer = new();
        private bool? _always;

        public int Asks { get; private set; }

        public Task<bool> AskAsync(SqlEditorViewModel query)
        {
            Asks++;
            if (_always is { } always)
            {
                return Task.FromResult(always);
            }

            _answer = new TaskCompletionSource<bool>();
            return _answer.Task;
        }

        public void Answer(bool rollBack) => _answer.TrySetResult(rollBack);

        /// <summary>Answers the pending ask and every later one.</summary>
        public void AnswerAll(bool rollBack)
        {
            _always = rollBack;
            Answer(rollBack);
        }
    }
}
