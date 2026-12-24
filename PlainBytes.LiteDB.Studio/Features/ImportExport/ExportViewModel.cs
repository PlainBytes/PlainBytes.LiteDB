using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PlainBytes.LiteDB.Studio.Services;

namespace PlainBytes.LiteDB.Studio.Features.ImportExport;

/// <summary>A CSV delimiter as the dialog offers it: its name in words and its character.</summary>
public sealed record DelimiterChoice(string Name, char Value)
{
    public override string ToString() => Name;
}

/// <summary>
/// The export dialog: what to export, the format, the file, the encoding and the format's
/// settings. It exports a collection, or the SQL typed in it through <see cref="ForQuery"/>.
/// Export checks the choices, then runs <see cref="TransferRunner.ExportAsync"/> and stays open,
/// busy, until it ends, then says what it wrote, in words. Errors show in words and the export can
/// run again. Every open database and the files the engine keeps next to them are refused before
/// anything runs. Before writing over a file that exists, it asks, whatever the picker asked, since
/// not every platform's picker asks. It asks again when the file changed since it last wrote it or
/// was told to replace it.
/// </summary>
public sealed partial class ExportViewModel : ObservableObject
{
    public const string ActionText = "Export";
    public const string QueryTitle = "Export query";
    public const string QueryName = "query";
    public const string NoSqlMessage = "Type the SELECT to export.";
    public const string NoFileMessage = "Choose a file to export to.";
    public const string HeaderHintText = "A file without them imports its first row as field names.";
    public const string StillRunningText = "The export is still running.";
    public const string CsvLimitsText = "CSV keeps flat values only: nested values, arrays and missing fields become null, and every value reads back as text.";

    private readonly DatabaseService _database;
    private readonly ExportSource? _source;
    private readonly ITransferFilePicker _picker;
    private readonly Func<ConfirmRequest, Task<bool>> _confirm;

    /// <summary>The file the user agreed to replace, or the export last wrote, as it was then; or null.</summary>
    private FileStamp? _confirmed;

    /// <param name="database">The open database to export from.</param>
    /// <param name="source">What to export.</param>
    /// <param name="sourceName">What is exported, in words, such as the collection name. It names the suggested file.</param>
    /// <param name="picker">Asks where to save the file.</param>
    /// <param name="confirm">Asks whether to replace a file the picker did not confirm, such as <see cref="IImportExportDialogs.ConfirmAsync"/>.</param>
    public ExportViewModel(
        DatabaseService database,
        ExportSource source,
        string sourceName,
        ITransferFilePicker picker,
        Func<ConfirmRequest, Task<bool>> confirm)
        : this(database, source ?? throw new ArgumentNullException(nameof(source)), sourceName, picker, confirm, sql: null)
    {
    }

    private ExportViewModel(
        DatabaseService database,
        ExportSource? source,
        string sourceName,
        ITransferFilePicker picker,
        Func<ConfirmRequest, Task<bool>> confirm,
        string? sql)
    {
        ArgumentNullException.ThrowIfNull(confirm);
        ArgumentNullException.ThrowIfNull(database);
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceName);
        ArgumentNullException.ThrowIfNull(picker);

        _database = database;
        _source = source;
        _picker = picker;
        _confirm = confirm;
        SourceName = sourceName;
        IsQuery = source is null;
        Sql = sql ?? string.Empty;
    }

    /// <summary>
    /// The dialog for exporting the documents of a SELECT, typed in the dialog and starting with
    /// <paramref name="sql"/>. It runs through the engine's <c>$query</c>, with no row limit.
    /// </summary>
    public static ExportViewModel ForQuery(
        DatabaseService database,
        string? sql,
        ITransferFilePicker picker,
        Func<ConfirmRequest, Task<bool>> confirm) =>
        new(database, null, QueryName, picker, confirm, sql ?? string.Empty);

    /// <summary>The window title, such as "Export orders" or "Export query".</summary>
    public string Title => IsQuery ? QueryTitle : $"Export {SourceName}";

    /// <summary>Whether the dialog exports the <see cref="Sql"/> typed in it, not a collection.</summary>
    public bool IsQuery { get; }

    /// <summary>For a query export, the SELECT to export.</summary>
    [ObservableProperty]
    public partial string Sql { get; set; }

    /// <summary>What is exported, such as the collection name.</summary>
    public string SourceName { get; }

    public IReadOnlyList<string> Encodings => TransferOptions.Encodings;

    public static IReadOnlyList<DelimiterChoice> Delimiters { get; } =
    [
        new("Comma", ','),
        new("Semicolon", ';'),
        new("Tab", '\t'),
        new("Vertical bar", '|'),
    ];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsJson), nameof(IsCsv), nameof(FormatHint))]
    public partial TransferFormat Format { get; set; } = TransferFormat.Json;

    /// <summary>The hint under the formats, or null when the format has none.</summary>
    public string? FormatHint => IsCsv ? CsvLimitsText : null;

    public bool IsJson
    {
        get => Format == TransferFormat.Json;
        set
        {
            if (value)
            {
                Format = TransferFormat.Json;
            }
        }
    }

    public bool IsCsv
    {
        get => Format == TransferFormat.Csv;
        set
        {
            if (value)
            {
                Format = TransferFormat.Csv;
            }
        }
    }

    /// <summary>The full path of the file to write, or null until one is chosen.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FileText))]
    public partial string? Filename { get; set; }

    /// <summary>The chosen file's name, without its folder, or "No file chosen". The full path shows on hover.</summary>
    public string FileText => Filename is { } filename ? Path.GetFileName(filename) : "No file chosen";

    [ObservableProperty]
    public partial string Encoding { get; set; } = TransferOptions.DefaultEncoding;

    /// <summary>For JSON, whether to indent the documents.</summary>
    [ObservableProperty]
    public partial bool Pretty { get; set; }

    [ObservableProperty]
    public partial DelimiterChoice Delimiter { get; set; } = Delimiters[0];

    /// <summary>For CSV, whether the first line names the fields.</summary>
    [ObservableProperty]
    public partial bool Header { get; set; } = true;

    /// <summary>True while the picker or the export runs; the dialog stays open until it ends.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanEdit))]
    [NotifyCanExecuteChangedFor(nameof(ExportCommand), nameof(BrowseCommand), nameof(CloseCommand))]
    public partial bool IsBusy { get; private set; }

    public bool CanEdit => !IsBusy;

    /// <summary>What runs, in words, such as "Exporting orders to orders.json…", or null.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasProgressText))]
    public partial string? ProgressText { get; private set; }

    public bool HasProgressText => ProgressText is not null;

    /// <summary>What the last export wrote, in words, or null.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasResultText), nameof(CloseText))]
    public partial string? ResultText { get; private set; }

    public bool HasResultText => ResultText is not null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Error), nameof(SqlError), nameof(FilenameError), nameof(GeneralError))]
    private partial FormError? Problem { get; set; }

    /// <summary>Why the export did not run or did not finish, in words, or null.</summary>
    public string? Error => Problem?.Message;

    public string? SqlError => Problem.At(nameof(Sql));

    public string? FilenameError => Problem.At(nameof(Filename));

    /// <summary>The error when it is about the whole form, or null.</summary>
    public string? GeneralError => Problem.At(null);

    public string CloseText => ResultText is null ? "Cancel" : "Close";

    /// <summary>The number of documents the last export wrote, or null before one finished.</summary>
    public int? Exported { get; private set; }

    /// <summary>Asks the dialog to close.</summary>
    public event EventHandler? CloseRequested;

    /// <summary>"Exported 1,234 documents to orders.json".</summary>
    public static string Describe(int count, string filename) => count switch
    {
        0 => $"Exported no documents to {Path.GetFileName(filename)}. The file is empty.",
        1 => $"Exported 1 document to {Path.GetFileName(filename)}.",
        _ => string.Create(CultureInfo.InvariantCulture, $"Exported {count:N0} documents to {Path.GetFileName(filename)}."),
    };

    /// <summary>The options the choices make.</summary>
    /// <exception cref="ArgumentException">The encoding is not built into .NET.</exception>
    public TransferOptions BuildOptions() => new(Format)
    {
        Encoding = Encoding,
        Pretty = Pretty,
        Delimiter = Delimiter.Value,
        Header = Header,
    };

    /// <summary>Keeps a chosen file's extension in step with the format, when it is the other format's.</summary>
    partial void OnFormatChanged(TransferFormat value)
    {
        if (Filename is not { } filename)
        {
            return;
        }

        var other = value == TransferFormat.Json ? TransferFormat.Csv : TransferFormat.Json;
        if (string.Equals(Path.GetExtension(filename), other.Extension(), StringComparison.OrdinalIgnoreCase))
        {
            Filename = Path.ChangeExtension(filename, value.Extension());
        }
    }

    [RelayCommand(CanExecute = nameof(CanEdit))]
    private async Task BrowseAsync()
    {
        IsBusy = true;
        try
        {
            var suggested = Filename is { } chosen ? Path.GetFileName(chosen) : SuggestedName();
            if (await _picker.PickExportAsync(suggested, Format) is { } picked)
            {
                Filename = picked;
                Problem = null;
            }
        }
        catch (Exception ex)
        {
            Problem = new FormError(ex.Message, nameof(Filename));
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanEdit))]
    private async Task ExportAsync()
    {
        if (Filename is not { } filename)
        {
            Problem = new FormError(NoFileMessage, nameof(Filename));
            return;
        }

        if (IsQuery && string.IsNullOrWhiteSpace(Sql))
        {
            Problem = new FormError(NoSqlMessage, nameof(Sql));
            return;
        }

        TransferOptions options;
        ExportSource source;
        try
        {
            options = BuildOptions();
            source = _source ?? ExportSource.FromQuery(Sql);
        }
        catch (ArgumentException ex)
        {
            Problem = new FormError(Words(ex), nameof(Sql));
            return;
        }

        if (IsDatabaseFile(filename))
        {
            Problem = new FormError(FilePaths.DatabaseFileMessage, nameof(Filename));
            return;
        }

        if (File.Exists(filename) && !IsConfirmed(filename))
        {
            IsBusy = true;
            bool replace;
            try
            {
                replace = await _confirm(new ConfirmRequest(
                    "Replace file",
                    $"{Path.GetFileName(filename)} already exists. Replace it?",
                    "Replace",
                    "Keep the file"));
            }
            catch (Exception ex)
            {
                Problem = new FormError(ex.Message);
                return;
            }
            finally
            {
                IsBusy = false;
            }

            if (!replace)
            {
                return;
            }

            _confirmed = FileStamp.Of(filename);
        }

        Problem = null;
        ResultText = null;
        ProgressText = IsQuery
            ? $"Exporting the query to {Path.GetFileName(filename)}…"
            : $"Exporting {SourceName} to {Path.GetFileName(filename)}…";
        IsBusy = true;
        try
        {
            var count = await new TransferRunner(_database).ExportAsync(source, filename, options);
            Exported = count;
            _confirmed = FileStamp.Of(filename);
            ResultText = Describe(count, filename);
        }
        catch (Exception ex)
        {
            Problem = new FormError($"The export failed. {ex.Message}");
        }
        finally
        {
            ProgressText = null;
            IsBusy = false;
        }
    }

    /// <summary>Says why the dialog stays open when it is asked to close while the export runs.</summary>
    public void RefuseClose()
    {
        if (IsBusy && ProgressText is { } progress && !progress.EndsWith(StillRunningText, StringComparison.Ordinal))
        {
            ProgressText = $"{progress} {StillRunningText}";
        }
    }

    [RelayCommand(CanExecute = nameof(CanEdit))]
    private void Close() => CloseRequested?.Invoke(this, EventArgs.Empty);

    /// <summary>
    /// Whether the file is this or any other open database, or a file the engine keeps next to one. A path that
    /// can't be resolved is left to the export, which says why it fails.
    /// </summary>
    private bool IsDatabaseFile(string filename)
    {
        try
        {
            return FilePaths.IsDatabaseFile(filename, [_database.Options.Filename, .. DatabaseService.OpenFilenames]);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return false;
        }
    }

    /// <summary>Whether the file is the one confirmed or last written, unchanged since.</summary>
    private bool IsConfirmed(string filename) => _confirmed is { } confirmed && confirmed == FileStamp.Of(filename);

    /// <summary>The message without the " (Parameter 'sql')" .NET adds for the argument's name.</summary>
    private static string Words(ArgumentException ex) =>
        ex.ParamName is { } name ? ex.Message.Replace($" (Parameter '{name}')", string.Empty, StringComparison.Ordinal) : ex.Message;

    private string SuggestedName()
    {
        var name = string.Concat(SourceName.Select(c => Path.GetInvalidFileNameChars().Contains(c) || c == '$' ? '_' : c)).Trim('_');
        return (name.Length == 0 ? "export" : name) + Format.Extension();
    }
}

/// <summary>A file as it was at one moment: its path, last write time and length, to tell whether it changed.</summary>
internal sealed record FileStamp(string Path, DateTime LastWriteUtc, long Length)
{
    /// <summary>The file now, or null when it doesn't exist.</summary>
    public static FileStamp? Of(string filename)
    {
        var info = new FileInfo(filename);
        return info.Exists ? new FileStamp(FilePaths.Normalize(filename), info.LastWriteTimeUtc, info.Length) : null;
    }

    public bool Equals(FileStamp? other) =>
        other is not null
        && FilePaths.Comparer.Equals(Path, other.Path)
        && LastWriteUtc == other.LastWriteUtc
        && Length == other.Length;

    public override int GetHashCode() => HashCode.Combine(FilePaths.Comparer.GetHashCode(Path), LastWriteUtc, Length);
}
