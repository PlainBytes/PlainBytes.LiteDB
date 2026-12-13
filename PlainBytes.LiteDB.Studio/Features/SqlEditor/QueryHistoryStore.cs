using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using PlainBytes.LiteDB.Studio.Services;

namespace PlainBytes.LiteDB.Studio.Features.SqlEditor;

/// <summary>A query that ran, as the history keeps it.</summary>
/// <param name="Sql">The SQL that ran, as it was typed.</param>
/// <param name="RanAt">When it ran.</param>
/// <param name="Failed">Whether a statement of it failed.</param>
public sealed record QueryHistoryEntry(string Sql, DateTimeOffset RanAt, bool Failed);

/// <summary>
/// The queries run on each database, newest first, kept as JSON in <c>query-history.json</c> next
/// to <see cref="RecentFilesStore.DefaultPath"/>. The file is keyed by the database's path as
/// <see cref="FilePaths.Normalize"/> gives it, so one file is one key however it is spelled. It
/// holds only the SQL, when it ran and whether it failed: never connection options or parameters,
/// and never SQL that may carry the database's password, which is left out whole: a
/// <c>REBUILD</c>, or a word or string <c>password</c> such as a document key. Only that is
/// filtered: other secrets typed into a query, such as a token in a string, are kept as typed.
/// A missing or damaged file reads as empty, and a file that can't be written is skipped, so the
/// history never stops a query from running.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="Load"/> and <see cref="Add"/> are synchronous and block on the file and its lock,
/// so callers run them on the thread pool, not the UI thread, and keep a database's Adds in the
/// order the queries ran. <see cref="LoadAsync"/> and <see cref="AddAsync"/> do both: they run on
/// the thread pool, one after another in the order they were called, for every tab that shares
/// the store.
/// </para>
/// <para>
/// Each change reads the file, changes it and writes it to a temporary file that is then moved
/// into place, so a reader never sees half a file. Within the process a lock covers that whole
/// read, change and write; across processes a lock file next to the history covers it too, so two
/// Studios writing at once take turns. A Studio that can't get the lock file within the lock
/// timeout writes anyway: the move still leaves valid JSON, but one of the two updates can be lost.
/// </para>
/// <para>
/// A damaged file, one that is not JSON of this shape or has a version below 1, is left as it is
/// until the next write replaces it, which first copies it to <c>query-history.json.bak</c>, so no
/// history is lost without a trace. A file that is there but can't be read at the moment, or that
/// a newer Studio wrote with a higher version, is never replaced.
/// </para>
/// </remarks>
public sealed class QueryHistoryStore
{
    /// <summary>The version of the file's format.</summary>
    public const int Version = 1;

    /// <summary>The most entries a database keeps.</summary>
    public const int EntriesPerDatabase = 200;

    /// <summary>The most databases the file keeps; the one used least recently goes first.</summary>
    public const int Databases = 50;

    /// <summary>The longest query the history keeps, in UTF-8 bytes. A longer one is skipped.</summary>
    public const int MaxEntryBytes = 64 * 1024;

    /// <summary>The most SQL a database keeps, in UTF-8 bytes; its oldest entries go first.</summary>
    public const int MaxDatabaseBytes = 1024 * 1024;

    /// <summary>
    /// The largest file the store aims to write, in bytes; the least recently used databases go
    /// first. The budget is soft: it is reckoned per database before the file is written, and the
    /// database just used always stays, so the file can come out a little larger.
    /// </summary>
    public const int MaxFileBytes = 8 * 1024 * 1024;

    /// <summary>How long a change waits by default for another process's lock file before it writes anyway.</summary>
    public static readonly TimeSpan DefaultLockTimeout = TimeSpan.FromSeconds(2);

    private const int MoveAttempts = 5;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,

        // The SQL stays readable: quotes, backslashes and control characters are still escaped,
        // so the JSON stays valid; only HTML-sensitive and non-ASCII characters are kept as they are.
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private readonly Lock _queueGate = new();
    private Task _queue = Task.CompletedTask;

    private readonly Lock _gate = new();
    private readonly TimeSpan _lockTimeout;
    private readonly int _maxFileBytes;
    private int _lockWaits;

    /// <param name="path">The JSON file. Null uses <see cref="DefaultPath"/>.</param>
    /// <param name="lockTimeout">How long a change waits for the lock file. Null uses <see cref="DefaultLockTimeout"/>.</param>
    /// <param name="maxFileBytes">The largest file to write. Null uses <see cref="MaxFileBytes"/>.</param>
    public QueryHistoryStore(string? path = null, TimeSpan? lockTimeout = null, int? maxFileBytes = null)
    {
        Path = path ?? DefaultPath;
        _lockTimeout = lockTimeout ?? DefaultLockTimeout;
        _maxFileBytes = maxFileBytes ?? MaxFileBytes;
    }

    /// <summary>How many times a change found the lock file held and waited for it.</summary>
    public int LockWaits => Volatile.Read(ref _lockWaits);

    /// <summary><c>query-history.json</c> in the folder of <see cref="RecentFilesStore.DefaultPath"/>.</summary>
    public static string DefaultPath { get; } = System.IO.Path.Combine(
        System.IO.Path.GetDirectoryName(RecentFilesStore.DefaultPath)!,
        "query-history.json");

    public string Path { get; }

    /// <summary>Where a damaged file is copied before a write replaces it.</summary>
    public string BackupPath => Path + ".bak";

    /// <summary>
    /// The queries run on the database, newest first. Empty for a missing, damaged or newer file,
    /// or a path that can't be resolved. Blocks on the file: call it off the UI thread.
    /// </summary>
    public IReadOnlyList<QueryHistoryEntry> Load(string databasePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);

        if (TryNormalize(databasePath) is not { } key)
        {
            return [];
        }

        lock (_gate)
        {
            var (databases, _) = Read();
            return databases.TryGetValue(key, out var history) ? history.Entries : [];
        }
    }

    /// <summary>
    /// Puts the query first in the database's history, merged with the newest entry when that has
    /// the same SQL. Keeps each database's newest <see cref="EntriesPerDatabase"/> entries within
    /// <see cref="MaxDatabaseBytes"/> of SQL, and the <see cref="Databases"/> databases used most
    /// recently within <see cref="MaxFileBytes"/>. Empty SQL, SQL over <see cref="MaxEntryBytes"/>,
    /// SQL that may carry a password and a path that can't be resolved leave the history as it is.
    /// Blocks on the file: call it off the UI thread.
    /// </summary>
    /// <returns>
    /// The database's history as it is now, or null when it isn't known: the path can't be
    /// resolved, or the file is there but can't be read now, so nothing was written.
    /// </returns>
    public IReadOnlyList<QueryHistoryEntry>? Add(string databasePath, QueryHistoryEntry entry)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
        ArgumentNullException.ThrowIfNull(entry);

        if (TryNormalize(databasePath) is not { } key)
        {
            return null;
        }

        lock (_gate)
        {
            using var fileLock = AcquireFileLock();
            var (databases, state) = Read();
            var entries = databases.TryGetValue(key, out var known) ? known.Entries : [];
            if (state == FileState.Unreadable)
            {
                // A file that is there but can't be read now is not replaced with less than it holds.
                return null;
            }

            if (!IsKept(entry))
            {
                return entries;
            }

            // A run of the same query again replaces the newest entry rather than repeating it.
            var updated = WithinBudget(entries
                .Skip(entries.Count > 0 && string.Equals(entries[0].Sql, entry.Sql, StringComparison.Ordinal) ? 1 : 0)
                .Prepend(entry));
            var usedAt = known is null || entry.RanAt > known.UsedAt ? entry.RanAt : known.UsedAt;
            databases.Remove(key);

            // The database just used stays; the others keep their places by when they were last used.
            var kept = databases
                .OrderByDescending(pair => pair.Value.UsedAt)
                .Take(Databases - 1)
                .Prepend(new KeyValuePair<string, DatabaseHistory>(key, new DatabaseHistory(usedAt, updated)))
                .ToList();
            FitFile(kept);

            Write(kept, state == FileState.Damaged);
            return updated;
        }
    }

    /// <summary>As <see cref="Load"/>, on the thread pool, after the store's earlier calls of <see cref="LoadAsync"/> and <see cref="AddAsync"/>.</summary>
    public Task<IReadOnlyList<QueryHistoryEntry>> LoadAsync(string databasePath) => Enqueue(() => Load(databasePath));

    /// <summary>As <see cref="Add"/>, on the thread pool, after the store's earlier calls of <see cref="LoadAsync"/> and <see cref="AddAsync"/>, so a database's runs are added in order.</summary>
    public Task<IReadOnlyList<QueryHistoryEntry>?> AddAsync(string databasePath, QueryHistoryEntry entry) => Enqueue(() => Add(databasePath, entry));

    private Task<T> Enqueue<T>(Func<T> work)
    {
        lock (_queueGate)
        {
            var next = _queue.ContinueWith(_ => work(), CancellationToken.None, TaskContinuationOptions.DenyChildAttach, TaskScheduler.Default);
            _queue = next;
            return next;
        }
    }

    private static bool IsKept(QueryHistoryEntry entry) =>
        !string.IsNullOrWhiteSpace(entry.Sql)
        && Encoding.UTF8.GetByteCount(entry.Sql) <= MaxEntryBytes
        && !MayHoldPassword(entry.Sql);

    /// <summary>
    /// Whether the SQL may carry a password: it has a <c>REBUILD</c> statement, which takes one
    /// as an option, or a word or string <c>password</c> in any case, such as a field of a
    /// document. Comments don't count.
    /// </summary>
    private static bool MayHoldPassword(string sql) =>
        SqlScript.Split(sql).Statements.Any(statement => statement.Command == SqlCommand.Rebuild)
        || SqlTokenizer.Read(sql).Any(token =>
            token.Kind is SqlTokenKind.Word or SqlTokenKind.String
            && string.Equals(token.Value, "password", StringComparison.OrdinalIgnoreCase));

    /// <summary>The newest entries, up to <see cref="EntriesPerDatabase"/> and <see cref="MaxDatabaseBytes"/> of SQL.</summary>
    private static List<QueryHistoryEntry> WithinBudget(IEnumerable<QueryHistoryEntry> newestFirst)
    {
        var kept = new List<QueryHistoryEntry>();
        var bytes = 0L;
        foreach (var entry in newestFirst)
        {
            bytes += Encoding.UTF8.GetByteCount(entry.Sql);
            if (kept.Count == EntriesPerDatabase || bytes > MaxDatabaseBytes)
            {
                break;
            }

            kept.Add(entry);
        }

        return kept;
    }

    /// <summary>
    /// Drops the least recently used databases, last in the list, until the file fits in its
    /// budget. The first, the one just used, always stays.
    /// </summary>
    private void FitFile(List<KeyValuePair<string, DatabaseHistory>> databases)
    {
        // The braces and the version; each database adds its key, its history and a separator.
        long size = 64;
        var sizes = databases
            .Select(pair => (long)System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(pair.Key, JsonOptions).Length
                + System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(pair.Value, JsonOptions).Length + 16)
            .ToList();
        size += sizes.Sum();
        while (size > _maxFileBytes && databases.Count > 1)
        {
            size -= sizes[^1];
            sizes.RemoveAt(sizes.Count - 1);
            databases.RemoveAt(databases.Count - 1);
        }
    }

    /// <summary>The databases' histories, and the state of the file they came from.</summary>
    private (Dictionary<string, DatabaseHistory> Databases, FileState State) Read()
    {
        var databases = new Dictionary<string, DatabaseHistory>(FilePaths.Comparer);
        HistoryFile? file;
        try
        {
            // Others may replace or delete the file meanwhile, as this process does to theirs.
            using var stream = new FileStream(Path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            file = System.Text.Json.JsonSerializer.Deserialize<HistoryFile>(stream, JsonOptions);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return (databases, FileState.Missing);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return (databases, FileState.Unreadable);
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException)
        {
            return (databases, FileState.Damaged);
        }

        if (file is { Version: > Version })
        {
            // A newer Studio's file: neither read nor replaced.
            return (databases, FileState.Unreadable);
        }

        if (file is not { Version: Version, Databases: { } stored })
        {
            return (databases, FileState.Damaged);
        }

        foreach (var (key, history) in stored)
        {
            if (string.IsNullOrWhiteSpace(key) || history?.Entries is not { } entries || databases.ContainsKey(key))
            {
                continue;
            }

            // Entries the store would not keep, such as one with a password, go here, and so from the next write.
            databases[key] = new DatabaseHistory(history.UsedAt, WithinBudget(entries.OfType<QueryHistoryEntry>().Where(IsKept)));
        }

        // A hand-edited file may hold more than the store keeps.
        if (databases.Count > Databases)
        {
            foreach (var key in databases.OrderByDescending(pair => pair.Value.UsedAt).Skip(Databases).Select(pair => pair.Key).ToList())
            {
                databases.Remove(key);
            }
        }

        return (databases, FileState.Read);
    }

    private void Write(List<KeyValuePair<string, DatabaseHistory>> databases, bool damaged)
    {
        var temporary = $"{Path}.{Guid.NewGuid():N}.tmp";
        var moved = false;
        try
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(Path))!);
            var file = new HistoryFile(Version, databases.ToDictionary(pair => pair.Key, pair => (DatabaseHistory?)pair.Value, FilePaths.Comparer));
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write))
            {
                System.Text.Json.JsonSerializer.Serialize(stream, file, JsonOptions);
                stream.Flush(flushToDisk: true);
            }

            if (damaged)
            {
                File.Copy(Path, BackupPath, overwrite: true);
            }

            Move(temporary);
            moved = true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            // The history is a convenience: a file that can't be written leaves the old one in place.
        }
        finally
        {
            if (!moved)
            {
                TryDelete(temporary);
            }
        }
    }

    /// <summary>
    /// Moves the temporary file into place, trying again a few times while a reader on Windows
    /// holds it, which shows as a sharing violation or as access denied.
    /// </summary>
    private void Move(string temporary)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                File.Move(temporary, Path, overwrite: true);
                return;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException && attempt < MoveAttempts)
            {
                Thread.Sleep(10 << attempt);
            }
        }
    }

    /// <summary>
    /// Holds <c>query-history.json.lock</c> open for this process alone, which other processes wait
    /// for, or null when it can't be had within the lock timeout. The file stays, empty: deleting
    /// it on close would let two processes hold different files of one name.
    /// </summary>
    private FileStream? AcquireFileLock()
    {
        var lockPath = Path + ".lock";
        try
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(lockPath))!);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            // No folder, no history file either: the write that follows fails quietly too.
            return null;
        }

        var deadline = DateTime.UtcNow + _lockTimeout;
        var waited = false;
        while (true)
        {
            try
            {
                return new FileStream(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            }
            catch (IOException) when (DateTime.UtcNow < deadline)
            {
                if (!waited)
                {
                    waited = true;
                    Interlocked.Increment(ref _lockWaits);
                }

                Thread.Sleep(5);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
            {
                return null;
            }
        }
    }

    private static string? TryNormalize(string filename)
    {
        try
        {
            return FilePaths.Normalize(filename);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return null;
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            // Nothing more to do: a stray temporary file is harmless.
        }
    }

    private enum FileState
    {
        /// <summary>No file yet.</summary>
        Missing,

        /// <summary>Read as version 1.</summary>
        Read,

        /// <summary>There, but not JSON of version 1: the next write keeps a copy, then replaces it.</summary>
        Damaged,

        /// <summary>There, but can't be read now, such as while another process holds it, or written by a newer Studio: left alone.</summary>
        Unreadable,
    }

    /// <summary>The file as stored: its version and each database's history by normalized path.</summary>
    private sealed record HistoryFile(int Version, Dictionary<string, DatabaseHistory?>? Databases);

    /// <summary>One database's history: when it was last used, and its entries, newest first.</summary>
    private sealed record DatabaseHistory(DateTimeOffset UsedAt, List<QueryHistoryEntry> Entries);
}
