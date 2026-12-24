using System.ComponentModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PlainBytes.LiteDB.Studio.Controls.DocumentResults;
using PlainBytes.LiteDB.Studio.Services;
using PlainBytes.LiteDB.Studio.Shell;

namespace PlainBytes.LiteDB.Studio.Features.CollectionBrowser;

/// <summary>
/// A tab that pages through a collection's documents with a filter, a sort and a page size. The
/// pager sits in the results' toolbar: <see cref="DocumentResultsViewModel.ToolbarContent"/> is
/// this view model, which <see cref="CollectionBrowserView"/> draws as the pager. Every read runs
/// on the database's worker. A read that fails shows <see cref="Error"/> and keeps the page shown.
/// Insert, edit and delete write one change at a time on the worker and show it in the page in
/// place, with the count in the caption; on a read-only database they are disabled. It closes with
/// its database, and <see cref="Repoint"/> follows its collection when it is renamed. A
/// Documents/Indexes switch shows the collection's <see cref="Indexes"/> instead of its documents.
/// </summary>
public sealed partial class CollectionBrowserViewModel : ObservableObject, IDocument, IDatabaseDocument
{
    private BrowserQuery? _applied;
    private BrowserQuery? _requested;
    private bool _requestedNewResult;
    private bool _restoringPageSize;
    private int _version;

    /// <param name="node">A collection node.</param>
    public CollectionBrowserViewModel(SidebarNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        if (node.Kind != SidebarNodeKind.Collection || string.IsNullOrEmpty(node.Collection))
        {
            throw new ArgumentException("A browser shows a collection.", nameof(node));
        }

        Node = node;
        Collection = node.Collection;
        Indexes = new IndexListViewModel(node.Database, node.Collection);
        Results.ToolbarContent = this;
        Results.IsReadOnly = IsDatabaseReadOnly;
        Results.EditRequested += OnEditRequested;
        Results.PropertyChanged += OnResultsPropertyChanged;
    }

    /// <summary>The message for an edit that changes the <c>_id</c>.</summary>
    public const string IdChangedMessage =
        "The _id can't change in an edit. To give a document a new _id, insert a copy, then delete the original.";

    /// <summary>The message for an edit that writes the <c>_id</c> with another type, such as 1.0 for 1.</summary>
    public static string IdTypeChangedMessage(BsonType from, BsonType to) =>
        $"The _id's type changed from {from} to {to}. The _id can't change in an edit, not even its type. Write it as it was.";

    /// <summary>The sidebar node the browser shows.</summary>
    [ObservableProperty]
    public partial SidebarNode Node { get; private set; }

    public DatabaseService Database => Node.Database;

    /// <summary>The collection the browser shows.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Title))]
    public partial string Collection { get; private set; }

    public string Title => Collection;

    public DocumentResultsViewModel Results { get; } = new();

    /// <summary>The collection's indexes, shown by the Indexes switch.</summary>
    public IndexListViewModel Indexes { get; }

    /// <summary>Shows the JSON editor, the create index dialog and the confirm dialog. Tests set a fake.</summary>
    public IBrowserDialogs Dialogs
    {
        get => Indexes.Dialogs;
        set => Indexes.Dialogs = value;
    }

    /// <summary>Whether the tab shows the indexes. Showing them reads them again.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDocumentsShown))]
    public partial bool IsIndexesShown { get; set; }

    /// <summary>Whether the tab shows the documents.</summary>
    public bool IsDocumentsShown => !IsIndexesShown;

    /// <summary>Whether the database was opened read-only, so insert, edit and delete are disabled.</summary>
    public bool IsDatabaseReadOnly => Database.Options.ReadOnly;

    /// <summary>The page sizes to choose from.</summary>
    public static IReadOnlyList<int> PageSizes => BrowserQuery.PageSizes;

    /// <summary>The filter as typed. <see cref="ApplyCommand"/> applies it.</summary>
    [ObservableProperty]
    public partial string? FilterText { get; set; }

    /// <summary>The sort expression as typed. <see cref="ApplyCommand"/> applies it.</summary>
    [ObservableProperty]
    public partial string? SortText { get; set; }

    /// <summary>Whether the sort runs from the highest value down. Changing it applies the query.</summary>
    [ObservableProperty]
    public partial bool IsDescending { get; set; }

    /// <summary>How many documents a page holds. Changing it reloads at the page that holds the first document shown.</summary>
    [ObservableProperty]
    public partial int PageSize { get; set; } = BrowserQuery.DefaultPageSize;

    /// <summary>The page shown, or null before the first page loads.</summary>
    [ObservableProperty]
    public partial BrowserPage? CurrentPage { get; private set; }

    [ObservableProperty]
    public partial bool IsLoading { get; private set; }

    /// <summary>Why the last read failed, in words, or null.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? Error { get; private set; }

    public bool HasError => Error is not null;

    /// <summary>The caption for a page, such as "Documents 101–200 of 1,234".</summary>
    public static string CaptionFor(BrowserPage page)
    {
        ArgumentNullException.ThrowIfNull(page);

        return page.Documents.Count == 0
            ? "No documents"
            : string.Create(CultureInfo.InvariantCulture,
                $"Documents {page.Offset + 1:N0}–{page.Offset + page.Documents.Count:N0} of {page.Total:N0}");
    }

    /// <summary>What to do when a query finds no documents.</summary>
    private string EmptyTextFor(BrowserQuery query) =>
        !string.IsNullOrWhiteSpace(query.Filter) ? "Nothing matches the filter. Change it or clear it."
        : IsDatabaseReadOnly ? "The database is open read-only, so none can be added."
        : "Insert a document to start the collection.";

    /// <summary>
    /// Points the browser and its index list at the collection's new name after a rename, and
    /// retitles its tab. A read still running reads again from the new name.
    /// </summary>
    public void Repoint(string collection)
    {
        ArgumentException.ThrowIfNullOrEmpty(collection);

        Node = Node with { Collection = collection };
        Collection = collection;
        _applied = _applied is null ? null : _applied with { Collection = collection };
        _requested = _requested is null ? null : _requested with { Collection = collection };
        Indexes.Repoint(collection);
        if (IsLoading)
        {
            _ = RunAsync(Current(), newResult: false);
        }
    }

    /// <summary>Loads the first page with the filter and sort as typed.</summary>
    public Task LoadAsync() => ApplyAsync();

    /// <summary>Applies the filter, sort and order as typed and shows the first page.</summary>
    [RelayCommand]
    private Task ApplyAsync() =>
        RunAsync(new BrowserQuery(Collection, FilterText, SortText, IsDescending, PageSize), newResult: true);

    [RelayCommand(CanExecute = nameof(CanGoPrevious))]
    private Task PreviousAsync() => Move(-1);

    [RelayCommand(CanExecute = nameof(CanGoNext))]
    private Task NextAsync() => Move(1);

    /// <summary>Reads the page shown again.</summary>
    [RelayCommand]
    private Task RefreshAsync() => RunAsync(Current(), newResult: false);

    private bool CanGoPrevious() => !IsLoading && CurrentPage is { HasPrevious: true };

    private bool CanGoNext() => !IsLoading && CurrentPage is { HasNext: true };

    private Task Move(int pages)
    {
        var current = Current();
        return RunAsync(current with { PageIndex = Math.Max(0, current.PageIndex + pages) }, newResult: false);
    }

    /// <summary>
    /// The query last asked for, even while it still loads; after it fails, the query of the page
    /// shown; before any, the first page of the whole collection.
    /// </summary>
    private BrowserQuery Current() => _requested ?? _applied ?? new BrowserQuery(Collection, PageSize: PageSize);

    partial void OnIsDescendingChanged(bool value) => _ = ApplyAsync();

    partial void OnIsIndexesShownChanged(bool value)
    {
        if (value)
        {
            _ = Indexes.LoadAsync();
        }
    }

    partial void OnPageSizeChanged(int value)
    {
        if (_restoringPageSize || (_requested ?? _applied) is not { } current || value <= 0)
        {
            return;
        }

        var offset = current.PageIndex * current.PageSize;
        _ = RunAsync(current with { PageSize = value, PageIndex = offset / value }, newResult: false);
    }

    /// <summary>Sets the page size back to the size of the page shown, without reading again.</summary>
    private void RestorePageSize()
    {
        if (_applied is null)
        {
            return;
        }

        _restoringPageSize = true;
        try
        {
            PageSize = _applied.PageSize;
        }
        finally
        {
            _restoringPageSize = false;
        }
    }

    partial void OnIsLoadingChanged(bool value)
    {
        Results.IsLoading = value;
        RaiseCanMove();
    }

    partial void OnErrorChanged(string? value) => Results.HasError = value is not null;

    partial void OnCurrentPageChanged(BrowserPage? value) => RaiseCanMove();

    private void RaiseCanMove()
    {
        PreviousCommand.NotifyCanExecuteChanged();
        NextCommand.NotifyCanExecuteChanged();
    }

    /// <summary>
    /// Runs the query on the worker and shows its page. A newer read wins over one still running,
    /// so a read built while another loads starts from that one's query.
    /// </summary>
    /// <param name="newResult">Whether the filter or sort changed, so the columns start again.</param>
    private async Task RunAsync(BrowserQuery query, bool newResult)
    {
        var version = ++_version;
        // A new result that a newer read replaces before it shows still starts the columns again.
        newResult |= _requestedNewResult;
        _requested = query;
        _requestedNewResult = newResult;
        IsLoading = true;
        try
        {
            var page = await Database.Worker.RunAsync(query.Run);
            if (version != _version)
            {
                return;
            }

            // Pages of one result keep their columns; keys a page adds follow them.
            var columns = newResult || Results.IsScalar || Results.Columns.Count == 0 ? null : Results.Columns;
            Results.EmptyText = EmptyTextFor(query);
            Results.Show(page.Documents.Select(document => (BsonValue)document), columns, CaptionFor(page));
            _applied = query with { PageIndex = page.PageIndex };
            _requested = _applied;
            _requestedNewResult = false;
            CurrentPage = page;
            Error = null;
        }
        catch (Exception ex)
        {
            if (version == _version)
            {
                // Later reads start from the page shown, and the page size shows its size.
                _requested = _applied;
                _requestedNewResult = false;
                RestorePageSize();
                Error = $"The documents of {Collection} could not be loaded. {ex.Message}";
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

    /// <summary>Opens the JSON editor for a new document. Without an <c>_id</c>, it gets an ObjectId.</summary>
    [RelayCommand(CanExecute = nameof(CanInsert))]
    private Task InsertAsync()
    {
        var editor = new JsonEditorViewModel(
            $"Insert document into {Collection}",
            "Insert document",
            "{\n  \n}",
            SaveInsertAsync,
            "Leave out the _id to give the document a new ObjectId.");
        return Dialogs.EditJsonAsync(editor);
    }

    /// <summary>Opens the JSON editor for the selected document.</summary>
    [RelayCommand(CanExecute = nameof(CanEdit))]
    private Task EditAsync() => Results.SelectedValues is [{ IsDocument: true } value] ? EditDocumentAsync(value.AsDocument) : Task.CompletedTask;

    /// <summary>Asks first, then deletes the selected documents.</summary>
    [RelayCommand(CanExecute = nameof(CanDelete))]
    private async Task DeleteAsync()
    {
        var selected = Results.SelectedValues.Where(value => value.IsDocument && value.AsDocument.ContainsKey("_id")).ToList();
        if (selected.Count == 0)
        {
            return;
        }

        var request = selected.Count == 1
            ? new ConfirmRequest("Delete document", $"Delete this document from {Collection}? This can't be undone.", "Delete document")
            : new ConfirmRequest(
                "Delete documents",
                string.Create(CultureInfo.InvariantCulture, $"Delete {selected.Count:N0} documents from {Collection}? This can't be undone."),
                "Delete documents");
        if (!await Dialogs.ConfirmAsync(request))
        {
            return;
        }

        var ids = selected.Select(value => value.AsDocument["_id"]).ToList();
        int deleted;
        try
        {
            deleted = await Database.Worker.RunAsync(database => database.GetCollection(Collection).DeleteMany(Query.In("_id", ids)));
        }
        catch (Exception ex)
        {
            Error = $"The documents could not be deleted. {ex.Message}";
            return;
        }

        Error = null;
        var indexes = selected.Select(IndexOf).ToList();
        if (indexes.Contains(-1))
        {
            // A read replaced the page while the question was open: read it again to show the delete.
            await RunAsync(Current(), newResult: false);
            return;
        }

        // Remove from the last row up, so the rows still to remove keep their indexes.
        foreach (var index in indexes.OrderDescending())
        {
            Results.Remove(index);
        }

        ShowCount(-deleted);
        if (Results.Count == 0 && CurrentPage is { PageIndex: > 0 })
        {
            // The page is empty now: show the one before it.
            await Move(-1);
        }
        else if (Results.Count == 0 && CurrentPage is { Total: > 0 })
        {
            // The first page is empty now, but later ones aren't: show what follows.
            await RunAsync(Current(), newResult: false);
        }
    }

    private bool CanInsert() => !IsDatabaseReadOnly;

    private bool CanEdit() => !IsDatabaseReadOnly && Results.SelectedValues is [{ IsDocument: true }];

    private bool CanDelete() => !IsDatabaseReadOnly && Results.SelectedValues.Count > 0;

    private void OnEditRequested(object? sender, DocumentEditRequestedEventArgs e)
    {
        if (!IsDatabaseReadOnly && e.Row.Value.IsDocument)
        {
            _ = EditRequestedAsync(e.Row.Value.AsDocument);
        }
    }

    /// <summary>Edits the document an edit request asked for, showing what fails in <see cref="Error"/>.</summary>
    private async Task EditRequestedAsync(BsonDocument document)
    {
        try
        {
            await EditDocumentAsync(document);
        }
        catch (Exception ex)
        {
            Error = $"The document could not be edited. {ex.Message}";
        }
    }

    private void OnResultsPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(DocumentResultsViewModel.SelectedValues))
        {
            EditCommand.NotifyCanExecuteChanged();
            DeleteCommand.NotifyCanExecuteChanged();
        }
    }

    private Task EditDocumentAsync(BsonDocument original)
    {
        var editor = new JsonEditorViewModel(
            $"Edit document in {Collection}",
            "Save document",
            DocumentJson.Format(original),
            document => SaveEditAsync(original, document),
            "The _id can't change here. To give a document a new _id, insert a copy, then delete the original.");
        return Dialogs.EditJsonAsync(editor);
    }

    private async Task<string?> SaveInsertAsync(BsonDocument document)
    {
        var id = await Database.Worker.RunAsync(database => database.GetCollection(Collection).Insert(document));

        // Show the _id first, as the grid's columns do.
        var shown = new BsonDocument { ["_id"] = id };
        foreach (var (key, value) in document)
        {
            if (key != "_id")
            {
                shown[key] = value;
            }
        }

        Error = null;
        Results.Insert(Results.Count, shown);
        Results.Select([Results.Count - 1]);
        ShowCount(1);
        return null;
    }

    private async Task<string?> SaveEditAsync(BsonDocument original, BsonDocument document)
    {
        var id = original["_id"];
        if (!document.TryGetValue("_id", out var edited) || edited != id)
        {
            return IdChangedMessage;
        }

        if (edited.Type != id.Type)
        {
            return IdTypeChangedMessage(id.Type, edited.Type);
        }

        if (!await Database.Worker.RunAsync(database => database.GetCollection(Collection).Update(document)))
        {
            return "The document is no longer in the collection. Choose Refresh to see the documents as they are now.";
        }

        Error = null;
        if (IndexOf(original) is var index and >= 0)
        {
            Results.Replace(index, document);
        }
        else
        {
            // The page changed while the editor was open: read it again to show the edit.
            await RefreshCommand.ExecuteAsync(null);
        }

        return null;
    }

    /// <summary>The index of this very value among the values shown, or -1 once another read has replaced them.</summary>
    private int IndexOf(BsonValue value)
    {
        for (var index = 0; index < Results.Values.Count; index++)
        {
            if (ReferenceEquals(Results.Values[index], value))
            {
                return index;
            }
        }

        return -1;
    }

    /// <summary>Shows the page as changed in place, with the total moved by <paramref name="change"/>, in the caption.</summary>
    private void ShowCount(int change)
    {
        if (CurrentPage is not { } page)
        {
            return;
        }

        CurrentPage = page with
        {
            Documents = Results.Values.Where(value => value.IsDocument).Select(value => value.AsDocument).ToList(),
            Total = Math.Max(0, page.Total + change),
        };
        Results.Caption = CaptionFor(CurrentPage);
    }
}
