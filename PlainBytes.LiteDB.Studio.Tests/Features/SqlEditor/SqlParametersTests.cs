using AwesomeAssertions;
using PlainBytes.LiteDB.Studio.Features.SqlEditor;
using PlainBytes.LiteDB.Studio.Services;
using PlainBytes.LiteDB.Studio.Tests.Services;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Features.SqlEditor;

public sealed class SqlParametersTests : IAsyncLifetime
{
    private readonly TempFolder _folder = new();
    private DatabaseService _database = null!;
    private DatabaseWorker _worker = null!;

    public async ValueTask InitializeAsync()
    {
        _database = new DatabaseService(new ConnectionOptions(_folder.CreateDatabase("orders.db", null, "orders")));
        await _database.OpenAsync();
        _worker = _database.CreateWorker();
    }

    public async ValueTask DisposeAsync()
    {
        await Task.Run(_worker.Dispose);
        await _database.DisposeAsync();
        _folder.Dispose();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  \n\t ")]
    public void Empty_text_binds_no_parameters(string? text)
    {
        var parameters = SqlParameters.Parse(text);

        parameters.Should().BeSameAs(SqlParameters.None);
        parameters.IsValid.Should().BeTrue();
        (parameters.Values is null).Should().BeTrue();
    }

    [Fact]
    public void An_array_binds_by_position_and_an_object_by_name()
    {
        var array = SqlParameters.Parse("[1, \"x\", {a: true}]");
        array.IsValid.Should().BeTrue();
        array.Values!.Keys.Should().Equal("0", "1", "2");
        array.Values["0"].Should().Be(new BsonValue(1));
        array.Values["1"].Should().Be(new BsonValue("x"));
        array.Values["2"]["a"].Should().Be(new BsonValue(true));

        var named = SqlParameters.Parse("{\"name\": \"x\", \"when\": {\"$date\": \"2024-01-02T00:00:00Z\"}}");
        named.IsValid.Should().BeTrue();
        named.Values!["name"].Should().Be(new BsonValue("x"));
        named.Values["when"].IsDateTime.Should().BeTrue("LiteDB's own reader takes its extended JSON");

        SqlParameters.Parse("[]").Values!.Count.Should().Be(0);
    }

    [Theory]
    [InlineData("[1, }", "Parameters are not valid JSON: unexpected `}` at line 1, column 5.")]
    [InlineData("{\n  \"a\": tru\n}", "Parameters are not valid JSON: unexpected `tru` at line 2, column 8.")]
    [InlineData("{\"a\" 1}", "Parameters are not valid JSON: unexpected `1` at line 1, column 6.")]
    [InlineData("[1, 2", "Parameters are not valid JSON: the text ends too soon, at line 1, column 6.")]
    [InlineData("[1]\n  2", "Parameters are not valid JSON: unexpected text after the closing ], at line 2, column 3.")]
    [InlineData("{\"a\": 1} x", "Parameters are not valid JSON: unexpected text after the closing }, at line 1, column 10.")]
    public void Invalid_json_says_where_in_words(string text, string error)
    {
        var parameters = SqlParameters.Parse(text);

        parameters.IsValid.Should().BeFalse();
        (parameters.Values is null).Should().BeTrue();
        parameters.Error.Should().Be(error);
    }

    [Theory]
    [InlineData("1")]
    [InlineData("\"x\"")]
    [InlineData("null")]
    public void A_value_that_is_no_array_or_object_is_refused(string text)
    {
        var parameters = SqlParameters.Parse(text);

        parameters.IsValid.Should().BeFalse();
        parameters.Error.Should().Be(SqlParameters.ShapeText + ".");
    }

    [Fact]
    public async Task An_array_binds_at_0_in_a_select_and_in_the_writes_that_take_expressions()
    {
        var results = await RunAsync(
            "[1, \"p\"]",
            "SELECT {a: @0, by: @1} INTO archive FROM orders;\nUPDATE orders SET a = @0;\nSELECT $ FROM archive WHERE a = @0 AND by = @1;\nSELECT $ FROM orders WHERE a = @0;");

        results.Should().HaveCount(4).And.OnlyContain(result => !result.IsError);
        results[0].AffectedCount.Should().Be(1, "SELECT INTO inserts the bound values");
        results[1].AffectedCount.Should().Be(1);
        results[2].Values.Should().ContainSingle().Which["by"].Should().Be(new BsonValue("p"));
        results[3].Values.Should().ContainSingle().Which["a"].Should().Be(new BsonValue(1));
    }

    [Fact]
    public async Task An_object_binds_at_name_in_a_select_and_in_the_writes_that_take_expressions()
    {
        var results = await RunAsync(
            "{\"name\":\"x\"}",
            "SELECT {by: @name} INTO archive FROM orders;\nUPDATE orders SET by = @name;\nSELECT $ FROM archive WHERE by = @name;\nSELECT $ FROM orders WHERE by = @name;");

        results.Should().HaveCount(4).And.OnlyContain(result => !result.IsError);
        results[0].AffectedCount.Should().Be(1);
        results[1].AffectedCount.Should().Be(1);
        results[2].Values.Should().ContainSingle().Which["by"].Should().Be(new BsonValue("x"));
        results[3].Values.Should().ContainSingle().Which["by"].Should().Be(new BsonValue("x"));
    }

    [Fact]
    public async Task Insert_values_are_json_where_the_engine_takes_no_parameter()
    {
        // LiteDB reads INSERT's VALUES with its JSON reader, not as expressions, so @0 does not parse there.
        var results = await RunAsync("[1]", "INSERT INTO orders VALUES {a: @0};");

        results.Should().ContainSingle().Which.Error.Should().StartWith("Statement 1 failed. Unexpected token `@`");
    }

    private async Task<IReadOnlyList<StatementResult>> RunAsync(string parameters, string sql)
    {
        var values = SqlParameters.Parse(parameters);
        values.IsValid.Should().BeTrue();

        return await new SqlRunner(_worker).RunAllAsync(
            SqlScript.Split(sql).Statements,
            cancellationToken: TestContext.Current.CancellationToken,
            parameters: values.Values);
    }
}
