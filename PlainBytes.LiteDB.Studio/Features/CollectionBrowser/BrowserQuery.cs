namespace PlainBytes.LiteDB.Studio.Features.CollectionBrowser;

/// <summary>
/// One page of a collection's documents: a filter, a sort, a page size and a page index. Run it
/// on the database's worker; it parses the expressions there and reads the page and the count in
/// one go.
/// </summary>
/// <param name="Collection">The collection to read.</param>
/// <param name="Filter">A predicate expression, such as <c>$.age &gt; 30</c>, or null or blank for every document.</param>
/// <param name="Sort">An expression to sort by, such as <c>$.name</c>, or null or blank for the collection's order.</param>
/// <param name="Descending">Whether the sort runs from the highest value down.</param>
/// <param name="PageSize">How many documents a page holds, more than 0.</param>
/// <param name="PageIndex">The page to read, from 0. A page past the last reads the last.</param>
public sealed record BrowserQuery(
    string Collection,
    string? Filter = null,
    string? Sort = null,
    bool Descending = false,
    int PageSize = BrowserQuery.DefaultPageSize,
    int PageIndex = 0)
{
    public const int DefaultPageSize = 100;

    /// <summary>The page sizes to choose from.</summary>
    public static IReadOnlyList<int> PageSizes { get; } = [50, 100, 500, 1000];

    /// <summary>
    /// Counts the documents that pass the filter and reads the page, clamped to the pages there are.
    /// </summary>
    /// <exception cref="LiteException">An expression doesn't parse, or fails on the documents.</exception>
    public BrowserPage Run(LiteDatabase database)
    {
        ArgumentNullException.ThrowIfNull(database);
        ArgumentException.ThrowIfNullOrEmpty(Collection);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(PageSize);

        var filter = string.IsNullOrWhiteSpace(Filter) ? null : BsonExpression.Create(Filter);
        var sort = string.IsNullOrWhiteSpace(Sort) ? null : BsonExpression.Create(Sort);
        var collection = database.GetCollection(Collection);

        var total = filter is null ? collection.Count() : collection.Count(filter);
        var lastPage = total == 0 ? 0 : (total - 1) / PageSize;
        var pageIndex = Math.Clamp(PageIndex, 0, lastPage);

        var query = collection.Query();
        if (filter is not null)
        {
            query = query.Where(filter);
        }

        if (sort is not null)
        {
            query = query.OrderBy(sort, Descending ? Query.Descending : Query.Ascending);
        }

        var documents = query.Skip(pageIndex * PageSize).Limit(PageSize).ToList();
        return new BrowserPage(documents, total, pageIndex, PageSize);
    }
}

/// <summary>A page of documents read by <see cref="BrowserQuery.Run"/>.</summary>
/// <param name="Documents">The page's documents, in order.</param>
/// <param name="Total">How many documents pass the filter in all.</param>
/// <param name="PageIndex">The page read, from 0, after clamping.</param>
/// <param name="PageSize">How many documents a page holds.</param>
public sealed record BrowserPage(IReadOnlyList<BsonDocument> Documents, int Total, int PageIndex, int PageSize)
{
    /// <summary>The position of the page's first document, from 0.</summary>
    public int Offset => PageIndex * PageSize;

    /// <summary>How many pages there are; at least 1.</summary>
    public int PageCount => Total == 0 ? 1 : ((Total - 1) / PageSize) + 1;

    public bool HasPrevious => PageIndex > 0;

    public bool HasNext => PageIndex < PageCount - 1;
}
