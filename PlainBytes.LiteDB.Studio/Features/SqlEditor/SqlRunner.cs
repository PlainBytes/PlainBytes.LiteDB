using PlainBytes.LiteDB.Studio.Services;

namespace PlainBytes.LiteDB.Studio.Features.SqlEditor;

/// <summary>
/// Runs statements on one worker, one job per statement, and turns each into a
/// <see cref="StatementResult"/>. The reader is read and disposed on the worker; the caller only
/// gets the values. A failure becomes an error result: nothing is thrown. When it tracks the
/// transaction, it reads the worker thread's <see cref="TransactionState"/> in the same job after
/// a statement that can change it: BEGIN, COMMIT or ROLLBACK, also inside <c>$query('…')</c>, a
/// <c>$query</c> whose SQL is not a string literal, a failed statement, and any statement while a transaction is open. Other statements skip the
/// read, so they neither take its read lock nor wait behind another tab's pending exclusive lock.
/// </summary>
public sealed class SqlRunner
{
    /// <summary>The most documents or values kept from one statement.</summary>
    public const int Limit = 1000;

    /// <summary>
    /// What a collection lock timeout (<see cref="LiteException.LOCK_TIMEOUT"/>) means in the
    /// Studio, shown before the engine's message.
    /// </summary>
    public const string CollectionLockTimeoutText = "Another tab has an open transaction on this collection";

    /// <summary>
    /// What a database lock timeout means in the Studio, such as a CHECKPOINT that waits for every
    /// transaction to end, shown before the engine's message.
    /// </summary>
    public const string DatabaseLockTimeoutText = "Another tab has an open transaction on this database";

    /// <summary>How the engine's message of a database-level lock timeout starts.</summary>
    private const string DatabaseLockTimeoutMessage = "Database lock timeout";

    /// <summary>The function that runs a SQL string inside a statement, such as <c>SELECT $ FROM $query('BEGIN')</c>.</summary>
    private const string QueryFunction = "$query";

    private readonly DatabaseWorker _worker;
    private readonly bool _tracksTransaction;

    /// <param name="worker">The worker the statements run on.</param>
    /// <param name="tracksTransaction">
    /// Whether to read <see cref="Transaction"/> after each statement. Only for a worker of its own,
    /// such as one from <see cref="DatabaseService.CreateWorker"/>: a shared connection allows no
    /// explicit transaction.
    /// </param>
    public SqlRunner(DatabaseWorker worker, bool tracksTransaction = false)
    {
        ArgumentNullException.ThrowIfNull(worker);

        _worker = worker;
        _tracksTransaction = tracksTransaction;
    }

    /// <summary>
    /// Whether the worker's thread held a transaction after the last statement or rollback. Always
    /// <see cref="TransactionState.None"/> when the runner does not track it. Unchanged when it
    /// could not be read.
    /// </summary>
    public TransactionState Transaction { get; private set; }

    /// <summary>
    /// Whether the statement can begin or end a transaction: it is BEGIN, COMMIT or ROLLBACK, it
    /// passes one as the first word of a <c>$query('…')</c> string, at any depth, or it passes
    /// <c>$query</c> anything but one string literal, such as <c>$query(@0)</c>, whose SQL can't be
    /// known before it runs. The engine reads that argument as JSON, so today such a statement
    /// fails, but it is never let through as one that can't touch the transaction.
    /// </summary>
    public static bool ControlsTransaction(SqlStatement statement)
    {
        ArgumentNullException.ThrowIfNull(statement);

        if (statement.Command is SqlCommand.Begin or SqlCommand.Commit or SqlCommand.Rollback)
        {
            return true;
        }

        var tokens = SqlTokenizer.Read(statement.Text).ToList();
        for (var index = 0; index + 1 < tokens.Count; index++)
        {
            if (tokens[index] is not { Kind: SqlTokenKind.Word } word
                || !string.Equals(word.Value, QueryFunction, StringComparison.OrdinalIgnoreCase)
                || tokens[index + 1] is not { Kind: SqlTokenKind.Other, Value: "(" })
            {
                continue;
            }

            // Only a lone string literal can be checked. Anything else, such as a parameter, a
            // function or a concatenation, may name a transaction command, so it counts as one.
            if (!IsLiteralArgument(tokens, index + 2, out var sql)
                || (SqlScript.Split(sql).Statements is [var first, ..] && ControlsTransaction(first)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Whether the <c>$query</c> argument that starts at <paramref name="index"/> is one string
    /// literal and nothing else, closed by <c>)</c>. An empty <c>$query()</c> runs nothing.
    /// </summary>
    private static bool IsLiteralArgument(List<SqlToken> tokens, int index, out string sql)
    {
        sql = string.Empty;
        if (index < tokens.Count && tokens[index] is { Kind: SqlTokenKind.Other, Value: ")" })
        {
            return true;
        }

        if (index + 1 < tokens.Count
            && tokens[index] is { Kind: SqlTokenKind.String } literal
            && tokens[index + 1] is { Kind: SqlTokenKind.Other, Value: ")" })
        {
            sql = literal.Value;
            return true;
        }

        return false;
    }

    /// <summary>Runs <see cref="SqlStatement.Text"/> as it is, so error positions count from its start.</summary>
    /// <param name="statement">The statement, with its offset in the script the editor shows.</param>
    /// <param name="number">The statement's number in its run, from 1.</param>
    /// <param name="parameters">
    /// The values of <c>@name</c> and <c>@0</c>, <c>@1</c>, as <see cref="SqlParameters"/> reads them,
    /// or null for none. Only read.
    /// </param>
    public async Task<StatementResult> RunAsync(SqlStatement statement, int number, BsonDocument? parameters = null)
    {
        ArgumentNullException.ThrowIfNull(statement);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(number);

        // Read here, where Transaction is set, not on the worker.
        var mayChange = _tracksTransaction && (Transaction == TransactionState.Open || ControlsTransaction(statement));
        try
        {
            var (result, transaction) = await _worker.RunAsync(database =>
            {
                StatementResult result;
                try
                {
                    result = Read(database, statement, number, parameters);
                }
                catch (Exception ex)
                {
                    result = Error(number, statement, ex);
                }

                return (result, mayChange || result.IsError ? Probe(database) : null);
            });
            Transaction = transaction ?? Transaction;
            return result;
        }
        catch (Exception ex)
        {
            return Error(number, statement, ex);
        }
    }

    /// <summary>
    /// Rolls back the worker thread's transaction, if it has one, and reads the state again.
    /// Nothing is thrown: a worker that has ended rolled back when it stopped.
    /// </summary>
    public async Task RollbackAsync()
    {
        try
        {
            Transaction = await _worker.RunAsync(database =>
            {
                database.Rollback();
                return Probe(database) ?? TransactionState.None;
            });
        }
        catch (Exception)
        {
            // The worker or the database has closed, which rolls the transaction back.
            Transaction = TransactionState.None;
        }
    }

    /// <summary>
    /// Runs the statements in order and stops after the first that fails, or before the next
    /// statement once <paramref name="cancellationToken"/> is cancelled: the statement already
    /// running finishes, since LiteDB can't cancel a query. The callbacks run where the caller
    /// awaits, such as the UI thread.
    /// </summary>
    /// <param name="statements">The statements to run.</param>
    /// <param name="starting">Called with each statement's number before it runs.</param>
    /// <param name="finished">Called with each result as it comes.</param>
    /// <param name="cancellationToken">Stops the run before its next statement. Nothing is thrown.</param>
    /// <param name="parameters">The parameters every statement runs with, or null for none.</param>
    /// <returns>
    /// The results of the statements that ran, the last one an error if a statement failed.
    /// Fewer results than statements without an error means the run was cancelled.
    /// </returns>
    public async Task<IReadOnlyList<StatementResult>> RunAllAsync(
        IReadOnlyList<SqlStatement> statements,
        Action<int>? starting = null,
        Action<StatementResult>? finished = null,
        CancellationToken cancellationToken = default,
        BsonDocument? parameters = null)
    {
        ArgumentNullException.ThrowIfNull(statements);

        var results = new List<StatementResult>(statements.Count);
        for (var index = 0; index < statements.Count && !cancellationToken.IsCancellationRequested; index++)
        {
            starting?.Invoke(index + 1);
            var result = await RunAsync(statements[index], index + 1, parameters);
            results.Add(result);
            finished?.Invoke(result);
            if (result.IsError)
            {
                break;
            }
        }

        return results;
    }

    /// <summary>
    /// A failure; a lock timeout says that another tab holds the lock on the database or on the
    /// collection, as the engine's message tells, before that message.
    /// </summary>
    private static StatementResult Error(int number, SqlStatement statement, Exception error) =>
        error is LiteException { ErrorCode: LiteException.LOCK_TIMEOUT } timeout
            ? StatementResult.FromError(
                number,
                statement,
                error,
                timeout.Message.StartsWith(DatabaseLockTimeoutMessage, StringComparison.Ordinal) ? DatabaseLockTimeoutText : CollectionLockTimeoutText)
            : StatementResult.FromError(number, statement, error);

    /// <summary>The thread's transaction state, on the worker thread, or null when not tracked or not readable.</summary>
    private TransactionState? Probe(LiteDatabase database)
    {
        if (!_tracksTransaction)
        {
            return null;
        }

        try
        {
            return TransactionProbe.Read(database);
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>Runs the statement and reads its result, on the worker thread.</summary>
    private static StatementResult Read(LiteDatabase database, SqlStatement statement, int number, BsonDocument? parameters)
    {
        using var reader = database.Execute(statement.Text, parameters);
        var values = new List<BsonValue>();
        var capped = false;
        while (reader.Read())
        {
            if (values.Count == Limit)
            {
                capped = true;
                break;
            }

            values.Add(reader.Current ?? BsonValue.Null);
        }

        return IsAffectedCount(statement, reader, values)
            ? StatementResult.FromAffected(number, statement, values[0].AsInt32)
            : StatementResult.FromValues(number, statement, values, capped);
    }

    /// <summary>
    /// Whether the result is a write's count: INSERT, UPDATE and DELETE return one, and so does
    /// SELECT INTO, which, unlike a query, reads from no collection.
    /// </summary>
    private static bool IsAffectedCount(SqlStatement statement, IBsonDataReader reader, List<BsonValue> values)
    {
        if (values is not [{ IsInt32: true }])
        {
            return false;
        }

        return statement.Command switch
        {
            SqlCommand.Insert or SqlCommand.Update or SqlCommand.Delete => true,
            SqlCommand.Select => reader.Collection is null,
            _ => false,
        };
    }
}
