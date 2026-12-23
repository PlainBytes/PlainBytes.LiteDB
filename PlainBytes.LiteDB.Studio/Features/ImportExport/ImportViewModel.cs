using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PlainBytes.LiteDB.Studio.Controls.DocumentResults;
using PlainBytes.LiteDB.Studio.Services;

namespace PlainBytes.LiteDB.Studio.Features.ImportExport;

/// <summary>
/// The import dialog: the file, its format and settings, and the collection to import into, a new
/// one or an existing one. Preview reads the first documents the import would insert, with the same
/// options. Import checks the choices, then runs <see cref="TransferRunner.ImportAsync"/> and stays
/// open, busy, until it ends, then says what it inserted, in words, and calls back so the sidebar
/// can refresh. Errors show in words and the import can run again. The file is checked off the UI
/// thread before the worker reads it: it must be an existing, non-empty regular file, so a pipe, a
/// device or a share that doesn't answer never blocks the worker.
/// </summary>
public sealed partial class ImportViewModel : ObservableObject
{
    public const string Title = "Import file";
    public const string ActionText = "Import";
    public const string PreviewActionText = "Preview file";
    public const int PreviewLimit = 100;
    public const string NoFileMessage = "Choose a file to import.";
    public const string NoNameMessage = "Name the new collection.";
    public const string DollarNameMessage = "A new collection's name can't start with $.";
    public const string NameCharsMessage = "Start the name with a letter or _, then use only letters, digits, _ and $.";
    public const string NoCollectionMessage = "Choose the collection to import into.";
    public const string ImportRunningText = "The import is still running.";
    public const string PreviewRunningText = "The preview is still loading.";
    public const string FieldNamesHintText = "The first line is then imported as a document. Extra columns are dropped.";

    /// <summary>How long the file check may take before the file counts as not answering.</summary>
    public static readonly TimeSpan FileCheckTimeout = TimeSpan.FromSeconds(10);

    private readonly DatabaseService _database;
    private readonly ITransferFilePicker _picker;
    private readonly Func<Task>? _imported;
    private string? _runningText;

    /// <summary>The new collection name last filled in from a file name, so a name the user typed is kept.</summary>
    private string? _filledName;

    /// <param name="database">The open database to import into.</param>
    /// <param name="picker">Picks the file.</param>
    /// <param name="collection">The collection to import into, such as the node the dialog was opened on, or null for a new one.</param>
    /// <param name="imported">Runs after an import, such as a sidebar refresh. Its errors show in words.</param>
    public ImportViewModel(DatabaseService database, ITransferFilePicker picker, string? collection = null, Func<Task>? imported = null)
    {
        ArgumentNullException.ThrowIfNull(database);
        ArgumentNullException.ThrowIfNull(picker);

        _database = database;
        _picker = picker;
        _imported = imported;
        Preview.EmptyText = "Choose another file to import.";
        if (collection is not null)
        {
            IsExistingCollection = true;
            ExistingCollection = collection;
            Collections = [collection];
        }
    }

    public IReadOnlyList<string> Encodings => TransferOptions.Encodings;

    public static IReadOnlyList<DelimiterChoice> Delimiters => ExportViewModel.Delimiters;

    public static string CsvLimitsText => ExportViewModel.CsvLimitsText;

    /// <summary>The full path of the file to import, or null until one is chosen.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FileText))]
    public partial string? Filename { get; set; }

    /// <summary>The chosen file's name, without its folder, or "No file chosen". The full path shows on hover.</summary>
    public string FileText => Filename is { } filename ? Path.GetFileName(filename) : "No file chosen";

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

    [ObservableProperty]
    public partial string Encoding { get; set; } = TransferOptions.DefaultEncoding;

    [ObservableProperty]
    public partial DelimiterChoice Delimiter { get; set; } = ExportViewModel.Delimiters[0];

    /// <summary>For CSV, whether the first line names the fields. When not, <see cref="FieldNames"/> names them.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasFieldNames))]
    public partial bool FirstLineHasNames { get; set; } = true;

    public bool HasFieldNames => !FirstLineHasNames;

    /// <summary>For CSV without a header line, the field names in column order, separated by commas.</summary>
    [ObservableProperty]
    public partial string FieldNames { get; set; } = string.Empty;

    /// <summary>Whether the documents go into a new collection named <see cref="NewCollectionName"/>.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsExistingCollection))]
    public partial bool IsNewCollection { get; set; } = true;

    /// <summary>Whether the documents go into <see cref="ExistingCollection"/>: the opposite of <see cref="IsNewCollection"/>.</summary>
    public bool IsExistingCollection
    {
        get => !IsNewCollection;
        set => IsNewCollection = !value;
    }

    [ObservableProperty]
    public partial string NewCollectionName { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string? ExistingCollection { get; set; }

    /// <summary>The database's user collections, once read.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<string> Collections { get; private set; } = [];

    /// <summary>The first documents of the file, once previewed.</summary>
    public DocumentResultsViewModel Preview { get; } = new();

    [ObservableProperty]
    public partial bool HasPreview { get; private set; }

    /// <summary>True while the picker, the preview or the import runs; the dialog stays open until it ends.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanEdit))]
    [NotifyCanExecuteChangedFor(nameof(ImportCommand), nameof(PreviewCommand), nameof(BrowseCommand), nameof(CloseCommand))]
    public partial bool IsBusy { get; private set; }

    public bool CanEdit => !IsBusy;

    /// <summary>What runs, in words, such as "Importing orders.json into orders…", or null.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasProgressText))]
    public partial string? ProgressText { get; private set; }

    public bool HasProgressText => ProgressText is not null;

    /// <summary>What the last import inserted, in words, or null.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasResultText), nameof(CloseText))]
    public partial string? ResultText { get; private set; }

    public bool HasResultText => ResultText is not null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Error), nameof(FilenameError), nameof(FieldNamesError), nameof(NewCollectionError), nameof(ExistingCollectionError), nameof(GeneralError))]
    private partial FormError? Problem { get; set; }

    /// <summary>Why the preview or the import did not run or did not finish, in words, or null.</summary>
    public string? Error => Problem?.Message;

    public string? FilenameError => Problem.At(nameof(Filename));

    public string? FieldNamesError => Problem.At(nameof(FieldNames));

    public string? NewCollectionError => Problem.At(nameof(NewCollectionName));

    public string? ExistingCollectionError => Problem.At(nameof(ExistingCollection));

    /// <summary>The error when it is about the whole form, or null.</summary>
    public string? GeneralError => Problem.At(null);

    public string CloseText => ResultText is null ? "Cancel" : "Close";

    /// <summary>The number of documents the last import inserted, or null before one finished.</summary>
    public int? Imported { get; private set; }

    /// <summary>Asks the dialog to close.</summary>
    public event EventHandler? CloseRequested;

    /// <summary>"Imported 1,234 documents into orders."</summary>
    public static string Describe(int count, string collection) => count switch
    {
        0 => $"The file has no documents, so nothing was imported into {collection}.",
        1 => $"Imported 1 document into {collection}.",
        _ => string.Create(CultureInfo.InvariantCulture, $"Imported {count:N0} documents into {collection}."),
    };

    /// <summary>
    /// Why the file can't be imported, in words, or null when it is an existing, non-empty regular
    /// file. It touches the file system, so call it off the UI thread. A pipe or a device reads as
    /// empty, so it is refused before anything opens it.
    /// </summary>
    public static string? CheckFile(string filename)
    {
        ArgumentException.ThrowIfNullOrEmpty(filename);

        var name = Path.GetFileName(filename);
        FileSystemInfo info = new FileInfo(filename);
        if (info.LinkTarget is not null)
        {
            info = info.ResolveLinkTarget(returnFinalTarget: true) ?? info;
        }

        if (!info.Exists || info is not FileInfo file || (file.Attributes & (FileAttributes.Directory | FileAttributes.Device)) != 0)
        {
            return $"{name} doesn't exist or isn't a file.";
        }

        return file.Length == 0 ? $"{name} is empty, or isn't a regular file, such as a pipe or a device." : null;
    }

    /// <summary>Why the new collection name can't be used, in words, or null: the engine's naming rule, no $, and not taken.</summary>
    public string? CheckNewName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return NoNameMessage;
        }

        if (name[0] == '$')
        {
            return DollarNameMessage;
        }

        if (!(char.IsLetter(name[0]) || name[0] == '_') || !name.All(c => char.IsLetterOrDigit(c) || c is '_' or '$'))
        {
            return NameCharsMessage;
        }

        return Collections.FirstOrDefault(existing => string.Equals(existing, name, StringComparison.OrdinalIgnoreCase)) is { } taken
            ? $"A collection named {taken} already exists. Choose it under Existing collection to add to it."
            : null;
    }

    /// <summary>The options the choices make.</summary>
    /// <exception cref="ArgumentException">An encoding that isn't built in, or a field name missing.</exception>
    public TransferOptions BuildOptions() => new(Format)
    {
        Encoding = Encoding,
        Delimiter = Delimiter.Value,
        Fields = Format == TransferFormat.Csv && !FirstLineHasNames
            ? FieldNames.Split(',', StringSplitOptions.TrimEntries)
            : null,
    };

    /// <summary>Reads the user collections, off the UI thread. A failure shows in <see cref="Error"/>.</summary>
    public async Task LoadAsync()
    {
        try
        {
            await ReadCollectionsAsync();
        }
        catch (Exception ex)
        {
            Problem = new FormError($"The collections could not be read. {ex.Message}");
        }
    }

    /// <summary>Says why the dialog stays open when it is asked to close while work runs.</summary>
    public void RefuseClose()
    {
        if (IsBusy && _runningText is { } running && ProgressText is { } progress && !progress.EndsWith(running, StringComparison.Ordinal))
        {
            ProgressText = $"{progress} {running}";
        }
    }

    /// <summary>A new file has no preview yet, takes its format from its extension, and names a new collection.</summary>
    partial void OnFilenameChanged(string? value)
    {
        ClearPreview();
        if (value is null)
        {
            return;
        }

        var extension = Path.GetExtension(value);
        if (string.Equals(extension, TransferFormat.Csv.Extension(), StringComparison.OrdinalIgnoreCase))
        {
            Format = TransferFormat.Csv;
        }
        else if (string.Equals(extension, TransferFormat.Json.Extension(), StringComparison.OrdinalIgnoreCase))
        {
            Format = TransferFormat.Json;
        }

        if (string.IsNullOrEmpty(NewCollectionName) || NewCollectionName == _filledName)
        {
            var name = string.Concat(Path.GetFileNameWithoutExtension(value).Select(c => char.IsLetterOrDigit(c) || c == '_' ? c : '_'));
            _filledName = name.Length > 0 && char.IsDigit(name[0]) ? "_" + name : name;
            NewCollectionName = _filledName;
        }
    }

    // A preview read with other options than the import will use is cleared.
    partial void OnFormatChanged(TransferFormat value) => ClearPreview();

    partial void OnEncodingChanged(string value) => ClearPreview();

    partial void OnDelimiterChanged(DelimiterChoice value) => ClearPreview();

    partial void OnFirstLineHasNamesChanged(bool value) => ClearPreview();

    partial void OnFieldNamesChanged(string value) => ClearPreview();

    private void ClearPreview()
    {
        if (HasPreview || Preview.Count > 0)
        {
            Preview.Clear();
            HasPreview = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanEdit))]
    private async Task BrowseAsync()
    {
        IsBusy = true;
        try
        {
            if (await _picker.PickImportAsync() is { } picked)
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
    private async Task PreviewAsync()
    {
        if (Prepare() is not { } prepared)
        {
            return;
        }

        var (filename, options) = prepared;

        if (Preview.Count == 0)
        {
            // That the file had no documents may no longer be true, and the read may fail.
            ClearPreview();
        }

        Start($"Reading the first {PreviewLimit} documents of {Path.GetFileName(filename)}…", PreviewRunningText);
        try
        {
            if (await CheckFileAsync(filename) is { } refusal)
            {
                Problem = new FormError(refusal, nameof(Filename));
                return;
            }

            // One more than is shown, to tell a file of exactly the limit from a longer one.
            var documents = await new TransferRunner(_database).PreviewAsync(filename, options, PreviewLimit + 1);
            Preview.Show(documents.Take(PreviewLimit).Select(document => (BsonValue)document), caption: PreviewCaption(documents.Count));
            HasPreview = true;
        }
        catch (Exception ex)
        {
            Problem = new FormError($"The file could not be read. {Words(ex)}", nameof(Filename));
        }
        finally
        {
            Stop();
        }
    }

    [RelayCommand(CanExecute = nameof(CanEdit))]
    private async Task ImportAsync()
    {
        if (Prepare() is not { } prepared)
        {
            return;
        }

        var (filename, options) = prepared;

        if (IsExistingCollection && string.IsNullOrEmpty(ExistingCollection))
        {
            Problem = new FormError(NoCollectionMessage, nameof(ExistingCollection));
            return;
        }

        if (IsNewCollection && CheckNewName(NewCollectionName) is { } nameError)
        {
            Problem = new FormError(nameError, nameof(NewCollectionName));
            return;
        }

        var collection = IsNewCollection ? NewCollectionName : ExistingCollection!;
        ResultText = null;
        Start($"Importing {Path.GetFileName(filename)} into {collection}…", ImportRunningText);
        try
        {
            if (await CheckFileAsync(filename) is { } refusal)
            {
                Problem = new FormError(refusal, nameof(Filename));
                return;
            }

            if (IsNewCollection)
            {
                // Another tab may have made it since the list was read.
                await ReadCollectionsAsync();
                if (CheckNewName(collection) is { } taken)
                {
                    Problem = new FormError(taken, nameof(NewCollectionName));
                    return;
                }
            }

            var count = await new TransferRunner(_database).ImportAsync(filename, collection, options);
            Imported = count;
            ResultText = Describe(count, collection);
        }
        catch (Exception ex)
        {
            Problem = new FormError($"The import failed. {Words(ex)}");
            return;
        }
        finally
        {
            Stop();
        }

        await AfterImportAsync();
    }

    [RelayCommand(CanExecute = nameof(CanEdit))]
    private void Close() => CloseRequested?.Invoke(this, EventArgs.Empty);

    private async Task AfterImportAsync()
    {
        try
        {
            if (_imported is not null)
            {
                await _imported();
            }

            await ReadCollectionsAsync();
        }
        catch (Exception ex)
        {
            Problem = new FormError($"The documents were imported, but the collections could not be read again. {ex.Message}");
        }
    }

    /// <summary>The file and options, or null with <see cref="Error"/> saying why not.</summary>
    private (string Filename, TransferOptions Options)? Prepare()
    {
        if (Filename is not { } filename)
        {
            Problem = new FormError(NoFileMessage, nameof(Filename));
            return null;
        }

        try
        {
            var options = BuildOptions();
            Problem = null;
            return (filename, options);
        }
        catch (ArgumentException ex)
        {
            Problem = new FormError(Words(ex), nameof(FieldNames));
            return null;
        }
    }

    private void Start(string progress, string running)
    {
        Problem = null;
        _runningText = running;
        ProgressText = progress;
        IsBusy = true;
    }

    private void Stop()
    {
        ProgressText = null;
        _runningText = null;
        IsBusy = false;
    }

    private async Task ReadCollectionsAsync()
    {
        var selected = ExistingCollection;
        Collections = (await _database.GetCollectionsAsync()).User;
        if (selected is not null)
        {
            ExistingCollection = selected;
        }
    }

    private static async Task<string?> CheckFileAsync(string filename)
    {
        try
        {
            return await Task.Run(() => CheckFile(filename)).WaitAsync(FileCheckTimeout);
        }
        catch (TimeoutException)
        {
            return $"{Path.GetFileName(filename)} didn't answer in time. Copy it to a local folder and import the copy.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return $"{Path.GetFileName(filename)} can't be read. {ex.Message}";
        }
    }

    private static string PreviewCaption(int count) => count switch
    {
        0 => "The file has no documents",
        1 => "1 document in the file",
        > PreviewLimit => string.Create(CultureInfo.InvariantCulture, $"The first {PreviewLimit} documents of the file"),
        _ => string.Create(CultureInfo.InvariantCulture, $"{count} documents in the file"),
    };

    /// <summary>The message without the " (Parameter 'x')" .NET adds for an argument's name.</summary>
    private static string Words(Exception ex) =>
        ex is ArgumentException { ParamName: { } name } ? ex.Message.Replace($" (Parameter '{name}')", string.Empty, StringComparison.Ordinal) : ex.Message;
}
