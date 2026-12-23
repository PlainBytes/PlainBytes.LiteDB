using System.Globalization;
using System.Text.RegularExpressions;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PlainBytes.LiteDB.Studio.Controls.DocumentResults;
using PlainBytes.LiteDB.Studio.Services;
using PlainBytes.LiteDB.Studio.Shell;

namespace PlainBytes.LiteDB.Studio.Features.SystemCollections;

/// <summary>What a system collection takes between its parentheses.</summary>
public enum SystemCollectionParameter
{
    /// <summary>Nothing, such as <c>$cols</c>.</summary>
    None,

    /// <summary>A value it can't run without: <c>$query</c> takes SQL, <c>$file</c> a file name.</summary>
    Required,

    /// <summary>An optional page ID: <c>$dump</c> and <c>$page_list</c> show every page without one.</summary>
    OptionalPageId,
}

/// <summary>
/// A tab that browses one $system collection of a database, read-only, with
/// <c>SELECT $ FROM &lt;name&gt;(parameter) LIMIT n</c>, at most <see cref="Limit"/> rows. <c>$query</c>
/// and <c>$file</c> ask for their parameter before they load; <c>$dump</c> and <c>$page_list</c>
/// take an optional page ID. The tab only reads: a <c>$query</c> must be a single SELECT, so a
/// write can't run from here, also not on a read-only database, where a write breaks the engine
/// until the database opens again.
/// </summary>
public sealed partial class SystemCollectionViewModel : ObservableObject, IDocument, IDatabaseDocument
{
    /// <summary>The most rows a load shows, as in the SQL editor.</summary>
    public const int Limit = 1000;

    public const string NeedsParameterText = "This collection needs a parameter";

    public const string LoadingText = DocumentResultsViewModel.LoadingText;

    public const string EmptyQueryMessage = "Type a SELECT query to run.";

    public const string EmptyFileMessage = "Type the full path of a .json or .csv file to read.";

    public const string FullPathMessage = "Type the full path of the file, from the root folder or the drive, not a path relative to the Studio.";

    public const string FileTypeMessage = "Only .json and .csv files can be read. Type the full path of one.";

    public const string FileMissingMessage = "There is no file at that path. Type the full path of a .json or .csv file.";

    /// <summary>The hint under the $file field.</summary>
    public const string FileHint =
        "Type the full path of a .json or .csv file. A file on a slow network share can make loading wait until it is read.";

    public const string NotRegularFileMessage =
        "That path is not an ordinary file with data in it, such as an empty file, a pipe or a device. Type the full path of a .json or .csv file.";

    public const string PageIdMessage = "The page ID must be a whole number, zero or more. Leave it empty for every page.";

    public const string WriteRefusedMessage =
        "This tab only reads data, so the query must be one SELECT, without INTO or a nested $query. A field named into can be read as $.into. Use the SQL editor to change data.";

    private static readonly Regex SystemName = new(@"^\$[A-Za-z_][A-Za-z0-9_]*$", RegexOptions.CultureInvariant);

    public SystemCollectionViewModel(SidebarNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        if (node.Kind != SidebarNodeKind.SystemCollection || node.Collection is not { } name || !SystemName.IsMatch(name))
        {
            throw new ArgumentException("The node must be a system collection, such as $cols.", nameof(node));
        }

        Database = node.Database;
        Name = name;
        Parameter = ParameterOf(name);
        Results.EmptyText = $"{name} returned nothing.";
    }

    public DatabaseService Database { get; }

    /// <summary>The system collection, such as <c>$dump</c>.</summary>
    public string Name { get; }

    /// <summary>The collection and its database file, such as "$cols · data.db".</summary>
    public string Title => $"{Name} · {Path.GetFileName(Database.Options.Filename)}";

    public SystemCollectionParameter Parameter { get; }

    public bool NeedsParameter => Parameter == SystemCollectionParameter.Required;

    public bool TakesPageId => Parameter == SystemCollectionParameter.OptionalPageId;

    /// <summary>The label of the parameter field, or null when there is none.</summary>
    public string? ParameterLabel => Parameter switch
    {
        SystemCollectionParameter.Required => IsQuery ? "Query" : "File",
        SystemCollectionParameter.OptionalPageId => "Page ID",
        _ => null,
    };

    public string? ParameterPlaceholder => Parameter switch
    {
        SystemCollectionParameter.Required => IsQuery ? "SELECT $ FROM people" : "Path of a .json or .csv file",
        SystemCollectionParameter.OptionalPageId => "Every page",
        _ => null,
    };

    public bool HasParameterField => Parameter != SystemCollectionParameter.None;

    /// <summary>The hint under the parameter field, or null when there is none.</summary>
    public string? ParameterHint => IsFile ? FileHint : null;

    public bool HasParameterHint => ParameterHint is not null;

    /// <summary>The parameter as typed: SQL, a file name or a page ID.</summary>
    [ObservableProperty]
    public partial string ParameterText { get; set; } = string.Empty;

    /// <summary>Asks for the parameter until the first load.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsPrompt))]
    public partial bool HasLoaded { get; private set; }

    /// <summary>Whether "This collection needs a parameter" shows: a required parameter, before it loads and without an error.</summary>
    public bool ShowsPrompt => NeedsParameter && !HasLoaded && !IsBusy && Problem is null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsPrompt))]
    [NotifyCanExecuteChangedFor(nameof(LoadCommand))]
    public partial bool IsBusy { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Error), nameof(ParameterError), nameof(GeneralError), nameof(ShowsPrompt))]
    private partial FormError? Problem { get; set; }

    /// <summary>Why the last load failed or was refused, in words, or null.</summary>
    public string? Error => Problem?.Message;

    public string? ParameterError => Problem.At(nameof(ParameterText));

    /// <summary>The error when it is not about the parameter, or null.</summary>
    public string? GeneralError => Problem.At(null);

    /// <summary>The rows, read-only.</summary>
    public DocumentResultsViewModel Results { get; } = new();

    private bool IsQuery => string.Equals(Name, "$query", StringComparison.OrdinalIgnoreCase);

    private bool IsFile => string.Equals(Name, "$file", StringComparison.OrdinalIgnoreCase);

    /// <summary>What the collection takes between its parentheses.</summary>
    public static SystemCollectionParameter ParameterOf(string name) => name.ToLowerInvariant() switch
    {
        "$query" or "$file" => SystemCollectionParameter.Required,
        "$dump" or "$page_list" => SystemCollectionParameter.OptionalPageId,
        _ => SystemCollectionParameter.None,
    };

    /// <summary>Loads now unless the collection needs a parameter, which the tab asks for first.</summary>
    public Task OpenAsync() => NeedsParameter ? Task.CompletedTask : LoadAsync();

    /// <summary>
    /// The statement the parameter makes, or why the parameter is refused, in words. The
    /// parameter goes in as a JSON value written by the library's serializer, the only form the
    /// engine reads between a system collection's parentheses.
    /// </summary>
    public (string? Sql, string? Error) BuildStatement()
    {
        string? options = null;
        var text = ParameterText.Trim();
        switch (Parameter)
        {
            case SystemCollectionParameter.Required when text.Length == 0:
                return (null, IsQuery ? EmptyQueryMessage : EmptyFileMessage);
            case SystemCollectionParameter.Required when IsQuery && QueryRefusal(text) is { } refusal:
                return (null, refusal);
            case SystemCollectionParameter.Required:
                options = JsonSerializer.Serialize(new BsonValue(text));
                break;
            case SystemCollectionParameter.OptionalPageId when text.Length > 0:
                if (!int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var pageId))
                {
                    return (null, PageIdMessage);
                }

                options = JsonSerializer.Serialize(new BsonValue(pageId));
                break;
        }

        var source = options is null ? Name : $"{Name}({options})";
        return (string.Create(CultureInfo.InvariantCulture, $"SELECT $ FROM {source} LIMIT {Limit + 1}"), null);
    }

    /// <summary>
    /// Why a <c>$query</c> parameter is refused, or null when it only reads, as
    /// <see cref="ReadOnlySql.Check"/> decides: one SELECT, without a nested <c>$query</c> and
    /// without an INTO outside a path such as <c>$.into</c>. Anything unclear is refused.
    /// </summary>
    public static string? QueryRefusal(string sql)
    {
        ArgumentNullException.ThrowIfNull(sql);

        return ReadOnlySql.Check(sql).Refusal == ReadOnlySqlRefusal.None ? null : WriteRefusedMessage;
    }

    /// <summary>
    /// Why <c>$file</c> must not read the path, in words, or null: it must be a full path to an
    /// existing, non-empty regular .json or .csv file. A pipe, a device or an empty file would
    /// block or fail the database's worker. Touches the disk: call it off the UI thread.
    /// The race is accepted: the path can change between this check and the engine's read, as
    /// only the user's own actions on their own files can change it.
    /// </summary>
    public static string? FileRefusal(string path)
    {
        ArgumentNullException.ThrowIfNull(path);

        path = path.Trim();
        if (!Path.IsPathFullyQualified(path))
        {
            return FullPathMessage;
        }

        var extension = Path.GetExtension(path);
        if (!extension.Equals(".json", StringComparison.OrdinalIgnoreCase) && !extension.Equals(".csv", StringComparison.OrdinalIgnoreCase))
        {
            return FileTypeMessage;
        }

        try
        {
            // A link is judged by the file it leads to.
            var file = new FileInfo(path);
            var target = file.LinkTarget is null ? file : File.ResolveLinkTarget(path, returnFinalTarget: true) as FileInfo ?? file;
            target.Refresh();
            if (!target.Exists)
            {
                return FileMissingMessage;
            }

            // Pipes and devices report no length; neither does a file with nothing to read.
            return target.Length > 0 && (target.Attributes & (FileAttributes.Directory | FileAttributes.Device)) == 0
                ? null
                : NotRegularFileMessage;
        }
        catch (FileNotFoundException)
        {
            return FileMissingMessage;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return $"The file can't be read. {ex.Message}";
        }
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private async Task LoadAsync()
    {
        var (sql, refusal) = BuildStatement();
        if (refusal is null && IsFile)
        {
            var path = ParameterText;
            var caption = Results.Caption;
            Results.Caption = LoadingText;
            IsBusy = true;
            try
            {
                refusal = await Task.Run(() => FileRefusal(path));
            }
            finally
            {
                Results.Caption = caption;
                IsBusy = false;
            }
        }

        if (refusal is not null)
        {
            Problem = new FormError(refusal, nameof(ParameterText));
            return;
        }

        Problem = null;
        IsBusy = true;
        Results.Caption = LoadingText;
        try
        {
            var (values, capped) = await Database.Worker.RunAsync(database =>
            {
                using var reader = database.Execute(sql!);
                var read = new List<BsonValue>();
                while (reader.Read())
                {
                    if (read.Count == Limit)
                    {
                        return (read, true);
                    }

                    read.Add(reader.Current ?? BsonValue.Null);
                }

                return (read, false);
            });

            Results.Show(values, caption: capped ? string.Create(CultureInfo.InvariantCulture, $"First {Limit:N0} documents") : null);
            HasLoaded = true;
        }
        catch (Exception ex)
        {
            Results.Clear();
            Problem = new FormError($"{Name} could not be read. {ex.Message}");
        }
        finally
        {
            IsBusy = false;
        }
    }

    private bool IsIdle() => !IsBusy;

    partial void OnIsBusyChanged(bool value) => Results.IsLoading = value;

    partial void OnProblemChanged(FormError? value) => Results.HasError = value is not null;
}
