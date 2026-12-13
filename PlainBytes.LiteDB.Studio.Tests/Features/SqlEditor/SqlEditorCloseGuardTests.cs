using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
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
    private readonly SavePicker _picker = new();

    public void Dispose() => _folder.Dispose();

    [AvaloniaFact]
    public async Task The_starting_text_and_an_opened_file_close_without_asking()
    {
        var save = new SaveSpy();
        var (shell, window, _) = await ShowAsync(new ConfirmSpy(), save);
        try
        {
            var prefilled = (SqlEditorViewModel)shell.OpenDocument(SqlEditorFeature.DocumentKind, shell.Workspace.Databases[0].Collections.Items[0].Node);
            var script = _folder.File("daily.sql");
            File.WriteAllText(script, "SELECT 1;");
            var opened = await OpenScriptAsync(shell, script);
            var edited = OpenQuery(shell);
            edited.Text = "SELECT 2;";
            edited.Text = string.Empty;

            (await shell.CloseDocumentAsync(prefilled)).Should().BeTrue();
            (await shell.CloseDocumentAsync(opened)).Should().BeTrue();
            (await shell.CloseDocumentAsync(edited)).Should().BeTrue("text edited back to where it started is no change");

            save.Asks.Should().Be(0);
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task Cancel_keeps_a_tab_with_changes_and_dont_save_closes_it_without_writing()
    {
        var save = new SaveSpy();
        var (shell, window, _) = await ShowAsync(new ConfirmSpy(), save);
        try
        {
            var script = _folder.File("daily.sql");
            File.WriteAllText(script, "SELECT 1;");
            var query = await OpenScriptAsync(shell, script);
            query.Text = "SELECT 2;";

            var closing = shell.CloseDocumentAsync(query);
            Dispatcher.UIThread.RunJobs();
            save.Asks.Should().Be(1);
            save.Asked.Should().BeSameAs(query);
            closing.IsCompleted.Should().BeFalse("the tab waits for the answer");
            save.Answer(UnsavedChoice.Cancel);

            (await closing).Should().BeFalse();
            shell.Documents.Should().Contain(query);
            query.Text.Should().Be("SELECT 2;");

            closing = shell.CloseDocumentAsync(query);
            Dispatcher.UIThread.RunJobs();
            save.Answer(UnsavedChoice.DontSave);

            (await closing).Should().BeTrue();
            save.Asks.Should().Be(2);
            shell.Documents.Should().BeEmpty();
            File.ReadAllText(script).Should().Be("SELECT 1;");
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task Save_writes_a_tab_with_a_file_back_and_closes_it()
    {
        var save = new SaveSpy(UnsavedChoice.Save);
        var (shell, window, _) = await ShowAsync(new ConfirmSpy(), save);
        try
        {
            var script = _folder.File("daily.sql");
            File.WriteAllText(script, "SELECT 1;");
            var query = await OpenScriptAsync(shell, script);
            query.Text = "SELECT 2;";

            (await shell.CloseDocumentAsync(query)).Should().BeTrue();

            File.ReadAllText(script).Should().Be("SELECT 2;");
            _picker.Suggested.Should().BeEmpty("a tab with a file saves without asking where");
            shell.Documents.Should().BeEmpty();
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task Save_on_a_new_tab_asks_where_and_cancelling_that_keeps_the_tab()
    {
        var save = new SaveSpy(UnsavedChoice.Save);
        var (shell, window, _) = await ShowAsync(new ConfirmSpy(), save);
        try
        {
            var query = OpenQuery(shell);
            query.Text = "SELECT 3;";

            (await shell.CloseDocumentAsync(query)).Should().BeFalse("the file pick was cancelled");
            _picker.Suggested.Should().Equal("Query 1.sql");
            shell.Documents.Should().Contain(query);
            query.IsModified.Should().BeTrue();

            var path = _folder.File("kept.sql");
            _picker.Paths.Enqueue(path);
            (await shell.CloseDocumentAsync(query)).Should().BeTrue();

            File.ReadAllText(path).Should().Be("SELECT 3;");
            shell.Documents.Should().BeEmpty();
            save.Asks.Should().Be(2);
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task A_save_that_fails_on_closing_says_why_and_keeps_the_tab()
    {
        var save = new SaveSpy(UnsavedChoice.Save);
        var (shell, window, _) = await ShowAsync(new ConfirmSpy(), save);
        var script = _folder.File("locked.sql");
        try
        {
            File.WriteAllText(script, "SELECT 1;");
            var query = await OpenScriptAsync(shell, script);
            File.SetAttributes(script, FileAttributes.ReadOnly);
            query.Text = "SELECT 2;";

            (await shell.CloseDocumentAsync(query)).Should().BeFalse();

            shell.ErrorBanner.Message.Should().Be("The script could not be saved to locked.sql. locked.sql is read-only.");
            shell.Documents.Should().Contain(query);
            query.Text.Should().Be("SELECT 2;");
            query.IsModified.Should().BeTrue();
            File.ReadAllText(script).Should().Be("SELECT 1;");
        }
        finally
        {
            File.SetAttributes(script, FileAttributes.Normal);
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task The_save_question_comes_before_the_transaction_question_and_either_cancel_keeps_the_tab()
    {
        var confirm = new ConfirmSpy();
        var save = new SaveSpy();
        var (shell, window, file) = await ShowAsync(confirm, save);
        try
        {
            var query = OpenQuery(shell);
            await RunAsync(query, OpenTransaction);

            var closing = shell.CloseDocumentAsync(query);
            Dispatcher.UIThread.RunJobs();
            (save.Asks, confirm.Asks).Should().Be((1, 0), "the save question comes first");
            save.Answer(UnsavedChoice.DontSave);
            Dispatcher.UIThread.RunJobs();
            (save.Asks, confirm.Asks).Should().Be((1, 1));
            confirm.Answer(false);

            (await closing).Should().BeFalse("Cancel at the transaction question keeps the tab");
            shell.Documents.Should().Contain(query);
            query.IsInTransaction.Should().BeTrue();

            closing = shell.CloseDocumentAsync(query);
            Dispatcher.UIThread.RunJobs();
            save.Answer(UnsavedChoice.DontSave);
            Dispatcher.UIThread.RunJobs();
            confirm.Answer(true);

            (await closing).Should().BeTrue();
            (save.Asks, confirm.Asks).Should().Be((2, 2));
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
    public async Task Closing_the_tab_and_its_database_at_once_asks_about_the_changes_once()
    {
        var save = new SaveSpy();
        var (shell, window, _) = await ShowAsync(new ConfirmSpy(), save);
        try
        {
            var query = OpenQuery(shell);
            query.Text = "SELECT 1;";

            var closingTab = shell.CloseDocumentAsync(query);
            var closingDatabase = shell.CloseDatabaseAsync(query.Database);
            Dispatcher.UIThread.RunJobs();
            save.Asks.Should().Be(1, "concurrent asks share one answer");
            save.Answer(UnsavedChoice.DontSave);

            (await closingTab).Should().BeTrue();
            (await closingDatabase).Should().BeTrue();
            save.Asks.Should().Be(1);
            shell.Workspace.Databases.Should().BeEmpty();
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task Closing_a_database_asks_each_tab_in_turn_and_one_cancel_stops_it()
    {
        var save = new SaveSpy();
        var (shell, window, _) = await ShowAsync(new ConfirmSpy(), save);
        try
        {
            var first = OpenQuery(shell);
            var second = OpenQuery(shell);
            first.Text = "SELECT 1;";
            second.Text = "SELECT 2;";

            var closing = shell.CloseDatabaseAsync(first.Database);
            Dispatcher.UIThread.RunJobs();
            save.Asked.Should().BeSameAs(first);
            save.Answer(UnsavedChoice.DontSave);
            // The first tab closes, its worker ending off the UI thread, before the next one asks.
            await UiWait.UntilAsync(() => save.Asks == 2);
            save.Asked.Should().BeSameAs(second, "the next tab asks once the first has answered");
            save.Answer(UnsavedChoice.Cancel);

            (await closing).Should().BeFalse();
            shell.Workspace.Databases.Should().ContainSingle();
            shell.Documents.Should().Equal(second);
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task Closing_the_window_asks_each_tab_with_changes_and_one_cancel_keeps_it_open()
    {
        var save = new SaveSpy();
        var (shell, window, _) = await ShowAsync(new ConfirmSpy(), save);
        var closed = false;
        window.Closed += (_, _) => closed = true;
        try
        {
            var first = OpenQuery(shell);
            var second = OpenQuery(shell);
            first.Text = "SELECT 1;";
            second.Text = "SELECT 2;";

            window.Close();
            Dispatcher.UIThread.RunJobs();
            save.Asked.Should().BeSameAs(first);
            save.Answer(UnsavedChoice.DontSave);
            await UiWait.UntilAsync(() => save.Asks == 2);
            save.Asked.Should().BeSameAs(second);
            save.Answer(UnsavedChoice.Cancel);
            Dispatcher.UIThread.RunJobs();

            closed.Should().BeFalse();
            shell.Documents.Should().Equal(first, second);

            save.AnswerAll(UnsavedChoice.DontSave);
            window.Close();
            await UiWait.UntilAsync(() => closed);
            save.Asks.Should().Be(4, "the cancelled close made the first tab forget its Don't save");
            shell.Workspace.Databases.Should().BeEmpty();
        }
        finally
        {
            save.AnswerAll(UnsavedChoice.DontSave);
            if (!closed)
            {
                window.Close();
            }

            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task What_changes_or_opens_while_a_tab_rolls_back_is_asked_about_before_the_window_closes()
    {
        var confirm = new ConfirmSpy();
        var save = new SaveSpy();
        var (shell, window, _) = await ShowAsync(confirm, save);
        var gate = new ManualResetEventSlim();
        var closed = false;
        window.Closed += (_, _) => closed = true;
        try
        {
            var a = OpenQuery(shell);
            a.Text = "SELECT 'a';";
            var b = OpenQuery(shell);
            await RunAsync(b, OpenTransaction);
            // B's next statement waits behind the gate, so its rollback waits for it.
            _ = b.Worker!.RunAsync(gate.Wait);
            b.Text = "INSERT INTO orders VALUES {_id: 101};";
            _ = b.RunAsync();

            window.Close();
            Dispatcher.UIThread.RunJobs();
            save.Asked.Should().BeSameAs(a);
            save.Answer(UnsavedChoice.DontSave);
            await UiWait.UntilAsync(() => save.Asks == 2);
            save.Asked.Should().BeSameAs(b);
            save.Answer(UnsavedChoice.DontSave);
            await UiWait.UntilAsync(() => confirm.Asks == 1);
            confirm.Answer(true);
            Dispatcher.UIThread.RunJobs();

            // While B waits, the window is live: A changes and C opens with text.
            a.Text = "SELECT 'a, changed';";
            var c = OpenQuery(shell);
            c.Text = "SELECT 'c';";
            gate.Set();

            await UiWait.UntilAsync(() => save.Asks == 3);
            save.Asked.Should().BeSameAs(a, "A changed after its Don't save");
            save.Answer(UnsavedChoice.Cancel);
            await UiWait.UntilAsync(() => !b.IsInTransaction && b.Worker is not null && !b.IsRunning);
            Dispatcher.UIThread.RunJobs();
            closed.Should().BeFalse("Cancel keeps the window open");
            shell.Documents.Should().Equal(a, b, c);
            a.Text.Should().Be("SELECT 'a, changed';");

            // Closing again: the cancelled close made B forget its Don't save, so A, B and then C, for the first time, ask.
            window.Close();
            await UiWait.UntilAsync(() => save.Asks == 4);
            save.Asked.Should().BeSameAs(a);
            save.Answer(UnsavedChoice.DontSave);
            await UiWait.UntilAsync(() => save.Asks == 5);
            save.Asked.Should().BeSameAs(b);
            save.Answer(UnsavedChoice.DontSave);
            await UiWait.UntilAsync(() => save.Asks == 6);
            save.Asked.Should().BeSameAs(c, "B's transaction is gone, so the close moves on to C");
            save.Answer(UnsavedChoice.Cancel);
            Dispatcher.UIThread.RunJobs();
            closed.Should().BeFalse("Cancel on the new tab keeps the window open too");
            shell.Documents.Should().Equal(a, b, c);

            save.AnswerAll(UnsavedChoice.DontSave);
            window.Close();
            await UiWait.UntilAsync(() => closed);
            confirm.Asks.Should().Be(1);
        }
        finally
        {
            gate.Set();
            save.AnswerAll(UnsavedChoice.DontSave);
            confirm.AnswerAll(true);
            if (!closed)
            {
                window.Close();
            }

            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task A_tab_asks_again_after_a_cancelled_window_close_or_database_close()
    {
        var confirm = new ConfirmSpy();
        var save = new SaveSpy();
        var (shell, window, _) = await ShowAsync(confirm, save);
        var closed = false;
        window.Closed += (_, _) => closed = true;
        try
        {
            var first = OpenQuery(shell);
            var second = OpenQuery(shell);
            first.Text = "SELECT 1;";
            second.Text = "SELECT 2;";

            // The window: the first says Don't save, the second cancels.
            window.Close();
            Dispatcher.UIThread.RunJobs();
            save.Answer(UnsavedChoice.DontSave);
            await UiWait.UntilAsync(() => save.Asks == 2);
            save.Answer(UnsavedChoice.Cancel);
            Dispatcher.UIThread.RunJobs();
            closed.Should().BeFalse();

            var closingFirst = shell.CloseDocumentAsync(first);
            Dispatcher.UIThread.RunJobs();
            save.Asks.Should().Be(3, "the cancelled window close made the first tab forget its Don't save");
            save.Asked.Should().BeSameAs(first);
            save.Answer(UnsavedChoice.Cancel);
            (await closingFirst).Should().BeFalse();

            // The database: the second says Don't save but cancels at its transaction question.
            await RunAsync(second, OpenTransaction);
            var closing = shell.CloseDatabaseAsync(second.Database);
            Dispatcher.UIThread.RunJobs();
            save.Asked.Should().BeSameAs(first);
            save.Answer(UnsavedChoice.DontSave);
            await UiWait.UntilAsync(() => save.Asked == second);
            save.Answer(UnsavedChoice.DontSave);
            await UiWait.UntilAsync(() => confirm.Asks == 1);
            confirm.Answer(false);
            (await closing).Should().BeFalse();
            shell.Documents.Should().Equal(second);

            var asks = save.Asks;
            var closingSecond = shell.CloseDocumentAsync(second);
            Dispatcher.UIThread.RunJobs();
            save.Asks.Should().Be(asks + 1, "the cancelled database close made the second tab forget its Don't save");
            save.Asked.Should().BeSameAs(second);
            save.Answer(UnsavedChoice.Cancel);
            (await closingSecond).Should().BeFalse();
        }
        finally
        {
            save.AnswerAll(UnsavedChoice.DontSave);
            confirm.AnswerAll(true);
            if (!closed)
            {
                window.Close();
            }

            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task The_save_dialog_names_the_tab_and_answers_with_its_buttons_and_escape()
    {
        var saved = new ConfirmSaveDialog("daily.sql · orders.db") { RequestedThemeVariant = ThemeVariant.Light };
        saved.Show();
        try
        {
            Named<TextBlock>(saved, "MessageText").Text.Should().Be("daily.sql · orders.db has changes that are not saved. Closing without saving loses them.");
            saved.GetVisualDescendants().OfType<Border>().Should().Contain(border => border.Classes.Contains("dialog"));
            Named<Button>(saved, "SaveButton").Content.Should().Be("Save");
            Named<Button>(saved, "DontSaveButton").Content.Should().Be("Don't save");
            Named<Button>(saved, "CancelButton").Content.Should().Be("Cancel");

            Named<Button>(saved, "SaveButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            (await saved.Result).Should().Be(UnsavedChoice.Save);
            saved.IsVisible.Should().BeFalse("the dialog closed");
        }
        finally
        {
            saved.Close();
        }

        var dropped = new ConfirmSaveDialog("Query 1 · orders.db");
        dropped.Show();
        Named<Button>(dropped, "DontSaveButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        (await dropped.Result).Should().Be(UnsavedChoice.DontSave);

        var escaped = new ConfirmSaveDialog("Query 2 · orders.db");
        escaped.Show();
        Dispatcher.UIThread.RunJobs();
        escaped.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        Dispatcher.UIThread.RunJobs();
        (await escaped.Result).Should().Be(UnsavedChoice.Cancel, "Escape is Cancel");
        escaped.IsVisible.Should().BeFalse("Escape closed the dialog");

        var dismissed = new ConfirmSaveDialog("Query 3 · orders.db");
        dismissed.Show();
        dismissed.Close();
        (await dismissed.Result).Should().Be(UnsavedChoice.Cancel, "closing the dialog keeps the tab");
    }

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

    private async Task<(MainWindowViewModel Shell, MainWindow Window, string File)> ShowAsync(ConfirmSpy confirm, SaveSpy? save = null)
    {
        var file = _folder.CreateDatabase("orders.db", null, "orders");
        save ??= new SaveSpy(UnsavedChoice.DontSave);
        var shell = new MainWindowViewModel([new WorkspaceFeature(), new SqlEditorFeature(confirm.AskAsync, picker: _picker, confirmSave: save.AskAsync)]);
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

    private async Task<SqlEditorViewModel> OpenScriptAsync(MainWindowViewModel shell, string path)
    {
        _picker.Opens.Enqueue(path);
        shell.SelectedNode = shell.Workspace.Databases[0].Node;
        var open = (CommunityToolkit.Mvvm.Input.IAsyncRelayCommand)shell.Menus.Single(menu => menu.Header == SqlEditorFeature.Menu).Items
            .Single(item => item.Header == SqlEditorFeature.OpenScriptHeader).Command!;
        await open.ExecuteAsync(null);
        Dispatcher.UIThread.RunJobs();
        return (SqlEditorViewModel)shell.ActiveDocument!;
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

    /// <summary>The unsaved-changes prompt: counts the asks and answers each when the test says, or always the same.</summary>
    private sealed class SaveSpy(UnsavedChoice? always = null)
    {
        private TaskCompletionSource<UnsavedChoice> _answer = new();
        private UnsavedChoice? _always = always;

        public int Asks { get; private set; }

        /// <summary>The tab asked about last.</summary>
        public SqlEditorViewModel? Asked { get; private set; }

        public Task<UnsavedChoice> AskAsync(SqlEditorViewModel query)
        {
            Asks++;
            Asked = query;
            if (_always is { } choice)
            {
                return Task.FromResult(choice);
            }

            _answer = new TaskCompletionSource<UnsavedChoice>();
            return _answer.Task;
        }

        public void Answer(UnsavedChoice choice) => _answer.TrySetResult(choice);

        /// <summary>Answers the pending ask and every later one.</summary>
        public void AnswerAll(UnsavedChoice choice)
        {
            _always = choice;
            Answer(choice);
        }
    }

    /// <summary>Opens the queued scripts, and saves to the queued paths or, once they run out, cancels.</summary>
    private sealed class SavePicker : ISqlScriptPicker
    {
        public Queue<string> Opens { get; } = new();

        public Queue<string> Paths { get; } = new();

        public List<string> Suggested { get; } = [];

        public Task<string?> PickOpenAsync() => Task.FromResult(Opens.TryDequeue(out var path) ? path : null);

        public Task<string?> PickSaveAsync(string suggestedName)
        {
            Suggested.Add(suggestedName);
            return Task.FromResult(Paths.TryDequeue(out var path) ? path : null);
        }
    }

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
