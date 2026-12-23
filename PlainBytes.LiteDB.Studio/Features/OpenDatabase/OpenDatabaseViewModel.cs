using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PlainBytes.LiteDB.Studio.Services;

namespace PlainBytes.LiteDB.Studio.Features.OpenDatabase;

public enum OpenDatabaseMode
{
    /// <summary>Open a file that exists.</summary>
    OpenExisting,

    /// <summary>Create a new file. Only here can the collation and the initial size be set.</summary>
    CreateNew,
}

public enum SizeUnit
{
    KB,
    MB,
    GB,
}

/// <summary>A file in the recent files list.</summary>
public sealed record RecentFileItem(ConnectionOptions Options)
{
    public string Name => Path.GetFileName(Options.Filename);

    public string Folder => Path.GetDirectoryName(Options.Filename) ?? string.Empty;

    /// <summary>What a screen reader calls the row.</summary>
    public string AccessibleName => $"{Name}, {Folder}";
}

/// <summary>
/// The open and new database dialog: every connection option, checked as it is typed, and the
/// recent files. Open hands the options to the <see cref="IDatabaseOpener"/>; if that fails, the
/// error shows in the dialog and the dialog stays open. On success the file joins the recent files
/// without its password, <see cref="Result"/> holds the options and <see cref="CloseRequested"/> fires.
/// </summary>
public sealed partial class OpenDatabaseViewModel : ObservableObject
{
    /// <summary>The engine's page size: an initial size must be a whole number of pages.</summary>
    private const long PageSize = 8192;

    private static readonly HashSet<string> Inputs =
    [
        nameof(Mode), nameof(Filename), nameof(Password), nameof(ReadOnly), nameof(Connection),
        nameof(CollationCulture), nameof(IgnoreCase), nameof(IgnoreNonSpace), nameof(IgnoreSymbols),
        nameof(IgnoreKanaType), nameof(IgnoreWidth), nameof(StringSort), nameof(Ordinal),
        nameof(Upgrade), nameof(InitialSizeText), nameof(InitialSizeUnit), nameof(AutoRebuild),
    ];

    private readonly IDatabaseOpener _opener;
    private readonly RecentFilesStore _recentFiles;

    public OpenDatabaseViewModel(IDatabaseOpener opener, RecentFilesStore recentFiles, OpenDatabaseMode mode = OpenDatabaseMode.OpenExisting)
    {
        ArgumentNullException.ThrowIfNull(opener);
        ArgumentNullException.ThrowIfNull(recentFiles);

        _opener = opener;
        _recentFiles = recentFiles;
        Mode = mode;
        RecentFiles = new ObservableCollection<RecentFileItem>(recentFiles.Load().Select(options => new RecentFileItem(options)));
    }

    /// <summary>Asks the view to close. <see cref="Result"/> says whether a database opened.</summary>
    public event EventHandler? CloseRequested;

    /// <summary>The options the database opened with, without the password, or null if the dialog was cancelled.</summary>
    public ConnectionOptions? Result { get; private set; }

    /// <summary>Picks files for Browse. The dialog sets it; without one Browse does nothing.</summary>
    public IFilePicker? FilePicker { get; set; }

    public IReadOnlyList<SizeUnit> Units { get; } = Enum.GetValues<SizeUnit>();

    public IReadOnlyList<string> Cultures => Collations.Cultures;

    public ObservableCollection<RecentFileItem> RecentFiles { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsOpenMode), nameof(IsCreateMode), nameof(Title), nameof(ActionText), nameof(CanWrite))]
    public partial OpenDatabaseMode Mode { get; set; }

    [ObservableProperty]
    public partial string Filename { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string? Password { get; set; }

    /// <summary>Opens the file read-only. Applies only when opening an existing file.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanWrite))]
    public partial bool ReadOnly { get; set; }

    [ObservableProperty]
    public partial ConnectionType Connection { get; set; } = ConnectionType.Direct;

    /// <summary>The collation culture of a new file, such as <c>en-US</c>. Empty uses the default.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSetCompareOptions), nameof(CanSetCultureCompareOptions))]
    public partial string CollationCulture { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IgnoreCase { get; set; } = true;

    /// <summary>Ignores accents and other non-spacing marks.</summary>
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

    [ObservableProperty]
    public partial bool Upgrade { get; set; }

    /// <summary>The initial size of a new file in <see cref="InitialSizeUnit"/>. Empty leaves it unset.</summary>
    [ObservableProperty]
    public partial string InitialSizeText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial SizeUnit InitialSizeUnit { get; set; } = SizeUnit.MB;

    [ObservableProperty]
    public partial bool AutoRebuild { get; set; }

    [ObservableProperty]
    public partial RecentFileItem? SelectedRecentFile { get; set; }

    /// <summary>Why the options can't be used, or null.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ErrorMessage), nameof(FilenameError), nameof(PasswordError), nameof(CollationCultureError), nameof(InitialSizeError), nameof(GeneralError))]
    [NotifyCanExecuteChangedFor(nameof(OpenCommand))]
    private partial FormError? Refusal { get; set; }

    /// <summary>Why the last open failed, or null. Cleared when an option changes.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ErrorMessage), nameof(FilenameError), nameof(PasswordError), nameof(CollationCultureError), nameof(InitialSizeError), nameof(GeneralError))]
    private partial FormError? OpenFailure { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(OpenCommand), nameof(CancelCommand), nameof(BrowseCommand))]
    public partial bool IsBusy { get; private set; }

    public bool IsOpenMode => Mode == OpenDatabaseMode.OpenExisting;

    public bool IsCreateMode => Mode == OpenDatabaseMode.CreateNew;

    /// <summary>Upgrade and auto-rebuild write to the file, so they don't apply to a read-only open.</summary>
    public bool CanWrite => !(IsOpenMode && ReadOnly);

    /// <summary>Compare options apply once a culture is chosen.</summary>
    public bool CanSetCompareOptions => !string.IsNullOrWhiteSpace(CollationCulture);

    /// <summary>The culture-aware compare options don't combine with ordinal comparison.</summary>
    public bool CanSetCultureCompareOptions => CanSetCompareOptions && !Ordinal;

    public string Title => IsCreateMode ? "New database" : "Open database";

    public string ActionText => IsCreateMode ? "Create" : "Open";

    /// <summary>The error to show: the failed open, else why the options can't be used.</summary>
    public string? ErrorMessage => Problem?.Message;

    public string? FilenameError => Problem.At(nameof(Filename));

    public string? PasswordError => Problem.At(nameof(Password));

    public string? CollationCultureError => Problem.At(nameof(CollationCulture));

    public string? InitialSizeError => Problem.At(nameof(InitialSizeText));

    /// <summary>The error when it is about the whole form, or null.</summary>
    public string? GeneralError => Problem.At(null);

    private FormError? Problem => OpenFailure ?? Refusal;

    /// <summary>Forgets the password. The dialog calls it when it closes, however it closes.</summary>
    public void ClearSecrets() => Password = null;

    /// <summary>Fills in the options, for example from a recent file. A password is kept only if it is given.</summary>
    public void Apply(ConnectionOptions options, OpenDatabaseMode mode = OpenDatabaseMode.OpenExisting)
    {
        ArgumentNullException.ThrowIfNull(options);

        Mode = mode;
        Filename = options.Filename;
        Password = options.Password;
        ReadOnly = options.ReadOnly;
        Connection = options.Connection;
        Upgrade = options.Upgrade;
        AutoRebuild = options.AutoRebuild;
        ApplyCollation(options.Collation);
        ApplyInitialSize(options.InitialSize);
    }

    /// <summary>
    /// Builds the options from the form. Options that only apply to a new file are left out when
    /// opening an existing one, and read-only is left out when creating one.
    /// </summary>
    /// <returns>The options, or null with the reason. Both are null while no file is chosen.</returns>
    public (ConnectionOptions? Options, FormError? Error) Validate()
    {
        var filename = Filename.Trim();
        if (filename.Length == 0)
        {
            return (null, null);
        }

        string fullPath;
        try
        {
            fullPath = Path.GetFullPath(filename);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return (null, new FormError("The file name is not valid.", nameof(Filename)));
        }

        var password = string.IsNullOrEmpty(Password) ? null : Password;
        var options = new ConnectionOptions(filename)
        {
            Password = password,
            Connection = Connection,
            Upgrade = Upgrade,
            AutoRebuild = AutoRebuild,
        };

        if (IsOpenMode)
        {
            if (!File.Exists(fullPath))
            {
                return (null, new FormError("The file does not exist. Choose another file, or create a new database.", nameof(Filename)));
            }

            return ReadOnly
                ? (options with { ReadOnly = true, Upgrade = false, AutoRebuild = false }, null)
                : (options, null);
        }

        if (File.Exists(fullPath) || Directory.Exists(fullPath))
        {
            return (null, new FormError("This file already exists. Open it instead, or choose another name.", nameof(Filename)));
        }

        if (!Directory.Exists(Path.GetDirectoryName(fullPath)))
        {
            return (null, new FormError("The folder of this file does not exist.", nameof(Filename)));
        }

        var (initialSize, sizeError) = ParseInitialSize();
        if (sizeError is not null)
        {
            return (null, new FormError(sizeError, nameof(InitialSizeText)));
        }

        if (initialSize > 0 && password is not null)
        {
            return (null, new FormError("An initial size cannot be set for an encrypted file. Clear the password or the initial size.", nameof(InitialSizeText)));
        }

        var (collation, collationError) = BuildCollation();
        if (collationError is not null)
        {
            return (null, new FormError(collationError, nameof(CollationCulture)));
        }

        return (options with { Collation = collation, InitialSize = initialSize }, null);
    }

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);

        if (e.PropertyName is { } name && Inputs.Contains(name))
        {
            OpenFailure = null;
            Refusal = Validate().Error;
            OpenCommand.NotifyCanExecuteChanged();
        }
    }

    partial void OnSelectedRecentFileChanged(RecentFileItem? value)
    {
        if (value is not null)
        {
            Apply(value.Options);
        }
    }

    private bool CanOpen() => !IsBusy && Validate().Options is not null;

    [RelayCommand(CanExecute = nameof(CanOpen))]
    private async Task OpenAsync()
    {
        if (Validate().Options is not { } options)
        {
            return;
        }

        IsBusy = true;
        OpenFailure = null;
        try
        {
            await _opener.OpenAsync(options);
        }
        catch (DatabaseOpenException ex)
        {
            OpenFailure = new FormError(ex.Message, InputOf(ex.Error));
            return;
        }
        catch (Exception ex)
        {
            OpenFailure = new FormError($"The database could not be opened. {ex.Message}");
            return;
        }
        finally
        {
            IsBusy = false;
        }

        _recentFiles.Add(options);
        Result = options.WithoutPassword();
        Password = null;
        CloseRequested?.Invoke(this, EventArgs.Empty);
    }

    private bool IsIdle() => !IsBusy;

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private void Cancel()
    {
        Result = null;
        Password = null;
        CloseRequested?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private async Task BrowseAsync()
    {
        if (FilePicker is null)
        {
            return;
        }

        var path = IsCreateMode ? await FilePicker.PickNewAsync() : await FilePicker.PickExistingAsync();
        if (path is not null)
        {
            Filename = path;
        }
    }

    /// <summary>The input a failed open is about, or null for the whole form.</summary>
    private static string? InputOf(DatabaseOpenError error) => error switch
    {
        DatabaseOpenError.PasswordRequired or DatabaseOpenError.WrongPassword or DatabaseOpenError.NotEncrypted => nameof(Password),
        DatabaseOpenError.NotADatabase or DatabaseOpenError.FileNotFound or DatabaseOpenError.FolderNotFound
            or DatabaseOpenError.AccessDenied or DatabaseOpenError.FileInUse or DatabaseOpenError.AlreadyOpen => nameof(Filename),
        _ => null,
    };

    private (long Bytes, string? Error) ParseInitialSize()
    {
        var text = InitialSizeText.Trim();
        if (text.Length == 0)
        {
            return (0, null);
        }

        if (!long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var value))
        {
            return (0, "Enter the initial size as a whole number, such as 64.");
        }

        long bytes;
        try
        {
            bytes = checked(value * UnitSize(InitialSizeUnit));
        }
        catch (OverflowException)
        {
            return (0, "The initial size is too large.");
        }

        return bytes % PageSize == 0
            ? (bytes, null)
            : (0, "The initial size must be a multiple of 8 KB.");
    }

    private (string? Collation, string? Error) BuildCollation()
    {
        var culture = CollationCulture.Trim();
        if (culture.Length == 0)
        {
            return (null, null);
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

    private void ApplyCollation(string? collation)
    {
        IgnoreCase = true;
        IgnoreNonSpace = IgnoreSymbols = IgnoreKanaType = IgnoreWidth = StringSort = Ordinal = false;

        if (string.IsNullOrWhiteSpace(collation))
        {
            CollationCulture = string.Empty;
            return;
        }

        var parts = collation.Split('/', 2);
        if (parts.Length == 1)
        {
            CollationCulture = parts[0];
            IgnoreCase = false;
            return;
        }

        if (!Enum.TryParse<CompareOptions>(parts[1], out var compare))
        {
            // Keeps the text so the form shows it is not valid.
            CollationCulture = collation;
            return;
        }

        CollationCulture = parts[0];
        Ordinal = compare is CompareOptions.Ordinal or CompareOptions.OrdinalIgnoreCase;
        IgnoreCase = compare == CompareOptions.OrdinalIgnoreCase || compare.HasFlag(CompareOptions.IgnoreCase) && !Ordinal;
        if (!Ordinal)
        {
            IgnoreNonSpace = compare.HasFlag(CompareOptions.IgnoreNonSpace);
            IgnoreSymbols = compare.HasFlag(CompareOptions.IgnoreSymbols);
            IgnoreKanaType = compare.HasFlag(CompareOptions.IgnoreKanaType);
            IgnoreWidth = compare.HasFlag(CompareOptions.IgnoreWidth);
            StringSort = compare.HasFlag(CompareOptions.StringSort);
        }
    }

    private void ApplyInitialSize(long bytes)
    {
        if (bytes <= 0)
        {
            InitialSizeText = string.Empty;
            InitialSizeUnit = SizeUnit.MB;
            return;
        }

        var unit = Units.Reverse().FirstOrDefault(unit => bytes % UnitSize(unit) == 0, SizeUnit.KB);
        InitialSizeUnit = unit;
        InitialSizeText = (bytes / UnitSize(unit)).ToString(CultureInfo.InvariantCulture);
    }

    private static long UnitSize(SizeUnit unit) => unit switch
    {
        SizeUnit.KB => 1024L,
        SizeUnit.MB => 1024L * 1024,
        SizeUnit.GB => 1024L * 1024 * 1024,
        _ => throw new ArgumentOutOfRangeException(nameof(unit), unit, null),
    };
}
