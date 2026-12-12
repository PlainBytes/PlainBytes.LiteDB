using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PlainBytes.LiteDB.Studio.Features.OpenDatabase;
using PlainBytes.LiteDB.Studio.Services;

namespace PlainBytes.LiteDB.Studio.Features.DatabaseAdmin;

/// <summary>What the rebuilt file's password is.</summary>
public enum RebuildPasswordChoice
{
    /// <summary>The current password, or none if the file has none.</summary>
    Keep,

    /// <summary>A new password, typed twice.</summary>
    Change,

    /// <summary>No password: the rebuilt file is not encrypted.</summary>
    Remove,
}

/// <summary>
/// The rebuild dialog: the password and collation of the rebuilt file, and whether to add an error
/// report. Rebuild checks the choices, then hands a <see cref="RebuildRequest"/> to the rebuild
/// function and stays open, busy, until it ends. It then shows what happened in words. When the
/// database was closed or reopened, the dialog is done and only closes; when nothing changed, as
/// when a document refused to close, the rebuild can run again.
/// </summary>
public sealed partial class RebuildViewModel : ObservableObject
{
    public const string Title = "Rebuild database";

    public const string ActionText = "Rebuild database";

    public const string LoadingText = "Reading the database…";

    public const string BusyText = "Rebuilding the database. This can take a while for a large file.";

    public const string EmptyPasswordMessage = "Type the new password.";

    public const string PasswordMismatchMessage = "The passwords don't match. Type the same password twice.";

    public const string EmptyCultureMessage = "Choose a culture for the new collation.";

    private readonly DatabaseService _database;
    private readonly Func<RebuildRequest, Task<RebuildResult>> _rebuild;

    /// <param name="database">The open database to rebuild.</param>
    /// <param name="rebuild">
    /// Rebuilds the database with the request, on the UI thread, such as
    /// <see cref="DatabaseRebuilder.RebuildAsync"/>. An exception it throws shows as the reason.
    /// </param>
    public RebuildViewModel(DatabaseService database, Func<RebuildRequest, Task<RebuildResult>> rebuild)
    {
        ArgumentNullException.ThrowIfNull(database);
        ArgumentNullException.ThrowIfNull(rebuild);

        _database = database;
        _rebuild = rebuild;
        Filename = Path.GetFileName(database.Options.Filename);
        HasPassword = !string.IsNullOrEmpty(database.Options.Password);
    }

    /// <summary>The name of the database file, without its folder.</summary>
    public string Filename { get; }

    /// <summary>Whether the file has a password now.</summary>
    public bool HasPassword { get; }

    public string KeepPasswordText => HasPassword ? "Keep the current password" : "Keep it without a password";

    public IReadOnlyList<string> Cultures => Collations.Cultures;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsKeepPassword), nameof(IsChangePassword), nameof(IsRemovePassword))]
    public partial RebuildPasswordChoice PasswordChoice { get; set; } = RebuildPasswordChoice.Keep;

    public bool IsKeepPassword
    {
        get => PasswordChoice == RebuildPasswordChoice.Keep;
        set => Choose(value, RebuildPasswordChoice.Keep);
    }

    public bool IsChangePassword
    {
        get => PasswordChoice == RebuildPasswordChoice.Change;
        set => Choose(value, RebuildPasswordChoice.Change);
    }

    /// <summary>Removing the password applies only to a file that has one.</summary>
    public bool IsRemovePassword
    {
        get => PasswordChoice == RebuildPasswordChoice.Remove;
        set => Choose(value, RebuildPasswordChoice.Remove);
    }

    /// <summary>The new password. Never stored, and cleared once the rebuild ran.</summary>
    [ObservableProperty]
    public partial string? NewPassword { get; set; }

    [ObservableProperty]
    public partial string? ConfirmPassword { get; set; }

    /// <summary>Whether the rebuilt file gets a new collation, from the culture and compare options.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(KeepCollation), nameof(CanSetCompareOptions), nameof(CanSetCultureCompareOptions))]
    public partial bool ChangeCollation { get; set; }

    /// <summary>Whether the rebuilt file keeps the current collation: the opposite of <see cref="ChangeCollation"/>.</summary>
    public bool KeepCollation
    {
        get => !ChangeCollation;
        set => ChangeCollation = !value;
    }

    /// <summary>The collation the file has now, such as <c>en-US/IgnoreCase</c>, once it is read.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(KeepCollationText))]
    public partial string? CurrentCollation { get; private set; }

    public string KeepCollationText => CurrentCollation is { } current ? $"Keep the current collation, {current}" : "Keep the current collation";

    /// <summary>The culture of the new collation, such as <c>en-US</c>.</summary>
    [ObservableProperty]
    public partial string CollationCulture { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IgnoreCase { get; set; } = true;

    [ObservableProperty]
    public partial bool IgnoreNonSpace { get; set; }

    [ObservableProperty]
    public partial bool IgnoreSymbols { get; set; }

    [ObservableProperty]
    public partial bool IgnoreKanaType { get; set; }

    [ObservableProperty]
    public partial bool IgnoreWidth { get; set; }

    [ObservableProperty]
    public partial bool StringSort { get; set; }

    /// <summary>Compares by character code. Only <see cref="IgnoreCase"/> combines with it.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSetCultureCompareOptions))]
    public partial bool Ordinal { get; set; }

    public bool CanSetCompareOptions => ChangeCollation;

    /// <summary>The culture-aware compare options don't combine with ordinal comparison.</summary>
    public bool CanSetCultureCompareOptions => ChangeCollation && !Ordinal;

    /// <summary>Whether the engine writes what it could not read to a <c>_rebuild_errors</c> collection. On by default.</summary>
    [ObservableProperty]
    public partial bool IncludeErrorReport { get; set; } = true;

    /// <summary>The name the engine will give the copy of the current file, once it is read.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BackupText), nameof(HasBackupText))]
    public partial string? BackupFilename { get; private set; }

    /// <summary>Tells where the current file is kept, in words, or null until it is known.</summary>
    public string? BackupText => BackupFilename is { } backup
        ? IsDone
            ? $"The old file is kept as {Path.GetFileName(backup)}, next to the database."
            : $"The current file is kept as {Path.GetFileName(backup)}, next to the database."
        : null;

    public bool HasBackupText => BackupText is not null;

    /// <summary>True while the dialog reads the database.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RebuildCommand))]
    public partial bool IsLoading { get; private set; }

    /// <summary>True while the rebuild runs; the dialog stays open until it ends.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanEdit))]
    [NotifyCanExecuteChangedFor(nameof(RebuildCommand), nameof(CloseCommand))]
    public partial bool IsBusy { get; private set; }

    /// <summary>True once the rebuild closed or reopened the database: the dialog only closes from then on.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanEdit), nameof(CloseText), nameof(BackupText))]
    [NotifyCanExecuteChangedFor(nameof(RebuildCommand))]
    public partial bool IsDone { get; private set; }

    /// <summary>Whether the choices can change: not while the rebuild runs or after it.</summary>
    public bool CanEdit => !IsBusy && !IsDone;

    public string CloseText => IsDone ? "Close" : "Cancel";

    /// <summary>Why the rebuild did not run or did not finish, in words, or null.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? Error { get; private set; }

    public bool HasError => Error is not null;

    /// <summary>What the rebuild did when it worked, in words, or null.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasResultText))]
    public partial string? ResultText { get; private set; }

    public bool HasResultText => ResultText is not null;

    /// <summary>
    /// What a rebuild that only partly worked did, in words, or null: the file was rebuilt but
    /// opened with its old settings. Neither a success nor a failure, so it shows in plain ink.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNotice))]
    public partial string? Notice { get; private set; }

    public bool HasNotice => Notice is not null;

    /// <summary>The last rebuild's result, or null before one ran.</summary>
    public RebuildResult? Result { get; private set; }

    /// <summary>Asks the dialog to close.</summary>
    public event EventHandler? CloseRequested;

    /// <summary>
    /// Reads the current collation and the backup name, off the UI thread. A failure shows in
    /// <see cref="Error"/>, and the rebuild can still run.
    /// </summary>
    public async Task LoadAsync()
    {
        IsLoading = true;
        try
        {
            var filename = _database.Options.Filename;
            BackupFilename = (await Task.Run(() => RebuildFiles.Predict(filename))).Backup;
            CurrentCollation = await _database.Worker.RunAsync(db => db.Pragma("COLLATION").AsString);
        }
        catch (Exception ex)
        {
            Error = $"The database could not be read. {ex.Message}";
        }
        finally
        {
            IsLoading = false;
        }
    }

    /// <summary>Why the choices can't be rebuilt with, in words, or null when they can.</summary>
    public string? Check() => CheckPassword() ?? BuildCollation().Error;

    /// <summary>The request the choices make. Call it only when <see cref="Check"/> returns null.</summary>
    public RebuildRequest BuildRequest() => new()
    {
        KeepPassword = PasswordChoice == RebuildPasswordChoice.Keep,
        NewPassword = PasswordChoice == RebuildPasswordChoice.Change ? NewPassword : null,
        Collation = BuildCollation().Collation,
        IncludeErrorReport = IncludeErrorReport,
    };

    /// <summary>Words for a result, such as what the rebuild saved and where the old file is.</summary>
    public static string Describe(RebuildResult result)
    {
        ArgumentNullException.ThrowIfNull(result);

        if (result.Outcome != RebuildOutcome.Rebuilt)
        {
            return result.Message ?? DatabaseRebuilder.FailedMessage;
        }

        var size = result.SavedBytes switch
        {
            > 0 and var saved => $" It is {FormatSize(saved)} smaller.",
            < 0 and var grown => $" It is {FormatSize(-grown)} larger.",
            _ => string.Empty,
        };
        return $"The database was rebuilt.{size}";
    }

    [RelayCommand(CanExecute = nameof(CanRebuild))]
    private async Task RebuildAsync()
    {
        if (Check() is { } refusal)
        {
            Error = refusal;
            return;
        }

        var request = BuildRequest();
        Error = null;
        ResultText = null;
        Notice = null;
        RebuildResult? result = null;
        IsBusy = true;
        try
        {
            result = await _rebuild(request);
        }
        catch (Exception ex)
        {
            Error = $"{DatabaseRebuilder.FailedMessage} {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }

        if (result is null)
        {
            return;
        }

        Result = result;
        if (result.Outcome is RebuildOutcome.RefusedByCloseGuard or RebuildOutcome.ReadOnlyRefused)
        {
            // Nothing changed and the database stays open: it can be tried again.
            Error = Describe(result);
            return;
        }

        // The database closed, and opened again if it could: this dialog's database is gone.
        NewPassword = null;
        ConfirmPassword = null;
        BackupFilename = result.BackupFilename;
        IsDone = true;
        if (result.Outcome == RebuildOutcome.Rebuilt)
        {
            ResultText = Describe(result);
        }
        else if (result.Outcome == RebuildOutcome.RebuiltReopenedWithOldOptions)
        {
            Notice = Describe(result);
        }
        else
        {
            Error = Describe(result);
        }
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private void Close() => CloseRequested?.Invoke(this, EventArgs.Empty);

    /// <summary>A size in bytes in words, such as "512 B" or "12.4 MB", in units of 1,024.</summary>
    private static string FormatSize(long bytes)
    {
        string[] units = ["KB", "MB", "GB", "TB", "PB"];
        if (bytes < 1024)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{bytes} B");
        }

        // The unit is chosen after rounding, so 1,048,575 bytes shows as 1.0 MB, not 1024.0 KB.
        var size = bytes / 1024.0;
        var unit = 0;
        while (Math.Round(size, 1, MidpointRounding.AwayFromZero) >= 1024 && unit < units.Length - 1)
        {
            size /= 1024;
            unit++;
        }

        var rounded = Math.Round(size, 1, MidpointRounding.AwayFromZero);
        return string.Create(CultureInfo.InvariantCulture, $"{rounded:0.0} {units[unit]}");
    }

    private bool CanRebuild() => !IsBusy && !IsDone && !IsLoading;

    private bool IsIdle() => !IsBusy;

    private void Choose(bool chosen, RebuildPasswordChoice choice)
    {
        if (chosen)
        {
            PasswordChoice = choice;
        }
    }

    private string? CheckPassword()
    {
        switch (PasswordChoice)
        {
            case RebuildPasswordChoice.Change when string.IsNullOrEmpty(NewPassword):
                return EmptyPasswordMessage;
            case RebuildPasswordChoice.Change when !string.Equals(NewPassword, ConfirmPassword, StringComparison.Ordinal):
                return PasswordMismatchMessage;
            default:
                return null;
        }
    }

    private (string? Collation, string? Error) BuildCollation()
    {
        if (!ChangeCollation)
        {
            return (null, null);
        }

        var culture = CollationCulture.Trim();
        if (culture.Length == 0)
        {
            return (null, EmptyCultureMessage);
        }

        if (!Collations.IsKnownCulture(culture))
        {
            return (null, $"'{culture}' is not a culture LiteDB knows. Choose one from the list.");
        }

        CompareOptions compare;
        if (Ordinal)
        {
            compare = IgnoreCase ? CompareOptions.OrdinalIgnoreCase : CompareOptions.Ordinal;
        }
        else
        {
            compare = CompareOptions.None;
            compare |= IgnoreCase ? CompareOptions.IgnoreCase : 0;
            compare |= IgnoreNonSpace ? CompareOptions.IgnoreNonSpace : 0;
            compare |= IgnoreSymbols ? CompareOptions.IgnoreSymbols : 0;
            compare |= IgnoreKanaType ? CompareOptions.IgnoreKanaType : 0;
            compare |= IgnoreWidth ? CompareOptions.IgnoreWidth : 0;
            compare |= StringSort ? CompareOptions.StringSort : 0;
        }

        return ($"{culture}/{compare}", null);
    }
}
