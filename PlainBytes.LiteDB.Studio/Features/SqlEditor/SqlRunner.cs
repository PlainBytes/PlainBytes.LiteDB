using PlainBytes.LiteDB.Studio.Services;

namespace PlainBytes.LiteDB.Studio.Features.SqlEditor;

/// <summary>
/// Runs statements on one worker, one job per statement, and turns each into a
/// <see cref="StatementResult"/>. The reader is read and disposed on the worker; the caller only
/// gets the values. A failure becomes an error result: nothing is thrown. When it tracks the
/// transaction, it reads the worker thread's <see cref="TransactionState"/> after every statement,
/// in the same job, failed or not.
/// </summary>
public sealed class SqlRunner
{
    /// <summary>The most documents or values kept from one statement.</summary>
    public const int Limit = 1000;

    /// <summary>What a lock timeout (<see cref="LiteException.LOCK_TIMEOUT"/>) means in the Studio, shown before the engine's message.</summary>
    public const string LockTimeoutText = "Another tab has an open transaction on this collection";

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

    /// <summary>Runs <see cref="SqlStatement.Text"/> as it is, so error positions count from its start.</summary>
    /// <param name="statement">The statement, with its offset in the script the editor shows.</param>
    /// <param name="number">The statement's number in its run, from 1.</param>
    public async Task<StatementResult> RunAsync(SqlStatement statement, int number)
    {
        ArgumentNullException.ThrowIfNull(statement);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(number);

        try
        {
            var (result, transaction) = await _worker.RunAsync(database =>
            {
                StatementResult result;
                try
                {
                    result = Read(database, statement, number);
                }
                catch (Exception ex)
                {
                    result = Error(number, statement, ex);
                }

                return (result, Probe(database));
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
    /// <returns>
    /// The results of the statements that ran, the last one an error if a statement failed.
    /// Fewer results than statements without an error means the run was cancelled.
    /// </returns>
    public async Task<IReadOnlyList<StatementResult>> RunAllAsync(
        IReadOnlyList<SqlStatement> statements,
        Action<int>? starting = null,
        Action<StatementResult>? finished = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(statements);

        var results = new List<StatementResult>(statements.Count);
        for (var index = 0; index < statements.Count && !cancellationToken.IsCancellationRequested; index++)
        {
            starting?.Invoke(index + 1);
            var result = await RunAsync(statements[index], index + 1);
            results.Add(result);
            finished?.Invoke(result);
            if (result.IsError)
            {
                break;
            }
        }

        return results;
    }

    /// <summary>A failure; a lock timeout says that another tab holds the lock, before the engine's message.</summary>
    private static StatementResult Error(int number, SqlStatement statement, Exception error) =>
        error is LiteException { ErrorCode: LiteException.LOCK_TIMEOUT }
            ? StatementResult.FromError(number, statement, error, LockTimeoutText)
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
    private static StatementResult Read(LiteDatabase database, SqlStatement statement, int number)
    {
        using var reader = database.Execute(statement.Text);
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
