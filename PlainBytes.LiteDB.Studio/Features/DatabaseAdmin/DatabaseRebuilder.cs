using PlainBytes.LiteDB.Engine;
using PlainBytes.LiteDB.Studio.Features.OpenDatabase;
using PlainBytes.LiteDB.Studio.Features.Workspace;
using PlainBytes.LiteDB.Studio.Services;
using PlainBytes.LiteDB.Studio.Shell;

namespace PlainBytes.LiteDB.Studio.Features.DatabaseAdmin;

/// <summary>What a rebuild did.</summary>
public enum RebuildOutcome
{
    /// <summary>The file was rebuilt and opened again with the new options.</summary>
    Rebuilt,

    /// <summary>A document of the database refused to close. Nothing changed and the database stays open.</summary>
    RefusedByCloseGuard,

    /// <summary>The rebuild failed and the database was opened again with its old options.</summary>
    FailedReopenedWithOldOptions,

    /// <summary>
    /// The file was rebuilt, but it opened only with its old options, so the new password or
    /// collation may not show until the database is opened again with them.
    /// </summary>
    RebuiltReopenedWithOldOptions,

    /// <summary>
    /// The rebuild failed and the database could not be opened again. It stays closed, and the
    /// message names the files the data is in.
    /// </summary>
    FailedAndClosed,

    /// <summary>The database is open read-only, so it can't be rebuilt. Nothing changed.</summary>
    ReadOnlyRefused,
}

/// <summary>What a rebuild did, and the files it left.</summary>
/// <param name="Outcome">What happened.</param>
/// <param name="Message">Why it did not rebuild, written for people; null when it rebuilt.</param>
/// <param name="BackupFilename">The copy of the file as it was before the rebuild, or null if there is none.</param>
/// <param name="LogBackupFilename">The copy of the log file as it was before the rebuild, or null if there is none.</param>
/// <param name="SavedBytes">How many bytes smaller the file is, or null if it was not rebuilt.</param>
/// <param name="TempFilename">The engine's half-made rebuilt file, if the rebuild left it behind.</param>
/// <param name="TempLogFilename">The log of the engine's rebuilt file, if the rebuild left it behind.</param>
public sealed record RebuildResult(
    RebuildOutcome Outcome,
    string? Message = null,
    string? BackupFilename = null,
    string? LogBackupFilename = null,
    long? SavedBytes = null,
    string? TempFilename = null,
    string? TempLogFilename = null);

/// <summary>
/// Rebuilds an open database, optionally with a new password or collation. The engine's own
/// rebuild reopens the file with the old password and collation, which fails once they changed,
/// so this closes the database through the shell, rebuilds the file in a temporary service and
/// opens it again with the new options. The engine keeps a <c>-backup</c> copy of the old file.
/// </summary>
public sealed class DatabaseRebuilder
{
    public const string ReadOnlyMessage = "A read-only database can't be rebuilt. Open it without read-only to rebuild it.";

    public const string CloseRefusedMessage = "The rebuild was cancelled because a document of this database did not close.";

    public const string FailedMessage = "The rebuild failed.";

    public const string NotReopenedMessage = "The database did not open again.";

    public const string RebuiltWithOldOptionsMessage = "The database was rebuilt, but it opened only with its old settings.";

    public const string RebuiltNotReopenedMessage = "The database was rebuilt, but it could not be opened again.";

    private readonly IDatabaseWorkspace _workspace;
    private readonly IDatabaseOpener _opener;
    private readonly Func<string, DatabaseService?> _findDatabase;
    private readonly RecentFilesStore? _recentFiles;

    /// <summary>Closes, reopens and finds the database through the main window.</summary>
    /// <param name="shell">The main window.</param>
    /// <param name="recentFiles">Where the reopened file is recorded, without its password; null records nothing.</param>
    public DatabaseRebuilder(MainWindowViewModel shell, RecentFilesStore? recentFiles = null)
        : this(shell, shell, FindIn(shell), recentFiles)
    {
    }

    /// <param name="workspace">Closes the database and its documents.</param>
    /// <param name="opener">Opens the rebuilt file and adds it to the open databases.</param>
    /// <param name="findDatabase">Finds the open database of a file, or null, to confirm a reopen.</param>
    /// <param name="recentFiles">Where the reopened file is recorded, without its password; null records nothing.</param>
    public DatabaseRebuilder(
        IDatabaseWorkspace workspace,
        IDatabaseOpener opener,
        Func<string, DatabaseService?> findDatabase,
        RecentFilesStore? recentFiles = null)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        ArgumentNullException.ThrowIfNull(opener);
        ArgumentNullException.ThrowIfNull(findDatabase);

        _workspace = workspace;
        _opener = opener;
        _findDatabase = findDatabase;
        _recentFiles = recentFiles;
    }

    /// <summary>
    /// Closes the database, rebuilds its file and opens it again. Called on the UI thread; the
    /// database and file work runs on other threads.
    /// </summary>
    /// <exception cref="ArgumentException">The request's collation is not valid. Nothing changed.</exception>
    public async Task<RebuildResult> RebuildAsync(DatabaseService database, RebuildRequest request)
    {
        ArgumentNullException.ThrowIfNull(database);
        ArgumentNullException.ThrowIfNull(request);

        var oldOptions = database.Options;
        if (oldOptions.ReadOnly)
        {
            return new RebuildResult(RebuildOutcome.ReadOnlyRefused, ReadOnlyMessage);
        }

        // The engine needs the collation to rebuild with: a null one would reset it to the default.
        var collation = request.Collation is { } requested
            ? ParseCollation(requested)
            : new Collation(await database.Worker.RunAsync(db => db.Pragma("COLLATION").AsString));

        // Keeping the password passes the current one: a null password removes the encryption.
        var password = request.KeepPassword ? oldOptions.Password : request.NewPassword;
        var newOptions = oldOptions with
        {
            Password = string.IsNullOrEmpty(password) ? null : password,
            Collation = request.Collation is null ? oldOptions.Collation : collation.ToString(),
        };

        bool closed;
        try
        {
            closed = await _workspace.CloseDatabaseAsync(database);
        }
        catch (Exception ex) when (database.IsOpen)
        {
            return new RebuildResult(RebuildOutcome.RefusedByCloseGuard, $"{CloseRefusedMessage} {ex.Message}");
        }
        catch (Exception)
        {
            // A document failed while it closed, but the database closed: go on.
            closed = true;
        }

        if (!closed)
        {
            return new RebuildResult(RebuildOutcome.RefusedByCloseGuard, CloseRefusedMessage);
        }

        var files = await Task.Run(() => RebuildFiles.Predict(oldOptions.Filename));
        var (engineSaved, rebuildError) = await RebuildFileAsync(oldOptions, new RebuildOptions
        {
            Password = newOptions.Password,
            Collation = collation,
            IncludeErrorReport = request.IncludeErrorReport,
        });

        var settled = await Task.Run(() => RebuildFilePlanner.Settle(files));
        var leftovers = await Task.Run(() => RebuildLeftovers.Find(files));

        if (settled.State == RebuildFileState.Lost)
        {
            var reason = Reason(rebuildError ?? settled.Error);
            return leftovers.Result(
                RebuildOutcome.FailedAndClosed,
                $"{reason} The file could not be put back, so the database stays closed. {await Task.Run(files.Describe)}");
        }

        if (settled.State == RebuildFileState.Rebuilt)
        {
            var saved = engineSaved ?? await Task.Run(() => SavedBytes(files));
            var newFailure = await TryOpenAsync(newOptions);
            if (newFailure is null)
            {
                if (_recentFiles is { } recentFiles)
                {
                    await Task.Run(() => recentFiles.Add(newOptions));
                }

                return leftovers.Result(RebuildOutcome.Rebuilt, savedBytes: saved);
            }

            // The file is the rebuilt one: say so, rather than that the rebuild failed.
            if (await TryOpenAsync(oldOptions) is { } oldFailure)
            {
                return leftovers.Result(
                    RebuildOutcome.FailedAndClosed,
                    Sentences(RebuiltNotReopenedMessage, newFailure, oldFailure),
                    saved);
            }

            return leftovers.Result(
                RebuildOutcome.RebuiltReopenedWithOldOptions,
                Sentences(RebuiltWithOldOptionsMessage, newFailure),
                saved);
        }

        var message = Reason((rebuildError ?? settled.Error)?.Message);
        if (await TryOpenAsync(oldOptions) is { } reopenFailure)
        {
            return leftovers.Result(RebuildOutcome.FailedAndClosed, $"{message} The database could not be opened again. {reopenFailure}");
        }

        return leftovers.Result(RebuildOutcome.FailedReopenedWithOldOptions, message);
    }

    private static Func<string, DatabaseService?> FindIn(MainWindowViewModel shell)
    {
        ArgumentNullException.ThrowIfNull(shell);
        return filename => shell.Workspace.Find(filename)?.Database;
    }

    private static string Reason(Exception? error) => Reason(error?.Message);

    private static string Reason(string? reason) => Sentences(FailedMessage, reason);

    private static string Sentences(params string?[] sentences) =>
        string.Join(" ", sentences.Where(sentence => !string.IsNullOrWhiteSpace(sentence)));

    private static Collation ParseCollation(string collation)
    {
        try
        {
            return new Collation(collation);
        }
        catch (Exception ex) when (ex is LiteException or ArgumentException or IndexOutOfRangeException)
        {
            throw new ArgumentException($"The collation '{collation}' is not valid.", nameof(collation), ex);
        }
    }

    /// <summary>Opens the file through the shell and confirms it is open. Returns why it did not open, or null.</summary>
    private async Task<string?> TryOpenAsync(ConnectionOptions options)
    {
        try
        {
            await _opener.OpenAsync(options);
        }
        catch (DatabaseOpenException ex)
        {
            return ex.Message;
        }

        return _findDatabase(options.Filename) is { IsOpen: true } ? null : NotReopenedMessage;
    }

    /// <summary>
    /// Rebuilds the closed file in a temporary service with the old options and connection type, so
    /// the file stays registered against a second open, a shared connection keeps the other
    /// processes out for the whole rebuild, and the work runs off the UI thread. The engine then
    /// reopens the file with the old options, which fails once the password or collation changed;
    /// <see cref="RebuildFilePlanner"/> reads what happened from the files.
    /// </summary>
    private static async Task<(long? Saved, Exception? Error)> RebuildFileAsync(ConnectionOptions oldOptions, RebuildOptions options)
    {
        // No auto-rebuild: a recovery while opening would write a backup of its own.
        var service = new DatabaseService(oldOptions with { ReadOnly = false, AutoRebuild = false });
        long? saved = null;
        Exception? error = null;
        try
        {
            await service.OpenAsync();
            saved = await service.Worker.RunAsync(db => db.Rebuild(options));
        }
        catch (Exception ex)
        {
            error = ex;
        }
        finally
        {
            try
            {
                await service.CloseAsync();
            }
            catch (Exception ex)
            {
                // The engine may have failed to reopen the rebuilt file and be half closed.
                error ??= ex;
            }
        }

        return (saved, error);
    }

    private static long? SavedBytes(RebuildFiles files) =>
        File.Exists(files.Backup) && File.Exists(files.Data)
            ? new FileInfo(files.Backup).Length - new FileInfo(files.Data).Length
            : null;

}

/// <summary>The files a rebuild made that are still there, each null when it is not.</summary>
/// <param name="Backup">The copy of the data file as it was before the rebuild.</param>
/// <param name="LogBackup">The copy of the log file as it was before the rebuild.</param>
/// <param name="Temp">The engine's rebuilt file, when it did not take the data file's place.</param>
/// <param name="TempLog">The log of the engine's rebuilt file.</param>
public sealed record RebuildLeftovers(string? Backup, string? LogBackup, string? Temp, string? TempLog)
{
    /// <summary>Looks for the files. Touches the disk: call it off the UI thread.</summary>
    public static RebuildLeftovers Find(RebuildFiles files)
    {
        ArgumentNullException.ThrowIfNull(files);

        return new(
            Path.Exists(files.Backup) ? files.Backup : null,
            Path.Exists(files.LogBackup) ? files.LogBackup : null,
            Path.Exists(files.Temp) ? files.Temp : null,
            Path.Exists(files.TempLog) ? files.TempLog : null);
    }

    /// <summary>A result that names these files.</summary>
    public RebuildResult Result(RebuildOutcome outcome, string? message = null, long? savedBytes = null) =>
        new(outcome, message, Backup, LogBackup, savedBytes, Temp, TempLog);
}

/// <summary>
/// The files a rebuild of one data file touches, named as the engine names them. The backup,
/// log backup and temporary names are numbered past existing files, so before the rebuild none
/// of them exists and any that exists after was made by it.
/// </summary>
public sealed record RebuildFiles(string Data, string Log, string Backup, string LogBackup, string Temp)
{
    /// <summary>The log of the engine's rebuilt file, named as the engine names a log.</summary>
    public string TempLog => SuffixFile(Temp, "-log", checkIfExists: false);

    /// <summary>The names the engine will use for a rebuild of this file now.</summary>
    public static RebuildFiles Predict(string filename)
    {
        var data = Path.GetFullPath(filename);
        var log = SuffixFile(data, "-log", checkIfExists: false);
        return new RebuildFiles(data, log, SuffixFile(data, "-backup"), SuffixFile(log, "-backup"), SuffixFile(data, "-temp"));
    }

    /// <summary>Names the files that exist, for people.</summary>
    public string Describe()
    {
        var named = new (string Label, string Path)[]
        {
            ("the database file", Data),
            ("the backup of the database file", Backup),
            ("the rebuilt file", Temp),
            ("the log of the rebuilt file", TempLog),
            ("the log file", Log),
            ("the backup of the log file", LogBackup),
        };
        var existing = named.Where(file => System.IO.Path.Exists(file.Path)).Select(file => $"{file.Label}: {file.Path}").ToList();
        return existing.Count == 0
            ? $"None of its files are left, under {Data}."
            : $"Its files are {string.Join("; ", existing)}.";
    }

    /// <summary>The name the engine gives a file next to <paramref name="filename"/>, numbered if it exists.</summary>
    private static string SuffixFile(string filename, string suffix, bool checkIfExists = true)
    {
        var folder = System.IO.Path.GetDirectoryName(filename) ?? string.Empty;
        var stem = System.IO.Path.GetFileNameWithoutExtension(filename);
        var extension = System.IO.Path.GetExtension(filename);
        var candidate = System.IO.Path.Combine(folder, stem + suffix + extension);
        for (var count = 1; checkIfExists && File.Exists(candidate); count++)
        {
            candidate = System.IO.Path.Combine(folder, $"{stem}{suffix}-{count}{extension}");
        }

        return candidate;
    }
}

/// <summary>The state of the files after a rebuild, once they are put in order.</summary>
public enum RebuildFileState
{
    /// <summary>The data file is the rebuilt file.</summary>
    Rebuilt,

    /// <summary>The data file and its log are as they were before the rebuild.</summary>
    Unchanged,

    /// <summary>Neither: the database must not be opened, or it would start empty or lose its log.</summary>
    Lost,
}

/// <summary>A file to rename.</summary>
public sealed record RebuildFileMove(string From, string To);

/// <summary>One way to put the files in order: the renames, in order, and the state they leave.</summary>
public sealed record RebuildFileRepair(RebuildFileState State, IReadOnlyList<RebuildFileMove> Moves);

/// <summary>What <see cref="RebuildFilePlanner.Settle"/> did, and the first rename that failed on the way, if any.</summary>
public sealed record RebuildFileSettlement(RebuildFileState State, Exception? Error);

/// <summary>
/// Puts the files in order after a rebuild. The engine renames the log to its backup, the data
/// file to its backup (retrying for a while), then the rebuilt temporary file to the data file.
/// A failure between those renames leaves a partial state that must never be opened as it is.
/// </summary>
public static class RebuildFilePlanner
{
    /// <summary>
    /// The ways to put the files in order, best first. Each later way is tried when a rename of
    /// the one before fails. The last is always <see cref="RebuildFileState.Lost"/> with no renames.
    /// </summary>
    /// <param name="files">The names of the files.</param>
    /// <param name="exists">Whether a file exists now.</param>
    public static IReadOnlyList<RebuildFileRepair> Plan(RebuildFiles files, Func<string, bool> exists)
    {
        ArgumentNullException.ThrowIfNull(files);
        ArgumentNullException.ThrowIfNull(exists);

        var data = exists(files.Data);
        var backup = exists(files.Backup);
        var temp = exists(files.Temp);
        var log = exists(files.Log);
        var logBackup = exists(files.LogBackup);

        var plan = new List<RebuildFileRepair>();
        if (data && backup)
        {
            // The rebuilt file has taken the data file's place, unless it is still there too:
            // then the data file is something else, so trust neither.
            if (!temp)
            {
                plan.Add(Repair(RebuildFileState.Rebuilt));
            }
        }
        else if (backup && log && !logBackup)
        {
            // A log at the data file's log path without its backup is not the old file's log,
            // which the engine moved first, and not the rebuilt file's: whichever file goes to
            // the data path would open with it, so leave them all.
        }
        else if (backup)
        {
            if (temp && !log)
            {
                // Finish the swap. The log backup stays: the rebuilt file holds its pages. A log at
                // the data file's log path would open with the rebuilt file, so not with one there.
                plan.Add(Repair(RebuildFileState.Rebuilt, new RebuildFileMove(files.Temp, files.Data)));
            }

            // Or undo it: the old file and its log go back.
            if (!(logBackup && log))
            {
                var undo = new List<RebuildFileMove>();
                if (logBackup)
                {
                    undo.Add(new RebuildFileMove(files.LogBackup, files.Log));
                }

                undo.Add(new RebuildFileMove(files.Backup, files.Data));
                plan.Add(new RebuildFileRepair(RebuildFileState.Unchanged, undo));
            }
        }
        else if (data)
        {
            // The data file never moved, but its log may have.
            if (!logBackup)
            {
                plan.Add(Repair(RebuildFileState.Unchanged));
            }
            else if (!log)
            {
                plan.Add(Repair(RebuildFileState.Unchanged, new RebuildFileMove(files.LogBackup, files.Log)));
            }
        }

        plan.Add(Repair(RebuildFileState.Lost));
        return plan;
    }

    /// <summary>
    /// Plans with the files as they are and makes the renames of the first way that works.
    /// Touches the disk: call it off the UI thread.
    /// </summary>
    public static RebuildFileSettlement Settle(RebuildFiles files)
    {
        ArgumentNullException.ThrowIfNull(files);

        Exception? error = null;
        foreach (var repair in Plan(files, Path.Exists))
        {
            if (repair.State == RebuildFileState.Lost)
            {
                break;
            }

            try
            {
                foreach (var move in repair.Moves)
                {
                    File.Move(move.From, move.To, overwrite: false);
                }

                return new RebuildFileSettlement(repair.State, error);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                error ??= ex;
            }
        }

        return new RebuildFileSettlement(RebuildFileState.Lost, error);
    }

    private static RebuildFileRepair Repair(RebuildFileState state, params RebuildFileMove[] moves) => new(state, moves);
}
