using System.Text;
using AwesomeAssertions;
using PlainBytes.LiteDB.Studio.Tests.Services;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Features.ImportExport;

/// <summary>
/// Pins how the engine's <c>$file</c> collection reads and writes JSON and CSV, which the Studio works
/// around or documents as limits. When one of these fails, the engine changed: revisit
/// TransferRunner and the limits listed on TransferSql.
/// </summary>
public sealed class EngineFileFormatTests : IDisposable
{
    private readonly TempFolder _folder = new();
    private readonly LiteDatabase _database;

    public EngineFileFormatTests()
    {
        _database = new LiteDatabase(_folder.File("engine.db"));
    }

    public void Dispose()
    {
        _database.Dispose();
        _folder.Dispose();
    }

    [Theory]
    [InlineData("$file_json")]
    [InlineData("$file_csv")]
    public void Only_file_is_a_sql_name_and_the_format_option_picks_json_or_csv(string collection)
    {
        Insert("items", new BsonDocument { ["_id"] = 1 });

        var export = () => Execute($"SELECT $ INTO {collection}({{filename: {Quote(_folder.File("x.json"))}}}) FROM items");

        export.Should().Throw<LiteException>().WithMessage("*not registered*");
    }

    [Theory]
    [InlineData("json", "export.json")]
    [InlineData("csv", "export.csv")]
    public void Overwritten_writes_over_a_file_without_truncating_it(string format, string name)
    {
        var filename = _folder.File(name);
        File.WriteAllText(filename, new string('x', 10_000));
        Insert("items", new BsonDocument { ["_id"] = 1 });

        Execute($"SELECT $ INTO $file({{format: \"{format}\", filename: {Quote(filename)}, overwritten: true}}) FROM items");

        var text = File.ReadAllText(filename);
        text.Should().EndWith("xxxx");
        new FileInfo(filename).Length.Should().Be(10_000);
    }

    [Fact]
    public void Without_overwritten_an_existing_file_is_refused()
    {
        var filename = _folder.File("export.json");
        File.WriteAllText(filename, "keep");
        Insert("items", new BsonDocument { ["_id"] = 1 });

        var export = () => Execute($"SELECT $ INTO $file({{format: \"json\", filename: {Quote(filename)}}}) FROM items");

        export.Should().Throw<IOException>();
        File.ReadAllText(filename).Should().Be("keep");
    }

    [Theory]
    [InlineData("json", "empty.json")]
    [InlineData("csv", "empty.csv")]
    public void An_empty_result_writes_no_file(string format, string name)
    {
        var filename = _folder.File(name);
        Insert("items", new BsonDocument { ["_id"] = 1 });

        var count = Execute($"SELECT $ INTO $file({{format: \"{format}\", filename: {Quote(filename)}}}) FROM items WHERE _id = 2");

        count.Should().Be(0);
        File.Exists(filename).Should().BeFalse();
    }

    [Fact]
    public void An_empty_json_array_imports_nothing()
    {
        var filename = _folder.File("empty.json");
        File.WriteAllText(filename, "[]");

        var count = Execute($"SELECT $ INTO items FROM $file({{format: \"json\", filename: {Quote(filename)}}})");

        count.Should().Be(0);
    }

    [Fact]
    public void Json_doubles_keep_at_most_nine_decimals()
    {
        var filename = _folder.File("doubles.json");
        Insert("items", new BsonDocument { ["_id"] = 1, ["d"] = 0.123456789123, ["nine"] = 0.123456789 });

        Execute($"SELECT $ INTO $file({{format: \"json\", filename: {Quote(filename)}}}) FROM items");
        Execute($"SELECT $ INTO back FROM $file({{format: \"json\", filename: {Quote(filename)}}})");

        var back = _database.GetCollection("back").FindById(1);
        back["d"].AsDouble.Should().Be(0.123456789);
        back["nine"].AsDouble.Should().Be(0.123456789);
    }

    [Fact]
    public void Json_writes_nan_and_infinities_as_null()
    {
        var filename = _folder.File("special.json");
        Insert("items", new BsonDocument { ["_id"] = 1, ["nan"] = double.NaN, ["inf"] = double.PositiveInfinity });

        Execute($"SELECT $ INTO $file({{format: \"json\", filename: {Quote(filename)}}}) FROM items");
        Execute($"SELECT $ INTO back FROM $file({{format: \"json\", filename: {Quote(filename)}}})");

        var back = _database.GetCollection("back").FindById(1);
        back["nan"].IsNull.Should().BeTrue();
        back["inf"].IsNull.Should().BeTrue();
    }

    [Fact]
    public void Csv_writer_ends_without_a_line_break()
    {
        var filename = _folder.File("export.csv");
        Insert("items", new BsonDocument { ["_id"] = 1, ["a"] = "x" }, new BsonDocument { ["_id"] = 2, ["a"] = "y" });

        Execute($"SELECT $ INTO $file({{format: \"csv\", filename: {Quote(filename)}}}) FROM items");

        File.ReadAllText(filename).Should().Be($"_id,a{Environment.NewLine}1,\"x\"{Environment.NewLine}2,\"y\"");
    }

    [Fact]
    public void Csv_reader_drops_a_last_row_without_a_line_break()
    {
        var filename = _folder.File("import.csv");
        File.WriteAllText(filename, "a,b\n1,2\n3,4");

        var count = Execute($"SELECT $ INTO items FROM $file({{format: \"csv\", filename: {Quote(filename)}}})");

        count.Should().Be(1);
        _database.GetCollection("items").FindAll().Select(doc => doc["a"].AsString).Should().Equal("1");
    }

    [Fact]
    public void Csv_writes_strings_json_escaped_so_they_do_not_read_back_as_they_were()
    {
        var filename = _folder.File("strings.csv");
        Insert(
            "items",
            new BsonDocument { ["_id"] = 1, ["s"] = "two\nlines" },
            new BsonDocument { ["_id"] = 2, ["s"] = @"C:\temp" },
            new BsonDocument { ["_id"] = 3, ["s"] = "a,b" },
            new BsonDocument { ["_id"] = 4, ["s"] = "" });

        Execute($"SELECT $ INTO $file({{format: \"csv\", filename: {Quote(filename)}}}) FROM items");
        File.AppendAllText(filename, Environment.NewLine);
        Execute($"SELECT $ INTO back FROM $file({{format: \"csv\", filename: {Quote(filename)}}})");

        File.ReadAllText(filename).Should().Contain("\"two\\nlines\"").And.Contain("\"C:\\\\temp\"");
        var back = _database.GetCollection("back").FindAll().Select(doc => doc["s"].AsString).ToList();
        back.Should().Equal(@"two\nlines", @"C:\\temp", "a,b", "");
    }

    [Fact]
    public void Csv_reads_an_escaped_quote_as_the_end_of_the_string()
    {
        var filename = _folder.File("quote.csv");
        Insert("items", new BsonDocument { ["_id"] = 1, ["s"] = "say \"hi\"", ["n"] = 2 });

        Execute($"SELECT $ INTO $file({{format: \"csv\", filename: {Quote(filename)}}}) FROM items");
        File.AppendAllText(filename, Environment.NewLine);
        Execute($"SELECT $ INTO back FROM $file({{format: \"csv\", filename: {Quote(filename)}}})");

        File.ReadAllText(filename).Should().Contain("\"say \\\"hi\\\"\"");
        var back = _database.GetCollection("back").FindAll().Single();
        // The reader ends the string at the second quote, so the rest of it fills the next column.
        back["s"].AsString.Should().Be("say \\");
        back["n"].AsString.Should().Be("i\\\"\"");
    }

    [Fact]
    public void Csv_writes_nested_values_arrays_nulls_and_missing_fields_as_null()
    {
        var filename = _folder.File("nested.csv");
        Insert(
            "items",
            new BsonDocument { ["_id"] = 1, ["doc"] = new BsonDocument { ["a"] = 1 }, ["arr"] = new BsonArray { 1, 2 }, ["nul"] = BsonValue.Null, ["later"] = 1 },
            new BsonDocument { ["_id"] = 2 });

        Execute($"SELECT $ INTO $file({{format: \"csv\", filename: {Quote(filename)}}}) FROM items");

        File.ReadAllLines(filename).Should().Equal("_id,doc,arr,nul,later", "1,null,null,null,1", "2,null,null,null,null");
    }

    [Fact]
    public void Csv_takes_its_header_from_the_first_document()
    {
        var filename = _folder.File("header.csv");
        Insert("items", new BsonDocument { ["_id"] = 1, ["a"] = 1 }, new BsonDocument { ["_id"] = 2, ["a"] = 2, ["b"] = 3 });

        Execute($"SELECT $ INTO $file({{format: \"csv\", filename: {Quote(filename)}}}) FROM items");

        File.ReadAllLines(filename).Should().Equal("_id,a", "1,1", "2,2");
    }

    [Fact]
    public void Csv_writes_header_names_unquoted()
    {
        var filename = _folder.File("names.csv");
        Insert("items", new BsonDocument { ["_id"] = 1, ["a,b"] = 1 });

        Execute($"SELECT $ INTO $file({{format: \"csv\", filename: {Quote(filename)}}}) FROM items");
        File.AppendAllText(filename, Environment.NewLine);
        Execute($"SELECT $ INTO back FROM $file({{format: \"csv\", filename: {Quote(filename)}}})");

        File.ReadAllLines(filename)[0].Should().Be("_id,a,b");
        // The name splits into two columns, so the one value lands under "a" and "b" is dropped.
        var back = _database.GetCollection("back").FindAll().Single();
        back.Keys.Should().Equal("_id", "a");
        back["a"].AsString.Should().Be("1");
    }

    [Fact]
    public void Csv_reads_every_value_back_as_a_string()
    {
        var filename = _folder.File("types.csv");
        var id = ObjectId.NewObjectId();
        var guid = Guid.NewGuid();
        var date = new DateTime(2024, 5, 6, 7, 8, 9, DateTimeKind.Utc);
        Insert("items", new BsonDocument
        {
            ["_id"] = id,
            ["int"] = 1,
            ["long"] = 5_000_000_000L,
            ["double"] = 1.5,
            ["decimal"] = 2.25m,
            ["bool"] = true,
            ["guid"] = guid,
            ["date"] = date,
            ["binary"] = new byte[] { 1, 2, 3 },
            ["nul"] = BsonValue.Null,
            ["text"] = "null",
        });

        Execute($"SELECT $ INTO $file({{format: \"csv\", filename: {Quote(filename)}}}) FROM items");
        File.AppendAllText(filename, Environment.NewLine);
        Execute($"SELECT $ INTO back FROM $file({{format: \"csv\", filename: {Quote(filename)}}})");

        var back = _database.GetCollection("back").FindAll().Single();
        back.Values.Should().OnlyContain(value => value.IsString);
        back["_id"].AsString.Should().Be(id.ToString());
        back["int"].AsString.Should().Be("1");
        back["long"].AsString.Should().Be("5000000000");
        back["double"].AsString.Should().Be("1.5");
        back["decimal"].AsString.Should().Be("2.25");
        back["bool"].AsString.Should().Be("true");
        back["guid"].AsString.Should().Be(guid.ToString());
        back["date"].AsString.Should().Be(date.ToString("o"));
        back["binary"].AsString.Should().Be(Convert.ToBase64String([1, 2, 3]));
        back["nul"].AsString.Should().Be("null");
        back["text"].AsString.Should().Be("null");
    }

    [Fact]
    public void Utf8_export_writes_a_byte_order_mark()
    {
        var filename = _folder.File("bom.json");
        Insert("items", new BsonDocument { ["_id"] = 1 });

        Execute($"SELECT $ INTO $file({{format: \"json\", filename: {Quote(filename)}}}) FROM items");

        File.ReadAllBytes(filename).Take(3).Should().Equal(Encoding.UTF8.Preamble.ToArray());
    }

    [Fact]
    public void Query_runs_a_select_with_no_row_limit()
    {
        _database.GetCollection("many").InsertBulk(Enumerable.Range(1, 2500).Select(i => new BsonDocument { ["i"] = i }));
        var filename = _folder.File("many.json");

        var count = Execute($"SELECT $ INTO $file({{format: \"json\", filename: {Quote(filename)}}}) FROM $query(\"SELECT i FROM many\")");

        count.Should().Be(2500);
    }

    [Fact]
    public void A_refused_import_closes_a_read_only_database()
    {
        Insert("items", new BsonDocument { ["_id"] = 1 });
        var json = _folder.File("in.json");
        File.WriteAllText(json, """[{"_id": 2}]""");
        _database.Dispose();
        using var readOnly = new LiteDatabase(new ConnectionString { Filename = _folder.File("engine.db"), ReadOnly = true });

        var import = () => readOnly.Execute($"SELECT $ INTO items FROM $file({{format: \"json\", filename: {Quote(json)}}})").Dispose();
        var read = () => readOnly.GetCollection("items").Count();

        import.Should().Throw<FileNotFoundException>();
        read.Should().Throw<FileNotFoundException>();
    }

    private static string Quote(string text) => System.Text.Json.JsonSerializer.Serialize(text);

    private void Insert(string collection, params BsonDocument[] documents) =>
        _database.GetCollection(collection).Insert(documents);

    private int Execute(string sql)
    {
        using var reader = _database.Execute(sql);
        reader.Read();
        return reader.Current.AsInt32;
    }
}
