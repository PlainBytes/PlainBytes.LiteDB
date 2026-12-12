namespace PlainBytes.LiteDB.Studio.Features.SqlEditor;

/// <summary>Whether a tab's worker thread holds an explicit transaction.</summary>
public enum TransactionState
{
    /// <summary>No transaction: each statement commits on its own.</summary>
    None,

    /// <summary>A BEGIN has not yet been committed or rolled back.</summary>
    Open,
}

/// <summary>
/// Reads whether the calling thread holds a transaction. LiteDB keeps one transaction per thread,
/// and an error inside a transaction may or may not end it, so the state is read again after
/// every statement rather than inferred from the commands. Call it on the worker thread, between
/// statements, when no query is open.
/// </summary>
internal static class TransactionProbe
{
    /// <summary>
    /// Asks LiteDB to begin a transaction: it answers false when the thread already holds one.
    /// When it does begin one, it is rolled back at once, so nothing changes.
    /// </summary>
    public static TransactionState Read(LiteDatabase database)
    {
        ArgumentNullException.ThrowIfNull(database);

        if (!database.BeginTrans())
        {
            return TransactionState.Open;
        }

        database.Rollback();
        return TransactionState.None;
    }
}
