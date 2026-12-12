using AwesomeAssertions;
using PlainBytes.LiteDB.Studio.Features.CollectionBrowser;
using PlainBytes.LiteDB.Studio.Tests.Services;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Features.CollectionBrowser;

public sealed class BrowserQueryTests : IDisposable
{
    private const int Count = 300;

    private readonly TempFolder _folder = new();
    private readonly LiteDatabase _database;

    public BrowserQueryTests()
    {
        _database = new LiteDatabase(_folder.File("people.db"));
        _database.GetCollection("people").Insert(People(Count));
    }

    public void Dispose()
    {
        _database.Dispose();
        _folder.Dispose();
    }

    /// <summary>People 1 to <paramref name="count"/>, aged <c>id % 50</c>: 19 in every 50 are over 30.</summary>
    internal static IEnumerable<BsonDocument> People(int count) =>
        Enumerable.Range(1, count).Select(i => new BsonDocument { ["_id"] = i, ["name"] = $"person {i:D3}", ["age"] = i % 50 });

    [Fact]
    public void Without_a_filter_it_reads_the_first_page_and_counts_every_document()
    {
        var page = new BrowserQuery("people").Run(_database);

        page.Total.Should().Be(Count);
        page.PageIndex.Should().Be(0);
        page.Documents.Select(document => document["_id"].AsInt32).Should().Equal(Enumerable.Range(1, 100));
        page.HasPrevious.Should().BeFalse();
        page.HasNext.Should().BeTrue();
        page.PageCount.Should().Be(3);
    }

    [Fact]
    public void A_filter_limits_the_documents_and_the_count()
    {
        var page = new BrowserQuery("people", Filter: "$.age > 30", PageSize: 50).Run(_database);

        page.Total.Should().Be(114);
        page.Documents.Should().HaveCount(50).And.OnlyContain(document => document["age"].AsInt32 > 30);
        page.PageCount.Should().Be(3);
    }

    [Fact]
    public void A_descending_sort_reads_from_the_highest_value()
    {
        var page = new BrowserQuery("people", Sort: "$.age", Descending: true, PageSize: 50).Run(_database);

        var ages = page.Documents.Select(document => document["age"].AsInt32).ToList();
        ages.Should().HaveCount(50).And.BeInDescendingOrder();
        ages[0].Should().Be(49);
    }

    [Fact]
    public void An_ascending_sort_reads_from_the_lowest_value()
    {
        var page = new BrowserQuery("people", Sort: "$.name", PageSize: 50, PageIndex: 1).Run(_database);

        page.Documents.Select(document => document["name"].AsString).Should().BeInAscendingOrder(StringComparer.Ordinal);
        page.Documents[0]["_id"].AsInt32.Should().Be(51);
    }

    [Fact]
    public void Filter_sort_and_pages_combine()
    {
        var page = new BrowserQuery("people", "$.age > 30", "$._id", Descending: true, PageSize: 50, PageIndex: 2).Run(_database);

        page.Total.Should().Be(114);
        page.Offset.Should().Be(100);
        page.Documents.Should().HaveCount(14);
        page.Documents.Select(document => document["_id"].AsInt32).Should().BeInDescendingOrder();
        page.HasNext.Should().BeFalse();
        page.HasPrevious.Should().BeTrue();
    }

    [Theory]
    [InlineData(2, 2, 201, 100)]
    [InlineData(3, 2, 201, 100)]
    [InlineData(99, 2, 201, 100)]
    [InlineData(-1, 0, 1, 100)]
    public void A_page_outside_the_pages_reads_the_nearest(int requested, int expected, int firstId, int count)
    {
        var page = new BrowserQuery("people", PageIndex: requested).Run(_database);

        page.PageIndex.Should().Be(expected);
        page.Documents.Should().HaveCount(count);
        page.Documents[0]["_id"].AsInt32.Should().Be(firstId);
    }

    [Fact]
    public void An_empty_result_has_one_empty_page()
    {
        var page = new BrowserQuery("people", Filter: "$.age > 100", PageIndex: 4).Run(_database);

        page.Total.Should().Be(0);
        page.PageIndex.Should().Be(0);
        page.PageCount.Should().Be(1);
        page.Documents.Should().BeEmpty();
        page.HasNext.Should().BeFalse();
        page.HasPrevious.Should().BeFalse();
    }

    [Theory]
    [InlineData("$.age >", null)]
    [InlineData(null, "$.name ==")]
    public void An_expression_that_does_not_parse_throws(string? filter, string? sort)
    {
        var run = () => new BrowserQuery("people", filter, sort).Run(_database);

        run.Should().Throw<LiteException>();
    }

    [Fact]
    public void Blank_expressions_mean_none()
    {
        var page = new BrowserQuery("people", "  ", "", PageSize: 50).Run(_database);

        page.Total.Should().Be(Count);
        page.Documents[0]["_id"].AsInt32.Should().Be(1);
    }

    [Fact]
    public void Page_sizes_are_the_four_choices()
    {
        BrowserQuery.PageSizes.Should().Equal(50, 100, 500, 1000);
        BrowserQuery.PageSizes.Should().Contain(BrowserQuery.DefaultPageSize);
    }
}
