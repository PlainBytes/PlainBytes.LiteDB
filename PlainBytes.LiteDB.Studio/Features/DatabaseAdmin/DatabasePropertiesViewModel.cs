using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PlainBytes.LiteDB.Engine;
using PlainBytes.LiteDB.Studio.Services;
using PlainBytes.LiteDB.Studio.Shell;

namespace PlainBytes.LiteDB.Studio.Features.DatabaseAdmin;

/// <summary>The pragmas of a database as read from it.</summary>
public sealed record DatabasePragmas(int UserVersion, int Timeout, long LimitSize, bool UtcDate, int Checkpoint, string Collation)
{
    /// <summary>Reads them. Runs on a database worker.</summary>
    public static DatabasePragmas Read(LiteDatabase database)
    {
        ArgumentNullException.ThrowIfNull(database);

        return new DatabasePragmas(
            database.Pragma(Pragmas.USER_VERSION).AsInt32,
            database.Pragma(Pragmas.TIMEOUT).AsInt32,
            database.Pragma(Pragmas.LIMIT_SIZE).AsInt64,
            database.Pragma(Pragmas.UTC_DATE).AsBoolean,
            database.Pragma(Pragmas.CHECKPOINT).AsInt32,
            database.Pragma(Pragmas.COLLATION).AsString);
    }
}

/// <summary>
/// The properties tab of one database: its pragmas, with USER_VERSION, TIMEOUT, LIMIT_SIZE,
/// UTC_DATE and CHECKPOINT editable and COLLATION read-only, and a checkpoint. "Save changes"
/// applies only the values that differ from the ones read, on the database's worker, then reads
/// them all again. Errors show in the tab, in words. A read-only database can't be edited or
/// checkpointed.
/// </summary>
public sealed partial class DatabasePropertiesViewModel : ObservableObject, IDocument, IDatabaseDocument
{
    public const string LoadingText = "Reading the properties…";

    public const string SavedText = "The changes were saved.";

    public const string NoChangesText = "Nothing has changed.";

    public const string CheckpointDoneText = "The checkpoint wrote the log into the data file.";

    public const string ReadOnlyText = "This database is open read-only, so its properties can't change. Open it without read-only to change them.";

    public const string UserVersionMessage = "The user version must be a whole number.";

    public const string TimeoutMessage = "The timeout must be a whole number of seconds, greater than zero.";

    public const string LimitSizeMessage = "The size limit must be a whole number of bytes, at least 32768. Leave it empty for no limit.";

    public const string CheckpointMessage = "The checkpoint size must be a whole number of pages, zero or more.";

    /// <summary>The hint under the checkpoint size. The engine checkpoints on close only when the size is above zero.</summary>
    public const string CheckpointHint =
        "0 writes the log into the data file only when you run a checkpoint. It is not written when the database closes, so keep the -log file with the database.";

    /// <summary>Why a checkpoint timed out: another worker holds a transaction open.</summary>
    public const string CheckpointLockedMessage = "A tab has an open transaction. Commit or roll it back, then run the checkpoint again.";

    /// <summary>The size of a page of the data file.</summary>
    public const long PageSize = 8192;

    /// <summary>The smallest size limit the engine accepts: 4 pages.</summary>
    public const long MinimumLimitSize = 4 * 8192;

    private readonly Action<LiteDatabase, string, BsonValue> _setPragma;

    /// <param name="database">The open database whose properties show.</param>
    /// <param name="setPragma">
    /// Sets one pragma, on the worker. Null sets it with <see cref="LiteDatabase.Pragma(string, BsonValue)"/>;
    /// tests pass one that fails part-way.
    /// </param>
    public DatabasePropertiesViewModel(DatabaseService database, Action<LiteDatabase, string, BsonValue>? setPragma = null)
    {
        ArgumentNullException.ThrowIfNull(database);

        _setPragma = setPragma ?? ((db, name, value) => db.Pragma(name, value));
        Database = database;
        Filename = Path.GetFileName(database.Options.Filename);
        IsReadOnly = database.Options.ReadOnly;
    }

    public DatabaseService Database { get; }

    public string Title => $"{Filename} properties";

    /// <summary>The name of the database file, without its folder.</summary>
    public string Filename { get; }

    public bool IsReadOnly { get; }

    /// <summary>The values as last read, or null before they are.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Collation), nameof(CanEdit))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand), nameof(RevertCommand))]
    public partial DatabasePragmas? Loaded { get; private set; }

    /// <summary>COLLATION, which only a rebuild changes.</summary>
    public string? Collation => Loaded?.Collation;

    [ObservableProperty]
    public partial string UserVersionText { get; set; } = string.Empty;

    /// <summary>TIMEOUT, in seconds.</summary>
    [ObservableProperty]
    public partial string TimeoutText { get; set; } = string.Empty;

    /// <summary>LIMIT_SIZE, in bytes. Empty means no limit.</summary>
    [ObservableProperty]
    public partial string LimitSizeText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool UtcDate { get; set; }

    /// <summary>
    /// CHECKPOINT, in pages of the log. Zero writes the log into the data file only when a
    /// checkpoint runs, not when the database closes: the -log file must stay with the database.
    /// </summary>
    [ObservableProperty]
    public partial string CheckpointText { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanEdit))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand), nameof(RevertCommand), nameof(CheckpointCommand))]
    public partial bool IsBusy { get; private set; }

    /// <summary>Whether the values can be edited: read, not read-only, and not busy.</summary>
    public bool CanEdit => Loaded is not null && !IsReadOnly && !IsBusy;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Error), nameof(UserVersionError), nameof(TimeoutError), nameof(LimitSizeError), nameof(CheckpointError), nameof(GeneralError))]
    private partial FormError? Problem { get; set; }

    /// <summary>Why the last read, save or checkpoint failed, in words, or null.</summary>
    public string? Error => Problem?.Message;

    public string? UserVersionError => Problem.At(nameof(UserVersionText));

    public string? TimeoutError => Problem.At(nameof(TimeoutText));

    public string? LimitSizeError => Problem.At(nameof(LimitSizeText));

    public string? CheckpointError => Problem.At(nameof(CheckpointText));

    /// <summary>The error when it is about the whole form, or null.</summary>
    public string? GeneralError => Problem.At(null);

    /// <summary>What the last save or checkpoint did, in words, or null. An edit after it clears it.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DoneText), nameof(PlainStatus), nameof(IsReading))]
    public partial string? Status { get; private set; }

    /// <summary>The status when it is a result worth confirming, or null.</summary>
    public string? DoneText => Status is SavedText or CheckpointDoneText ? Status : null;

    /// <summary>Any other status, such as that the properties are being read, or null.</summary>
    public string? PlainStatus => DoneText is null ? Status : null;

    /// <summary>Whether the status says that the properties are being read.</summary>
    public bool IsReading => Status == LoadingText;

    /// <summary>Whether a field differs from the value read, or holds a value that is not valid.</summary>
    public bool HasUnsavedEdits => Loaded is not null && ReadChanges() is var (changes, error) && (changes.Count > 0 || error is not null);

    /// <summary>The checkpoint's failure in words, for the tab and the menu item.</summary>
    public static string DescribeCheckpointFailure(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);

        return exception is LiteException { ErrorCode: LiteException.LOCK_TIMEOUT }
            ? CheckpointLockedMessage
            : $"The checkpoint failed. {exception.Message}";
    }

    /// <summary>Reads the pragmas on the worker and shows them, replacing any edits.</summary>
    public async Task LoadAsync()
    {
        IsBusy = true;
        Status = LoadingText;
        try
        {
            Show(await Database.Worker.RunAsync(DatabasePragmas.Read));
            Problem = null;
            Status = null;
        }
        catch (Exception ex)
        {
            Status = null;
            Problem = new FormError($"The properties could not be read. {ex.Message}");
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>
    /// The pragmas whose typed value differs from the one read, in the order they are applied, or
    /// why a typed value is not valid, in words.
    /// </summary>
    public (IReadOnlyList<KeyValuePair<string, BsonValue>> Changes, FormError? Error) ReadChanges()
    {
        var changes = new List<KeyValuePair<string, BsonValue>>();
        if (Loaded is not { } loaded)
        {
            return (changes, null);
        }

        if (!TryParse(UserVersionText, out int userVersion))
        {
            return (changes, new FormError(UserVersionMessage, nameof(UserVersionText)));
        }

        if (!TryParse(TimeoutText, out int timeout) || timeout <= 0)
        {
            return (changes, new FormError(TimeoutMessage, nameof(TimeoutText)));
        }

        long limitSize = long.MaxValue;
        if (!string.IsNullOrWhiteSpace(LimitSizeText) && (!TryParse(LimitSizeText, out limitSize) || limitSize < MinimumLimitSize))
        {
            return (changes, new FormError(LimitSizeMessage, nameof(LimitSizeText)));
        }

        if (!TryParse(CheckpointText, out int checkpoint) || checkpoint < 0)
        {
            return (changes, new FormError(CheckpointMessage, nameof(CheckpointText)));
        }

        if (userVersion != loaded.UserVersion)
        {
            changes.Add(new(Pragmas.USER_VERSION, new BsonValue(userVersion)));
        }

        if (timeout != loaded.Timeout)
        {
            changes.Add(new(Pragmas.TIMEOUT, new BsonValue(timeout)));
        }

        if (UtcDate != loaded.UtcDate)
        {
            changes.Add(new(Pragmas.UTC_DATE, new BsonValue(UtcDate)));
        }

        if (checkpoint != loaded.Checkpoint)
        {
            changes.Add(new(Pragmas.CHECKPOINT, new BsonValue(checkpoint)));
        }

        // The size limit last: it is the one the engine may still refuse, when pages in the log
        // make the database larger than its data file, and then the others are saved.
        if (limitSize != loaded.LimitSize)
        {
            changes.Add(new(Pragmas.LIMIT_SIZE, new BsonValue(limitSize)));
        }

        return (changes, null);
    }

    [RelayCommand(CanExecute = nameof(CanSave))]
    private async Task SaveAsync()
    {
        var (changes, invalid) = ReadChanges();
        Status = null;
        // Cleared first, so a second try with the same mistake brings its field into view again.
        Problem = null;
        Problem = invalid;
        if (invalid is not null)
        {
            return;
        }

        if (changes.Count == 0)
        {
            Status = NoChangesText;
            return;
        }

        IsBusy = true;
        try
        {
            var limit = changes.FirstOrDefault(change => change.Key == Pragmas.LIMIT_SIZE).Value?.AsInt64;

            // Each pragma commits on its own: on a failure, the ones before it are saved.
            var (read, saved, failure, refusal) = await Database.Worker.RunAsync(database =>
            {
                var applied = new List<string>();
                if (limit is { } size && SmallestLimit(database) is var smallest && size < smallest)
                {
                    // The engine's own rule: no smaller than its pages, which an initial size does not count.
                    var refused = $"The size limit, {Sizes.Format(size)}, can't be smaller than the database, "
                        + $"which is {Sizes.Format(smallest)} now. Nothing was saved.";
                    return (DatabasePragmas.Read(database), applied, (Exception?)null, refused);
                }

                Exception? error = null;
                foreach (var (name, value) in changes)
                {
                    try
                    {
                        _setPragma(database, name, value);
                        applied.Add(name);
                    }
                    catch (Exception ex)
                    {
                        error = ex;
                        break;
                    }
                }

                return (DatabasePragmas.Read(database), applied, error, (string?)null);
            });

            if (refusal is not null)
            {
                // Nothing changed: the edits stay to correct.
                Problem = new FormError(refusal, nameof(LimitSizeText));
                return;
            }

            if (failure is null)
            {
                Show(read);
                Status = SavedText;
                return;
            }

            // Only the saved fields show what the file holds; the other edits stay to try again.
            ShowOnly(read, saved);
            Problem = new FormError(saved.Count == 0
                ? $"The changes could not be saved. {failure.Message}"
                : $"Some changes could not be saved. {failure.Message} Saved: {string.Join(", ", saved.Select(Describe))}.");
        }
        catch (Exception ex)
        {
            Problem = new FormError($"The changes could not be saved. {ex.Message}");
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanSave))]
    private void Revert()
    {
        if (Loaded is { } loaded)
        {
            Show(loaded);
        }

        Problem = null;
        Status = null;
    }

    [RelayCommand(CanExecute = nameof(CanCheckpoint))]
    private async Task CheckpointAsync()
    {
        Status = null;
        Problem = null;
        IsBusy = true;
        try
        {
            await Database.Worker.RunAsync(database => database.Checkpoint());
            Status = CheckpointDoneText;
        }
        catch (Exception ex)
        {
            Problem = new FormError(DescribeCheckpointFailure(ex));
        }
        finally
        {
            IsBusy = false;
        }
    }

    partial void OnUserVersionTextChanged(string value) => ClearStatus();

    partial void OnTimeoutTextChanged(string value) => ClearStatus();

    partial void OnLimitSizeTextChanged(string value) => ClearStatus();

    partial void OnUtcDateChanged(bool value) => ClearStatus();

    partial void OnCheckpointTextChanged(string value) => ClearStatus();

    /// <summary>Clears the status on an edit. While busy, the values change because they are read.</summary>
    private void ClearStatus()
    {
        if (!IsBusy)
        {
            Status = null;
        }
    }

    private bool CanSave() => CanEdit;

    private bool CanCheckpoint() => !IsReadOnly && !IsBusy;

    private void Show(DatabasePragmas pragmas) =>
        ShowOnly(pragmas, [Pragmas.USER_VERSION, Pragmas.TIMEOUT, Pragmas.LIMIT_SIZE, Pragmas.UTC_DATE, Pragmas.CHECKPOINT]);

    /// <summary>Takes the values as read, and shows only the named ones in their fields.</summary>
    private void ShowOnly(DatabasePragmas pragmas, IReadOnlyCollection<string> names)
    {
        Loaded = pragmas;
        if (names.Contains(Pragmas.USER_VERSION))
        {
            UserVersionText = Format(pragmas.UserVersion);
        }

        if (names.Contains(Pragmas.TIMEOUT))
        {
            TimeoutText = Format(pragmas.Timeout);
        }

        if (names.Contains(Pragmas.LIMIT_SIZE))
        {
            LimitSizeText = pragmas.LimitSize == long.MaxValue ? string.Empty : Format(pragmas.LimitSize);
        }

        if (names.Contains(Pragmas.UTC_DATE))
        {
            UtcDate = pragmas.UtcDate;
        }

        if (names.Contains(Pragmas.CHECKPOINT))
        {
            CheckpointText = Format(pragmas.Checkpoint);
        }
    }

    /// <summary>The smallest LIMIT_SIZE the engine accepts now: every page the database uses. Runs on the worker.</summary>
    private static long SmallestLimit(LiteDatabase database)
    {
        using var reader = database.Execute("SELECT lastPageID FROM $database");
        var lastPageId = reader.Read() ? reader.Current["lastPageID"].AsInt64 : 0;
        return Math.Max((lastPageId + 1) * PageSize, MinimumLimitSize);
    }

    /// <summary>A pragma as its field is labelled.</summary>
    private static string Describe(string pragma) => pragma switch
    {
        Pragmas.USER_VERSION => "user version",
        Pragmas.TIMEOUT => "timeout",
        Pragmas.LIMIT_SIZE => "size limit",
        Pragmas.UTC_DATE => "UTC dates",
        Pragmas.CHECKPOINT => "checkpoint size",
        _ => pragma,
    };

    private static string Format(long value) => value.ToString(CultureInfo.InvariantCulture);

    private static bool TryParse(string? text, out int value) =>
        int.TryParse(text?.Trim(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out value);

    private static bool TryParse(string? text, out long value) =>
        long.TryParse(text?.Trim(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out value);
}
