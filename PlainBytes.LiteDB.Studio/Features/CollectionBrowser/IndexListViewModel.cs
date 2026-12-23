using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PlainBytes.LiteDB.Studio.Services;

namespace PlainBytes.LiteDB.Studio.Features.CollectionBrowser;

/// <summary>One index of a collection, as <c>$indexes</c> reports it.</summary>
/// <param name="Name">The index name, such as <c>_id</c>.</param>
/// <param name="Expression">The indexed expression, such as <c>$.name</c>.</param>
/// <param name="IsUnique">Whether the index refuses two documents with the same value.</param>
public sealed record IndexItem(string Name, string Expression, bool IsUnique)
{
    /// <summary>The primary key index, which every collection keeps.</summary>
    public bool IsPrimaryKey => Name == "_id";

    /// <summary>"Unique" for a unique index; empty otherwise.</summary>
    public string UniqueText => IsUnique ? "Unique" : "";
}

/// <summary>
/// The indexes of one collection, read from <c>$indexes</c> on the database's worker, with create
/// and drop. Create opens <see cref="CreateIndexViewModel"/> and calls EnsureIndex; drop asks
/// first. The <c>_id</c> index can't be dropped, and on a read-only database neither command runs;
/// <see cref="DropReason"/> says why. A read or write that fails shows <see cref="Error"/>.
/// </summary>
public sealed partial class IndexListViewModel : ObservableObject
{
    /// <summary>Why the <c>_id</c> index has no drop.</summary>
    public const string PrimaryKeyReason = "The _id index can't be dropped. Every collection keeps it.";

    /// <summary>Why create and drop are disabled on a read-only database.</summary>
    public const string ReadOnlyReason = "The database is open read-only, so indexes can't change.";

    private int _version;

    /// <param name="database">The database the collection is in.</param>
    /// <param name="collection">The collection whose indexes to list.</param>
    public IndexListViewModel(DatabaseService database, string collection)
    {
        ArgumentNullException.ThrowIfNull(database);
        ArgumentException.ThrowIfNullOrEmpty(collection);

        Database = database;
        Collection = collection;
    }

    public DatabaseService Database { get; }

    /// <summary>The collection whose indexes are listed.</summary>
    [ObservableProperty]
    public partial string Collection { get; private set; }

    /// <summary>Shows the create dialog and the drop question. Tests set a fake.</summary>
    public IBrowserDialogs Dialogs { get; set; } = WindowBrowserDialogs.Instance;

    /// <summary>Whether the database was opened read-only, so create and drop are disabled.</summary>
    public bool IsDatabaseReadOnly => Database.Options.ReadOnly;

    /// <summary>The indexes, <c>_id</c> first, then by name.</summary>
    public ObservableCollection<IndexItem> Indexes { get; } = [];

    /// <summary>The index chosen in the list, which Drop drops.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DropReason), nameof(HasDropReason))]
    [NotifyCanExecuteChangedFor(nameof(DropCommand))]
    public partial IndexItem? SelectedIndex { get; set; }

    /// <summary>Whether the list has been read at least once.</summary>
    public bool IsLoaded { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsEmpty))]
    public partial bool IsLoading { get; private set; }

    /// <summary>Why the last read or write failed, in words, or null.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError), nameof(ShowsEmpty))]
    public partial string? Error { get; private set; }

    public bool HasError => Error is not null;

    /// <summary>Whether the list was read and has no index, as once the collection is gone.</summary>
    public bool ShowsEmpty => IsLoaded && !IsLoading && !HasError && Indexes.Count == 0;

    /// <summary>Why Drop is disabled for the chosen index, in words, or null.</summary>
    public string? DropReason =>
        IsDatabaseReadOnly ? ReadOnlyReason
        : SelectedIndex is { IsPrimaryKey: true } ? PrimaryKeyReason
        : null;

    public bool HasDropReason => DropReason is not null;

    /// <summary>The caption over the list, such as "3 indexes".</summary>
    [ObservableProperty]
    public partial string Caption { get; private set; } = "";

    /// <summary>The message for an index name the collection already has.</summary>
    public static string TakenMessage(string name, string expression) =>
        $"An index named {name} already exists, on {expression}. Drop it first to change its expression or unique flag.";

    /// <summary>The message for an index on <c>$._id</c>, which the primary key index already covers.</summary>
    public const string IdExpressionMessage = "The _id index already covers $._id. Index another expression.";

    /// <summary>The message for a collection that went away.</summary>
    public static string GoneMessage(string collection) => $"The collection {collection} is no longer in the database.";

    /// <summary>The drop question, naming the index, its expression and the collection.</summary>
    public static string DropMessage(IndexItem index, string collection)
    {
        ArgumentNullException.ThrowIfNull(index);

        return $"Drop the index {index.Name} on {index.Expression} from {collection}? Documents stay; only the index goes.";
    }

    /// <summary>The caption for a number of indexes.</summary>
    public static string CaptionFor(int count) => count == 1 ? "1 index" : string.Create(CultureInfo.InvariantCulture, $"{count:N0} indexes");

    /// <summary>Points the list at the collection's new name after a rename. A read still running reads again.</summary>
    public void Repoint(string collection)
    {
        ArgumentException.ThrowIfNullOrEmpty(collection);

        Collection = collection;
        if (IsLoading)
        {
            _ = LoadAsync();
        }
    }

    /// <summary>Reads the collection's indexes from <c>$indexes</c>. A newer read wins over one still running.</summary>
    [RelayCommand]
    public async Task LoadAsync()
    {
        var version = ++_version;
        var collection = Collection;
        IsLoading = true;
        try
        {
            var indexes = await Database.Worker.RunAsync(db => ReadIndexes(db, collection));
            if (version != _version)
            {
                return;
            }

            var selected = SelectedIndex?.Name;
            Indexes.Clear();
            foreach (var index in indexes)
            {
                Indexes.Add(index);
            }

            SelectedIndex = Indexes.FirstOrDefault(index => index.Name == selected);
            Caption = CaptionFor(Indexes.Count);
            IsLoaded = true;
            Error = null;
        }
        catch (Exception ex)
        {
            if (version == _version)
            {
                Error = $"The indexes of {collection} could not be loaded. {ex.Message}";
            }
        }
        finally
        {
            if (version == _version)
            {
                IsLoading = false;
            }
        }
    }

    /// <summary>The collection's indexes as <c>$indexes</c> reports them. Collection names ignore letter case.</summary>
    public static List<IndexItem> ReadIndexes(LiteDatabase database, string collection)
    {
        ArgumentNullException.ThrowIfNull(database);

        return database.GetCollection("$indexes").FindAll()
            .Where(document => string.Equals(document["collection"].AsString, collection, StringComparison.OrdinalIgnoreCase))
            .Select(document => new IndexItem(document["name"].AsString, document["expression"].AsString, document["unique"].AsBoolean))
            .OrderBy(index => index.IsPrimaryKey ? 0 : 1)
            .ThenBy(index => index.Name, StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>Opens the create dialog, then reads the list again if it created the index.</summary>
    [RelayCommand(CanExecute = nameof(CanCreate))]
    private async Task CreateAsync()
    {
        if (IsDatabaseReadOnly)
        {
            return;
        }

        var dialog = new CreateIndexViewModel(Collection, SaveCreateAsync);
        await Dialogs.CreateIndexAsync(dialog);
        if (dialog.IsSaved)
        {
            await LoadAsync();
            SelectedIndex = Indexes.FirstOrDefault(index => index.Name == dialog.Name);
        }
    }

    /// <summary>Asks first, then drops the chosen index and reads the list again.</summary>
    [RelayCommand(CanExecute = nameof(CanDrop))]
    private async Task DropAsync()
    {
        if (SelectedIndex is not { IsPrimaryKey: false } index || IsDatabaseReadOnly)
        {
            return;
        }

        var collection = Collection;
        if (!await Dialogs.ConfirmAsync(new ConfirmRequest("Drop index", DropMessage(index, collection), "Drop index")))
        {
            return;
        }

        string? error;
        try
        {
            error = await Database.Worker.RunAsync(db =>
                db.GetCollection(collection).DropIndex(index.Name) ? null : $"The index {index.Name} is no longer in {collection}.");
        }
        catch (Exception ex)
        {
            error = $"The index {index.Name} could not be dropped. {ex.Message}";
        }

        // A drop that worked clears an earlier error; a read that fails after it shows its own.
        Error = error;
        await LoadAsync();
        if (error is not null)
        {
            Error = error;
        }
    }

    private bool CanCreate() => !IsDatabaseReadOnly;

    private bool CanDrop() => !IsDatabaseReadOnly && SelectedIndex is { IsPrimaryKey: false };

    /// <summary>
    /// Creates the index on the worker. A name the collection already has is refused with its
    /// expression, as EnsureIndex would keep the old one or throw; an index on <c>$._id</c> is
    /// refused, as EnsureIndex does nothing for it.
    /// </summary>
    private async Task<string?> SaveCreateAsync(string name, BsonExpression expression, bool unique)
    {
        var collection = Collection;
        try
        {
            return await Database.Worker.RunAsync(db =>
            {
                if (!db.CollectionExists(collection))
                {
                    // EnsureIndex would create the collection again.
                    return GoneMessage(collection);
                }

                if (ReadIndexes(db, collection).FirstOrDefault(index => index.Name == name) is { } taken)
                {
                    return TakenMessage(name, taken.Expression);
                }

                return db.GetCollection(collection).EnsureIndex(name, expression, unique) ? null : IdExpressionMessage;
            });
        }
        catch (Exception ex)
        {
            return $"The index {name} could not be created. {ex.Message}";
        }
    }
}
