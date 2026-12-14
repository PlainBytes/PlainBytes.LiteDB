using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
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

public sealed class SqlTransactionTests : IDisposable
{
    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [AvaloniaFact]
    public async Task The_indicator_follows_begin_commit_and_rollback_and_stays_after_a_parse_error()
    {
        var (shell, window) = await ShowAsync();
        try
        {
            var (query, view) = OpenQuery(shell, window);
            var indicator = Named<TextBlock>(view, "TransactionText");
            query.Transaction.Should().Be(TransactionState.None);
            indicator.IsVisible.Should().BeFalse();

            await RunAsync(query, "BEGIN;");
            query.Transaction.Should().Be(TransactionState.Open);
            query.IsInTransaction.Should().BeTrue();
            indicator.IsVisible.Should().BeTrue();
            indicator.Text.Should().Be("In transaction", "the indicator is words, not only a colour");
            window.TryFindResource("AccentBrush", window.ActualThemeVariant, out var accent).Should().BeTrue();
            indicator.Foreground.Should().BeAssignableTo<ISolidColorBrush>()
                .Which.Color.Should().Be(((ISolidColorBrush)accent!).Color, "the system accent, since magenta marks strings in the editor");

            await RunAsync(query, "INSERT INTO orders VALUES {a: 1};\nCOMMIT;");
            query.Transaction.Should().Be(TransactionState.None);
            indicator.IsVisible.Should().BeFalse();

            await RunAsync(query, "BEGIN;\nINSERT INTO orders VALUES {a: 2};\nROLLBACK;");
            query.Transaction.Should().Be(TransactionState.None);
            (await CountAsync(query.Database)).Should().Be(2, "the rollback undid the second insert");

            // A statement that does not parse leaves the transaction open: the state is read again.
            await RunAsync(query, "BEGIN;\nINSERT INTO orders VALUES {a: 3};\nSELECT $ FROM orders LIMIT ten;");
            query.StatementResults[^1].IsError.Should().BeTrue();
            query.Transaction.Should().Be(TransactionState.Open);
            indicator.IsVisible.Should().BeTrue();

            await RunAsync(query, "ROLLBACK;");
            query.Transaction.Should().Be(TransactionState.None);
            (await CountAsync(query.Database)).Should().Be(2);
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task A_tabs_uncommitted_insert_is_invisible_to_another_tab_until_it_commits()
    {
        var (shell, window) = await ShowAsync();
        try
        {
            var (a, _) = OpenQuery(shell, window);
            var (b, _) = OpenQuery(shell, window);

            await RunAsync(a, "BEGIN;\nINSERT INTO orders VALUES {_id: 100, by: 'a'};");
            a.IsInTransaction.Should().BeTrue();
            a.Worker.Should().NotBeSameAs(b.Worker);

            await RunAsync(a, "SELECT $ FROM orders;");
            a.StatementResults.Single().Values.Should().HaveCount(2, "a tab sees its own insert");

            await RunAsync(b, "SELECT $ FROM orders;");
            b.StatementResults.Single().Values.Should().HaveCount(1, "tab B does not see tab A's uncommitted insert");
            b.IsInTransaction.Should().BeFalse();

            await RunAsync(a, "COMMIT;");
            a.IsInTransaction.Should().BeFalse();

            await RunAsync(b, "SELECT $ FROM orders;");
            b.StatementResults.Single().Values.Should().HaveCount(2, "the commit made it visible");
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task A_write_blocked_by_another_tabs_transaction_says_so_and_ends_its_own_transaction()
    {
        var (shell, window) = await ShowAsync();
        try
        {
            var (a, _) = OpenQuery(shell, window);
            var (b, view) = OpenQuery(shell, window);
            await a.Database.Worker.RunAsync(database => database.Pragma("TIMEOUT", 1));

            await RunAsync(a, "BEGIN;\nINSERT INTO orders VALUES {by: 'a'};");
            await RunAsync(b, "BEGIN;\nINSERT INTO orders VALUES {by: 'b'};");

            var failed = b.StatementResults[^1];
            failed.Number.Should().Be(2);
            failed.IsError.Should().BeTrue();
            failed.Error.Should().StartWith($"Statement 2 failed. {SqlRunner.CollectionLockTimeoutText}. Collection 'orders' lock timeout");
            Named<TextBlock>(view, "ErrorText").Text.Should().Be(failed.Error);
            b.Status.Should().Be("Stopped at statement 2 of 2");
            b.Transaction.Should().Be(TransactionState.None, "the lock timeout ended tab B's transaction, and the state was read again");
            a.Transaction.Should().Be(TransactionState.Open);

            await RunAsync(a, "COMMIT;");
            await RunAsync(b, "INSERT INTO orders VALUES {by: 'b'};");
            b.StatementResults.Single().IsError.Should().BeFalse("the app stays usable");
            (await CountAsync(a.Database)).Should().Be(3);
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task A_checkpoint_blocked_by_another_tabs_transaction_names_the_database()
    {
        var (shell, window) = await ShowAsync();
        try
        {
            var (a, _) = OpenQuery(shell, window);
            var (b, view) = OpenQuery(shell, window);
            await a.Database.Worker.RunAsync(database => database.Pragma("TIMEOUT", 1));

            // A committed write leaves the log something to checkpoint, which needs the whole database.
            await RunAsync(a, "INSERT INTO orders VALUES {by: 'a'};\nBEGIN;\nINSERT INTO orders VALUES {by: 'a'};");
            a.IsInTransaction.Should().BeTrue();

            await RunAsync(b, "CHECKPOINT;");

            var failed = b.StatementResults.Single();
            failed.IsError.Should().BeTrue();
            failed.Error.Should().StartWith($"Statement 1 failed. {SqlRunner.DatabaseLockTimeoutText}. Database lock timeout");
            failed.Error.Should().Contain("Another tab has an open transaction on this database");
            Named<TextBlock>(view, "ErrorText").Text.Should().Be(failed.Error);

            await RunAsync(a, "ROLLBACK;");
            await RunAsync(b, "CHECKPOINT;");
            b.StatementResults.Single().IsError.Should().BeFalse("the app stays usable");
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task Shared_mode_refuses_a_script_with_a_transaction_command_before_running_anything()
    {
        var (shell, window) = await ShowAsync(ConnectionType.Shared);
        try
        {
            var (query, view) = OpenQuery(shell, window);

            foreach (var command in new[]
                     {
                         "BEGIN", "begin trans", "COMMIT", "ROLLBACK", "SELECT $ FROM $query('BEGIN')",
                         "SELECT $ FROM $QUERY(\"commit\")", "SELECT $ FROM $query(' -- note\n rollback')",
                     })
            {
                await RunAsync(query, $"INSERT INTO orders VALUES {{a: 1}};\n{command};");

                query.RunError.Should().Be(SqlEditorViewModel.SharedTransactionsText);
                query.RunError.Should().StartWith("Shared mode: no explicit transactions");
                query.StatementResults.Should().BeEmpty();
                query.Status.Should().BeNull();
                var error = Named<TextBlock>(view, "RunErrorText");
                error.IsVisible.Should().BeTrue();
                error.Classes.Should().Contain("error");
                (await CountAsync(query.Database)).Should().Be(1, "nothing ran, not even the insert before it");
            }

            await RunAsync(query, "INSERT INTO orders VALUES {a: 1};\nSELECT $ FROM orders;\nSELECT $ FROM $query('SELECT $ FROM orders');\nSELECT 'BEGIN';");
            query.RunError.Should().BeNull();
            query.StatementResults.Should().HaveCount(4).And.OnlyContain(result => !result.IsError);
            query.Transaction.Should().Be(TransactionState.None);
            Named<TextBlock>(view, "TransactionText").IsVisible.Should().BeFalse();
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task Shared_mode_refuses_a_query_whose_sql_is_not_a_string_literal()
    {
        var (shell, window) = await ShowAsync(ConnectionType.Shared);
        try
        {
            var (query, _) = OpenQuery(shell, window);

            foreach (var (command, parameters) in new[]
                     {
                         ("SELECT $ FROM $query(@0)", "[\"BEGIN\"]"),
                         ("SELECT $ FROM $query(@sql)", "{\"sql\": \"BEGIN\"}"),
                         ("SELECT $ FROM $query(UPPER('begin'))", string.Empty),
                         ("SELECT $ FROM $query('BEG' + 'IN')", string.Empty),
                         ("SELECT $ FROM $query(\"SELECT $ FROM $query(@0)\")", "[\"BEGIN\"]"),
                         ("SELECT $ FROM $query(@0)", "[\"SELECT $ FROM orders\"]"),
                     })
            {
                query.ParametersText = parameters;
                await RunAsync(query, $"INSERT INTO orders VALUES {{a: 1}};\n{command};");

                query.RunError.Should().Be(SqlEditorViewModel.SharedTransactionsText, command);
                query.StatementResults.Should().BeEmpty();
                (await CountAsync(query.Database)).Should().Be(1, "nothing ran");
            }

            query.ParametersText = string.Empty;
            await RunAsync(query, "SELECT $ FROM $query('SELECT $ FROM orders');");
            query.RunError.Should().BeNull();
            query.StatementResults.Should().ContainSingle().Which.IsError.Should().BeFalse();
            query.Transaction.Should().Be(TransactionState.None);
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task A_query_whose_sql_is_a_parameter_is_read_again_so_the_indicator_stays_right()
    {
        var (shell, window) = await ShowAsync();
        try
        {
            var (query, view) = OpenQuery(shell, window);
            var indicator = Named<TextBlock>(view, "TransactionText");

            // The engine reads $query's argument as JSON, so a parameter fails before it runs.
            query.ParametersText = "[\"BEGIN\"]";
            await RunAsync(query, "SELECT $ FROM $query(@0);");
            query.StatementResults.Should().ContainSingle().Which.IsError.Should().BeTrue();
            query.Transaction.Should().Be(TransactionState.None);
            indicator.IsVisible.Should().BeFalse();

            query.ParametersText = string.Empty;
            await RunAsync(query, "BEGIN;\nINSERT INTO orders VALUES {a: 1};");
            query.Transaction.Should().Be(TransactionState.Open);

            query.ParametersText = "[\"COMMIT\"]";
            await RunAsync(query, "SELECT $ FROM $query(@0);");
            query.Transaction.Should().Be(TransactionState.Open, "the state was read again after the statement");
            indicator.IsVisible.Should().BeTrue();

            query.ParametersText = string.Empty;
            await RunAsync(query, "ROLLBACK;");
            query.Transaction.Should().Be(TransactionState.None);
            (await CountAsync(query.Database)).Should().Be(1);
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
        var shell = new MainWindowViewModel([new WorkspaceFeature(), new SqlEditorFeature(static _ => Task.FromResult(true), confirmSave: SqlEditorPrompts.DontSave)]);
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

    private static (SqlEditorViewModel Query, SqlEditorView View) OpenQuery(MainWindowViewModel shell, MainWindow window)
    {
        var query = (SqlEditorViewModel)shell.OpenDocument(SqlEditorFeature.DocumentKind, shell.Workspace.Databases[0].Node);
        Dispatcher.UIThread.RunJobs();
        var view = window.GetVisualDescendants().OfType<SqlEditorView>().Single(view => view.DataContext == query);
        return (query, view);
    }

    private static async Task RunAsync(SqlEditorViewModel query, string sql)
    {
        query.Text = sql;
        query.SelectionLength = 0;
        await query.RunAsync();
        Dispatcher.UIThread.RunJobs();
    }

    private static Task<int> CountAsync(DatabaseService database) =>
        database.Worker.RunAsync(database => database.GetCollection("orders").Count());

    private static T Named<T>(SqlEditorView view, string name)
        where T : Control =>
        view.GetVisualDescendants().OfType<T>().Single(control => control.Name == name);
}
