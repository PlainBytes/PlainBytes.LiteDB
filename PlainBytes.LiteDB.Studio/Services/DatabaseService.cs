namespace PlainBytes.LiteDB.Studio.Services;

/// <summary>
/// One open database. All database access runs on worker threads, never on the calling
/// thread: <see cref="Worker"/> opens and closes the database and runs general work, and
/// <see cref="CreateWorker"/> adds threads for work that needs its own transaction.
/// A file can be open in only one service at a time in this process.
/// </summary>
public sealed class DatabaseService : IAsyncDisposable
{
    private readonly List<DatabaseWorker> _workers = [];
    private readonly Lock _gate = new();
    private readonly string _name;
    private LiteDatabase? _database;
    private string? _registeredPath;
    private int _workerCount;
    private bool _opened;
    private bool _closed;

    public DatabaseService(ConnectionOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        Options = options;
        _name = $"LiteDB Studio: {Path.GetFileName(options.Filename)}";
        Worker = new DatabaseWorker(_name, GetDatabase);
    }

    public ConnectionOptions Options { get; }

    /// <summary>The default worker, which opens and closes the database.</summary>
    public DatabaseWorker Worker { get; }

    public bool IsOpen
    {
        get
        {
            lock (_gate)
            {
                return _database is not null && !_closed;
            }
        }
    }

    /// <summary>
    /// Opens the database on <see cref="Worker"/>. On failure the worker ends, the file is
    /// released and a <see cref="DatabaseOpenException"/> is thrown; create a new service to retry.
    /// </summary>
    public async Task OpenAsync()
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_closed, this);
            if (_opened)
            {
                throw new InvalidOperationException("The database is already open.");
            }

            _opened = true;
        }

        LiteDatabase database;
        try
        {
            var path = OpenFiles.Register(Options.Filename);
            lock (_gate)
            {
                _registeredPath = path;
            }

            database = await Worker.RunAsync(() => Open(Options));
        }
        catch (Exception ex)
        {
            lock (_gate)
            {
                _closed = true;
            }

            ReleasePath();
            await Task.Run(Worker.Dispose);
            throw ex as DatabaseOpenException ?? DatabaseOpenException.From(ex, Options);
        }

        bool closedWhileOpening;
        lock (_gate)
        {
            closedWhileOpening = _closed;
            if (!closedWhileOpening)
            {
                _database = database;
            }
        }

        if (closedWhileOpening)
        {
            // CloseAsync ran while the file was opening and has already ended the worker.
            database.Dispose();
            ReleasePath();
            throw new ObjectDisposedException(nameof(DatabaseService), "The database was closed while it was opening.");
        }
    }

    /// <summary>
    /// Starts another worker thread on this database, for example one per SQL tab, so its
    /// transactions stay on one thread. When the worker ends, a transaction it left open is
    /// rolled back. The service disposes it on close if the caller has not.
    /// Not supported for a <see cref="ConnectionType.Shared"/> connection: there a transaction holds
    /// a process-wide lock that would block every other thread, so all work runs on <see cref="Worker"/>.
    /// </summary>
    public DatabaseWorker CreateWorker()
    {
        if (Options.Connection == ConnectionType.Shared)
        {
            throw new NotSupportedException(
                "A shared connection runs all its work on the default worker. Open the file with a direct connection to use more workers.");
        }

        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_closed, this);
            if (_database is null)
            {
                throw new InvalidOperationException("The database is not open.");
            }

            _workers.RemoveAll(worker => !worker.IsRunning);

            var worker = new DatabaseWorker($"{_name} #{++_workerCount}", GetDatabase, database => database.Rollback());
            _workers.Add(worker);
            return worker;
        }
    }

    /// <summary>Lists the user collections and the $system collections, each sorted by name.</summary>
    public Task<DatabaseCollections> GetCollectionsAsync() =>
        Worker.RunAsync(database =>
        {
            var user = new List<string>();
            var system = new List<string>();

            using var reader = database.Execute("SELECT name, type FROM $cols");
            while (reader.Read())
            {
                var name = reader.Current["name"].AsString;
                (reader.Current["type"].AsString == "system" ? system : user).Add(name);
            }

            user.Sort(StringComparer.OrdinalIgnoreCase);
            system.Sort(StringComparer.Ordinal);
            return new DatabaseCollections(user, system);
        });

    /// <summary>
    /// Ends the extra workers, rolling back what they left open, then closes the database and
    /// ends the default worker.
    /// </summary>
    public async Task CloseAsync()
    {
        DatabaseWorker[] workers;
        lock (_gate)
        {
            if (_closed)
            {
                return;
            }

            _closed = true;
            workers = [.. _workers];
            _workers.Clear();
        }

        await Task.Run(() =>
        {
            foreach (var worker in workers)
            {
                worker.Dispose();
            }
        });

        LiteDatabase? database;
        lock (_gate)
        {
            database = _database;
            _database = null;
        }

        try
        {
            if (database is not null)
            {
                await Worker.RunAsync(database.Dispose);
            }
        }
        finally
        {
            await Task.Run(Worker.Dispose);

            // While an open is still running, OpenAsync releases the path once it has closed the file.
            if (database is not null)
            {
                ReleasePath();
            }
        }
    }

    public async ValueTask DisposeAsync() => await CloseAsync();

    private static LiteDatabase Open(ConnectionOptions options)
    {
        var database = new LiteDatabase(options.ToConnectionString());
        try
        {
            // A shared connection opens the file only on first use: read it now so errors surface here.
            _ = database.UserVersion;
            return database;
        }
        catch
        {
            database.Dispose();
            throw;
        }
    }

    private LiteDatabase GetDatabase()
    {
        lock (_gate)
        {
            return _database ?? throw new InvalidOperationException("The database is not open.");
        }
    }

    private void ReleasePath()
    {
        string? path;
        lock (_gate)
        {
            path = _registeredPath;
            _registeredPath = null;
        }

        if (path is not null)
        {
            OpenFiles.Release(path);
        }
    }

    /// <summary>
    /// The files open in this process. Two direct connections to one file corrupt it, and not
    /// every OS stops that, so a file opens in only one service at a time.
    /// </summary>
    private static class OpenFiles
    {
        private static readonly HashSet<string> Paths = new(
            OperatingSystem.IsWindows() || OperatingSystem.IsMacOS() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);

        private static readonly Lock Gate = new();

        /// <summary>Registers the file and returns its normalized path, or throws if it is already open.</summary>
        public static string Register(string filename)
        {
            var path = Normalize(filename);
            lock (Gate)
            {
                if (!Paths.Add(path))
                {
                    throw new DatabaseOpenException(filename, DatabaseOpenError.AlreadyOpen, "This file is already open in the Studio.");
                }
            }

            return path;
        }

        public static void Release(string path)
        {
            lock (Gate)
            {
                Paths.Remove(path);
            }
        }

        /// <summary>The full path with every symbolic link along it resolved.</summary>
        private static string Normalize(string filename)
        {
            var full = Path.GetFullPath(filename);
            var root = Path.GetPathRoot(full) ?? string.Empty;
            var resolved = root;

            foreach (var part in full[root.Length..].Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries))
            {
                resolved = Path.Combine(resolved, part);
                FileSystemInfo entry = Directory.Exists(resolved) ? new DirectoryInfo(resolved) : new FileInfo(resolved);
                if (entry.Exists && entry.LinkTarget is not null)
                {
                    resolved = entry.ResolveLinkTarget(returnFinalTarget: true)?.FullName ?? resolved;
                }
            }

            return Path.TrimEndingDirectorySeparator(resolved);
        }
    }
}

/// <summary>The collections of one database.</summary>
public sealed record DatabaseCollections(IReadOnlyList<string> User, IReadOnlyList<string> System);
