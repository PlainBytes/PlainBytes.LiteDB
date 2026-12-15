using AwesomeAssertions;
using PlainBytes.LiteDB.Studio.Features.SqlEditor;
using PlainBytes.LiteDB.Studio.Services;
using PlainBytes.LiteDB.Studio.Tests.Services;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Features.SqlEditor;

public sealed class SqlCompletionSourceTests : IAsyncLifetime
{
    private readonly TempFolder _folder = new();
    private DatabaseService _database = null!;
    private DatabaseWorker _worker = null!;

    public async ValueTask InitializeAsync()
    {
        _database = new DatabaseService(new ConnectionOptions(_folder.CreateDatabase("people.db")));
        await _database.OpenAsync();
        _worker = _database.CreateWorker();
        await _worker.RunAsync(database =>
        {
            var people = database.GetCollection("people");
            people.Insert(new BsonDocument
            {
                ["_id"] = 1,
                ["name"] = "Ann",
                ["my key"] = "spaced",
                ["it's"] = "quoted",
                ["café"] = "accented",
                ["back\\slash"] = "escaped",
                ["tab\there"] = "tabbed",
                ["line\nbreak"] = "broken",
                ["cr\rhere"] = "returned",
                ["address"] = new BsonDocument { ["city"] = "Oslo", ["zip code"] = "0150" },
            });
            people.Insert(new BsonDocument { ["_id"] = 2, ["name"] = "Bob", ["age"] = 40, ["address"] = new BsonDocument { ["street"] = "Main" } });
        });
    }

    public async ValueTask DisposeAsync()
    {
        await Task.Run(_worker.Dispose);
        await _database.DisposeAsync();
        _folder.Dispose();
    }

    [Theory]
    [InlineData("name", "name")]
    [InlineData("café", "café")]
    [InlineData("my key", "['my key']")]
    [InlineData("it's", "['it\\'s']")]
    [InlineData("back\\slash", "['back\\\\slash']")]
    [InlineData("1st", "['1st']")]
    [InlineData("a\tb\nc\rd", "['a\\tb\\nc\\rd']")]
    public void A_field_goes_after_the_dot_as_a_word_or_a_quoted_name_in_brackets(string name, string text) =>
        SqlCompletionSource.FieldText(name).Should().Be(text);

    [Fact]
    public async Task The_sample_has_the_top_level_and_one_nested_level_in_the_order_they_came()
    {
        var sample = await SqlCompletionSource.SampleAsync(_worker, "people");

        sample.Fields.Should().Equal("_id", "name", "my key", "it's", "café", "back\\slash", "tab\there", "line\nbreak", "cr\rhere", "address", "age");
        sample.Nested.Keys.Should().Equal("address");
        sample.Nested["address"].Should().Equal("city", "zip code", "street");
    }

    [Theory]
    [InlineData("name", "Ann")]
    [InlineData("my key", "spaced")]
    [InlineData("it's", "quoted")]
    [InlineData("café", "accented")]
    [InlineData("back\\slash", "escaped")]
    [InlineData("tab\there", "tabbed")]
    [InlineData("line\nbreak", "broken")]
    [InlineData("cr\rhere", "returned")]
    public async Task Each_inserted_field_reads_back_on_a_real_database(string field, string value)
    {
        var expression = "$." + SqlCompletionSource.FieldText(field);

        (await Count($"SELECT $ FROM people WHERE {expression} = '{value}'")).Should().Be(1, expression);
    }

    [Fact]
    public async Task Each_inserted_nested_field_reads_back_on_a_real_database()
    {
        (await Count($"SELECT $ FROM people WHERE $.address.{SqlCompletionSource.FieldText("city")} = 'Oslo'")).Should().Be(1);
        (await Count($"SELECT $ FROM people WHERE $.address.{SqlCompletionSource.FieldText("zip code")} = '0150'")).Should().Be(1);
        (await Count($"SELECT $ FROM people WHERE $.{SqlCompletionSource.FieldText("my key")}.x = null")).Should().Be(2);
    }

    [Fact]
    public async Task An_empty_field_name_is_never_offered_since_it_reads_the_document_itself()
    {
        await _worker.RunAsync(database => database.GetCollection("blank").Insert(new BsonDocument
        {
            [""] = 1,
            ["a"] = new BsonDocument { [""] = 2, ["b"] = 3 },
        }));

        var sample = await SqlCompletionSource.SampleAsync(_worker, "blank");

        sample.Fields.Should().Equal("_id", "a");
        sample.Nested["a"].Should().Equal("b");
        FluentActions.Invoking(() => SqlCompletionSource.FieldText(string.Empty)).Should().Throw<ArgumentException>();

        var source = new SqlCompletionSource(_ => Task.FromResult(new SqlFieldSample(["", "x"], new Dictionary<string, IReadOnlyList<string>> { ["x"] = ["", "y"] })));
        source.SetCollections(SqlCompletionSource.Items(new DatabaseCollections(["blank"], [])));
        await source.FieldsAsync("blank");
        var fields = new SqlCompletionContext(0, string.Empty, SqlCompletionPlace.Fields, "blank");
        source.For(fields)!.Select(item => item.Text).Should().Equal("x");
        source.For(fields with { Parent = "x" })!.Select(item => item.Text).Should().Equal("y");
    }

    [Fact]
    public async Task A_collection_that_cannot_be_read_has_no_fields_and_no_error()
    {
        (await SqlCompletionSource.SampleAsync(_worker, "has space")).Should().BeSameAs(SqlFieldSample.Empty);
        (await SqlCompletionSource.SampleAsync(_worker, "missing")).Fields.Should().BeEmpty();
    }

    [Fact]
    public async Task Only_user_collections_are_sampled_once_each_until_the_samples_are_dropped()
    {
        var asked = new List<string>();
        var source = new SqlCompletionSource(name =>
        {
            asked.Add(name);
            return Task.FromResult(new SqlFieldSample(["a"], new Dictionary<string, IReadOnlyList<string>>()));
        });
        source.SetCollections(SqlCompletionSource.Items(new DatabaseCollections(["people"], ["$cols", "$dump", "$file", "$query"])));

        var first = source.FieldsAsync("people");
        source.FieldsAsync("PEOPLE").Should().BeSameAs(first);
        foreach (var system in new[] { "$cols", "$dump", "$file", "$query", "unknown" })
        {
            (await source.FieldsAsync(system)).Should().BeSameAs(SqlFieldSample.Empty);
        }

        asked.Should().Equal("people");

        source.ClearFields();
        source.FieldsAsync("people").Should().NotBeSameAs(first);
        asked.Should().Equal("people", "people");
    }

    [Fact]
    public async Task Fields_wait_for_their_sample_and_come_before_the_keywords_and_functions()
    {
        var pending = new TaskCompletionSource<SqlFieldSample>();
        var source = new SqlCompletionSource(_ => pending.Task);
        source.SetCollections(SqlCompletionSource.Items(new DatabaseCollections(["people"], [])));
        var fields = new SqlCompletionContext(0, string.Empty, SqlCompletionPlace.Fields, "people");
        var words = new SqlCompletionContext(0, string.Empty, SqlCompletionPlace.Words, "people");

        source.For(fields).Should().BeNull("the sample has not come");
        source.For(words).Should().Equal(SqlCompletionSource.Words, "until then the words come alone");

        pending.SetResult(new SqlFieldSample(
            ["total", "from", "$x", "my key", "address"],
            new Dictionary<string, IReadOnlyList<string>> { ["address"] = ["city", "zip code"] }));
        await source.FieldsAsync("people");

        source.For(fields)!.Select(item => (item.Text, item.Kind)).Should().Equal(
            ("total", SqlCompletionKind.Field),
            ("from", SqlCompletionKind.Field),
            ("$x", SqlCompletionKind.Field),
            ("['my key']", SqlCompletionKind.Field),
            ("address", SqlCompletionKind.Field));
        source.For(fields with { Prefix = "my" })!.Select(item => item.Text).Should().Equal("['my key']");
        source.For(fields with { Parent = "address" })!.Select(item => item.Text).Should().Equal("city", "['zip code']");
        source.For(fields with { Parent = "missing" }).Should().BeEmpty();

        var offered = source.For(words)!.ToList();
        offered[0].Should().Match<SqlCompletionData>(item => item.Text == "total" && item.Kind == SqlCompletionKind.Field);
        offered.Count(item => item.Kind == SqlCompletionKind.Field).Should().Be(2, "bare, only plain words that are no keyword go among the keywords");
        offered.FindIndex(item => item.Kind == SqlCompletionKind.Field && item.Text == "address")
            .Should().BeLessThan(offered.FindIndex(item => item.Kind == SqlCompletionKind.Function));
    }

    private Task<int> Count(string sql) =>
        _worker.RunAsync(database =>
        {
            using var reader = database.Execute(sql);
            var count = 0;
            while (reader.Read())
            {
                count++;
            }

            return count;
        });
}
