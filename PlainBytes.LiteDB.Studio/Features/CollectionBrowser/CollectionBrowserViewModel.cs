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
/// It closes with its database.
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
        Results.ToolbarContent = this;
    }

    /// <summary>The sidebar node the browser shows.</summary>
    public SidebarNode Node { get; }

    public DatabaseService Database => Node.Database;

    public string Collection { get; }

    public string Title => Collection;

    public DocumentResultsViewModel Results { get; } = new();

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
    [NotifyPropertyChangedFor(nameof(IsAscending))]
    public partial bool IsDescending { get; set; }

    /// <summary>Whether the sort runs from the lowest value up. Setting it true sorts ascending.</summary>
    public bool IsAscending
    {
        get => !IsDescending;
        set
        {
            if (value)
            {
                IsDescending = false;
            }
        }
    }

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

    partial void OnIsLoadingChanged(bool value) => RaiseCanMove();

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
}
