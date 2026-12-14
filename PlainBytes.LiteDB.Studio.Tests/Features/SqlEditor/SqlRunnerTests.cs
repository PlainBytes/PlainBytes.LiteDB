using AwesomeAssertions;
using PlainBytes.LiteDB.Studio.Features.SqlEditor;
using PlainBytes.LiteDB.Studio.Services;
using PlainBytes.LiteDB.Studio.Tests.Services;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Features.SqlEditor;

public sealed class SqlRunnerTests : IAsyncLifetime
{
    private readonly TempFolder _folder = new();
    private DatabaseService _database = null!;
    private DatabaseWorker _worker = null!;

    public async ValueTask InitializeAsync()
    {
        _database = new DatabaseService(new ConnectionOptions(_folder.CreateDatabase("orders.db", null, "orders")));
        await _database.OpenAsync();
        _worker = _database.CreateWorker();
    }

    public async ValueTask DisposeAsync()
    {
        await Task.Run(_worker.Dispose);
        await _database.DisposeAsync();
        _folder.Dispose();
    }

    [Fact]
    public async Task Every_command_gives_a_result()
    {
        // (statement, kind, command, summary)
        (string Sql, StatementResultKind Kind, string Command, string Summary)[] expected =
        [
            ("SELECT $ FROM orders;", StatementResultKind.Documents, "SELECT", "1 document"),
            ("SELECT COUNT(*) FROM orders;", StatementResultKind.Documents, "SELECT", "1 document"),
            ("INSERT INTO orders VALUES {a: 1}, {a: 2};", StatementResultKind.Affected, "INSERT", "2 documents affected"),
            ("UPDATE orders SET a = 3 WHERE a = 1;", StatementResultKind.Affected, "UPDATE", "1 document affected"),
            ("DELETE orders WHERE a = 3;", StatementResultKind.Affected, "DELETE", "1 document affected"),
            ("DELETE orders WHERE a = 99;", StatementResultKind.Affected, "DELETE", "No documents affected"),
            ("CREATE INDEX idx_a ON orders(a);", StatementResultKind.Scalar, "CREATE", "1 value"),
            ("DROP INDEX orders.idx_a;", StatementResultKind.Scalar, "DROP", "1 value"),
            ("SELECT $ INTO archive FROM orders;", StatementResultKind.Affected, "SELECT INTO", "2 documents affected"),
            ("RENAME COLLECTION archive TO history;", StatementResultKind.Scalar, "RENAME", "1 value"),
            ("DROP COLLECTION history;", StatementResultKind.Scalar, "DROP", "1 value"),
            ("CHECKPOINT;", StatementResultKind.Scalar, "CHECKPOINT", "1 value"),
            ("REBUILD {};", StatementResultKind.Scalar, "REBUILD", "1 value"),
            ("PRAGMA USER_VERSION = 5;", StatementResultKind.Scalar, "PRAGMA", "1 value"),
            ("PRAGMA USER_VERSION;", StatementResultKind.Scalar, "PRAGMA", "1 value"),
            ("EXPLAIN SELECT $ FROM orders;", StatementResultKind.Documents, "EXPLAIN", "1 document"),
            ("BEGIN;", StatementResultKind.Scalar, "BEGIN", "1 value"),
            ("INSERT INTO orders VALUES {a: 4};", StatementResultKind.Affected, "INSERT", "1 document affected"),
            ("ROLLBACK;", StatementResultKind.Scalar, "ROLLBACK", "1 value"),
            ("BEGIN TRANSACTION;", StatementResultKind.Scalar, "BEGIN", "1 value"),
            ("COMMIT;", StatementResultKind.Scalar, "COMMIT", "1 value"),
            ("SELECT $ FROM orders WHERE a = 4;", StatementResultKind.Documents, "SELECT", "No documents"),
            ("SELECT 1 + 1;", StatementResultKind.Documents, "SELECT", "1 document"),
        ];
        var script = SqlScript.Split(string.Join('\n', expected.Select(item => item.Sql)));

        var results = await new SqlRunner(_worker).RunAllAsync(script.Statements, cancellationToken: TestContext.Current.CancellationToken);

        results.Select(result => (result.Statement.Text, result.Kind, result.CommandText, result.Summary))
            .Should().Equal(expected);
        results.Select(result => result.Number).Should().Equal(Enumerable.Range(1, expected.Length));
        results.Single(result => result.Statement.Text == "PRAGMA USER_VERSION;").Values.Should().Equal(new BsonValue(5));
        results[0].Values.Single()["name"].AsString.Should().Be("orders");
    }

    [Fact]
    public async Task A_result_keeps_the_first_thousand_documents()
    {
        await _worker.RunAsync(database =>
            database.GetCollection("many").InsertBulk(Enumerable.Range(1, SqlRunner.Limit + 500).Select(i => new BsonDocument { ["i"] = i })));
        var runner = new SqlRunner(_worker);

        var capped = await runner.RunAsync(SqlScript.Split("SELECT $ FROM many;").Statements[0], 1);
        var full = await runner.RunAsync(SqlScript.Split($"SELECT $ FROM many LIMIT {SqlRunner.Limit};").Statements[0], 2);

        capped.Kind.Should().Be(StatementResultKind.Documents);
        capped.Values.Should().HaveCount(SqlRunner.Limit);
        capped.IsCapped.Should().BeTrue();
        capped.Summary.Should().Be("First 1,000 documents");
        capped.Caption.Should().Be("First 1,000 documents");
        full.IsCapped.Should().BeFalse("exactly the limit is all of them");
        full.Summary.Should().Be("1,000 documents");
        full.Caption.Should().BeNull();
    }

    [Fact]
    public async Task A_bad_statement_stops_the_run_after_the_earlier_ones()
    {
        const string sql = "INSERT INTO orders VALUES {a: 1};\nSELECT $ FROM orders LIMIT ten;\nINSERT INTO orders VALUES {a: 2};";
        var script = SqlScript.Split(sql);
        var started = new List<int>();
        var finished = new List<StatementResult>();

        var results = await new SqlRunner(_worker).RunAllAsync(script.Statements, started.Add, finished.Add, TestContext.Current.CancellationToken);

        started.Should().Equal(1, 2);
        finished.Should().Equal(results);
        results.Should().HaveCount(2);
        results[0].Kind.Should().Be(StatementResultKind.Affected);
        var failed = results[1];
        failed.IsError.Should().BeTrue();
        failed.Summary.Should().Be("Failed");
        failed.Error.Should().StartWith("Statement 2 failed. Unexpected token `ten`");
        failed.ErrorLocation.Should().NotBeNull();
        sql.Substring(failed.ErrorLocation!.Value.Offset, failed.ErrorLocation.Value.Length).Should().Be("ten");
        (await _worker.RunAsync(database => database.GetCollection("orders").Count())).Should().Be(2, "the statement after the error did not run");

        var next = await new SqlRunner(_worker).RunAllAsync(SqlScript.Split("SELECT $ FROM orders;").Statements, cancellationToken: TestContext.Current.CancellationToken);
        next.Should().ContainSingle().Which.Values.Should().HaveCount(2);
    }

    [Fact]
    public async Task A_cancelled_run_stops_before_its_next_statement()
    {
        var script = SqlScript.Split("INSERT INTO orders VALUES {a: 1};\nINSERT INTO orders VALUES {a: 2};\nINSERT INTO orders VALUES {a: 3};");
        using var cancel = new CancellationTokenSource();

        var results = await new SqlRunner(_worker).RunAllAsync(script.Statements, finished: _ => cancel.Cancel(), cancellationToken: cancel.Token);
        var none = await new SqlRunner(_worker).RunAllAsync(script.Statements, cancellationToken: cancel.Token);

        results.Should().ContainSingle().Which.IsError.Should().BeFalse();
        none.Should().BeEmpty();
        (await _worker.RunAsync(database => database.GetCollection("orders").Count())).Should().Be(2);
    }

    [Fact]
    public async Task An_error_while_reading_marks_the_whole_statement()
    {
        var statement = SqlScript.Split("-- note\nSELECT $ FROM $file('missing.json');").Statements[0];

        var result = await new SqlRunner(_worker).RunAsync(statement, 1);

        result.IsError.Should().BeTrue();
        result.ErrorLocation.Should().Be(new SqlErrorLocation(statement.Start, statement.Length, IsWholeStatement: true));
    }

    [Fact]
    public async Task A_stopped_worker_gives_an_error_result()
    {
        await Task.Run(_worker.Dispose, TestContext.Current.CancellationToken);

        var result = await new SqlRunner(_worker).RunAsync(SqlScript.Split("SELECT 1;").Statements[0], 1);

        result.IsError.Should().BeTrue();
        result.Error.Should().StartWith("Statement 1 failed.");
    }

    [Fact]
    public async Task The_transaction_is_read_only_after_a_statement_that_can_change_it()
    {
        var runner = new SqlRunner(_worker, tracksTransaction: true);

        // A transaction the runner does not know of shows which statements read the state again.
        await _worker.RunAsync(database => database.BeginTrans());

        await runner.RunAsync(Statement("SELECT $ FROM orders;"), 1);
        runner.Transaction.Should().Be(TransactionState.None, "a plain statement outside a transaction is not followed by the read");

        (await runner.RunAsync(Statement("SELECT $ FROM orders LIMIT ten;"), 1)).IsError.Should().BeTrue();
        runner.Transaction.Should().Be(TransactionState.Open, "a failed statement is followed by the read");

        await _worker.RunAsync(database => database.Rollback());
        await runner.RunAsync(Statement("SELECT 1;"), 1);
        runner.Transaction.Should().Be(TransactionState.None, "while the state is open every statement is followed by the read");

        await runner.RunAsync(Statement("BEGIN;"), 1);
        runner.Transaction.Should().Be(TransactionState.Open);
        await runner.RunAsync(Statement("INSERT INTO orders VALUES {a: 1};"), 1);
        runner.Transaction.Should().Be(TransactionState.Open);
        await runner.RunAsync(Statement("COMMIT;"), 1);
        runner.Transaction.Should().Be(TransactionState.None);
    }

    [Theory]
    [InlineData("BEGIN;", true)]
    [InlineData("commit", true)]
    [InlineData("ROLLBACK TRANSACTION;", true)]
    [InlineData("SELECT $ FROM $query('BEGIN');", true)]
    [InlineData("SELECT $ FROM $QUERY(\"commit\");", true)]
    [InlineData("SELECT $ FROM $query('-- note\n  ROLLBACK');", true)]
    [InlineData("SELECT $ FROM $query(\"SELECT $ FROM $query('BEGIN')\");", true)]
    [InlineData("SELECT $ FROM $query(@0);", true)]
    [InlineData("SELECT $ FROM $query(@name);", true)]
    [InlineData("SELECT $ FROM $query(LOWER('BEGIN'));", true)]
    [InlineData("SELECT $ FROM $query('BEG' + 'IN');", true)]
    [InlineData("SELECT $ FROM $query(('BEGIN'));", true)]
    [InlineData("SELECT $ FROM $query({sql: 'BEGIN'}.sql);", true)]
    [InlineData("SELECT $ FROM $query(\"SELECT $ FROM $query(@0)\");", true)]
    [InlineData("SELECT $ FROM $query ( 'SELECT $ FROM orders' );", false)]
    [InlineData("SELECT $ FROM $query();", false)]
    [InlineData("SELECT $ FROM $query;", false)]
    [InlineData("SELECT $ FROM $query('SELECT $ FROM orders');", false)]
    [InlineData("SELECT $ FROM $query('SELECT 1; BEGIN');", false)]
    [InlineData("SELECT 'BEGIN';", false)]
    [InlineData("INSERT INTO orders VALUES {query: 'COMMIT'};", false)]
    public void A_statement_controls_the_transaction_when_it_or_its_query_string_starts_with_a_transaction_command_or_its_query_argument_is_not_a_string(string sql, bool expected)
    {
        SqlRunner.ControlsTransaction(Statement(sql)).Should().Be(expected);
    }

    private static SqlStatement Statement(string sql) => SqlScript.Split(sql).Statements.Single();
}
