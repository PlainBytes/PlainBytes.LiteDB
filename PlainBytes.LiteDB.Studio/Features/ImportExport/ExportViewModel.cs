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
/// The export dialog: the format, the file, the encoding and the format's settings. Export checks
/// the choices, then runs <see cref="TransferRunner.ExportAsync"/> and stays open, busy, until it
/// ends, then says what it wrote, in words. Errors show in words and the export can run again.
/// The picker confirms replacing the file it returns; a file it did not return, such as one whose
/// extension changed with the format, is confirmed before the export when it exists.
/// </summary>
public sealed partial class ExportViewModel : ObservableObject
{
    public const string ActionText = "Export";
    public const string NoFileMessage = "Choose a file to export to.";
    public const string HeaderHintText = "A file without them imports its first row as field names.";
    public const string StillRunningText = "The export is still running.";
    public const string CsvLimitsText = "CSV keeps flat values only: nested values, arrays and missing fields become null, and every value reads back as text.";

    private readonly DatabaseService _database;
    private readonly ExportSource _source;
    private readonly ITransferFilePicker _picker;
    private readonly Func<ConfirmRequest, Task<bool>> _confirm;

    /// <summary>The file the user agreed to replace, through the picker or a question, or null.</summary>
    private string? _confirmed;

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
    {
        ArgumentNullException.ThrowIfNull(confirm);
        ArgumentNullException.ThrowIfNull(database);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceName);
        ArgumentNullException.ThrowIfNull(picker);

        _database = database;
        _source = source;
        _picker = picker;
        _confirm = confirm;
        SourceName = sourceName;
    }

    /// <summary>The window title, such as "Export orders".</summary>
    public string Title => $"Export {SourceName}";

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
    [NotifyPropertyChangedFor(nameof(IsJson), nameof(IsCsv))]
    public partial TransferFormat Format { get; set; } = TransferFormat.Json;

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

    public string FileText => Filename ?? "No file chosen";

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

    /// <summary>Why the export did not run or did not finish, in words, or null.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? Error { get; private set; }

    public bool HasError => Error is not null;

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
                _confirmed = picked;
                Error = null;
            }
        }
        catch (Exception ex)
        {
            Error = ex.Message;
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
            Error = NoFileMessage;
            return;
        }

        TransferOptions options;
        try
        {
            options = BuildOptions();
        }
        catch (ArgumentException ex)
        {
            Error = ex.Message;
            return;
        }

        if (!IsConfirmed(filename) && File.Exists(filename))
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
            finally
            {
                IsBusy = false;
            }

            if (!replace)
            {
                return;
            }

            _confirmed = filename;
        }

        Error = null;
        ResultText = null;
        ProgressText = $"Exporting {SourceName} to {Path.GetFileName(filename)}…";
        IsBusy = true;
        try
        {
            var count = await new TransferRunner(_database).ExportAsync(_source, filename, options);
            Exported = count;
            _confirmed = filename;
            ResultText = Describe(count, filename);
        }
        catch (Exception ex)
        {
            Error = $"The export failed. {ex.Message}";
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

    private bool IsConfirmed(string filename) =>
        _confirmed is { } confirmed && FilePaths.Comparer.Equals(FilePaths.Normalize(confirmed), FilePaths.Normalize(filename));

    private string SuggestedName()
    {
        var name = string.Concat(SourceName.Select(c => Path.GetInvalidFileNameChars().Contains(c) || c == '$' ? '_' : c)).Trim('_');
        return (name.Length == 0 ? "export" : name) + Format.Extension();
    }
}
