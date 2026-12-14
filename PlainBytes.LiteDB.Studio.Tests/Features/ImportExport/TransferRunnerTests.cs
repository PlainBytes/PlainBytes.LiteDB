using System.Text;
using AwesomeAssertions;
using PlainBytes.LiteDB.Studio.Features.ImportExport;
using PlainBytes.LiteDB.Studio.Services;
using PlainBytes.LiteDB.Studio.Tests.Services;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Features.ImportExport;

public sealed class TransferRunnerTests : IAsyncLifetime
{
    private static readonly TransferOptions Json = new(TransferFormat.Json);
    private static readonly TransferOptions Csv = new(TransferFormat.Csv);

    private readonly TempFolder _folder = new();
    private DatabaseService _database = null!;

    public async ValueTask InitializeAsync() => _database = await Open(ConnectionType.Direct);

    public async ValueTask DisposeAsync()
    {
        await _database.DisposeAsync();
        _folder.Dispose();
    }

    [Fact]
    public void Export_sql_writes_into_the_file_collection_from_a_collection_or_a_query()
    {
        var collection = TransferSql.Export(ExportSource.FromCollection("orders"), "/data/out.json", Json with { Pretty = true });
        var query = TransferSql.Export(ExportSource.FromQuery("SELECT name FROM orders WHERE x = \"a\";"), "/data/out.csv", Csv);

        collection.Should().Be("""SELECT $ INTO $file({"filename":"/data/out.json","format":"json","encoding":"utf-8","pretty":true}) FROM orders""");
        query.Should().Be("""SELECT $ INTO $file({"filename":"/data/out.csv","format":"csv","encoding":"utf-8","delimiter":",","header":true}) FROM $query("SELECT name FROM orders WHERE x = \u0022a\u0022")""");
    }

    [Fact]
    public void Import_sql_inserts_with_objectid_auto_ids_from_the_file_collection()
    {
        var sql = TransferSql.Import("orders", "/data/in.csv", Csv with { Delimiter = ';', Encoding = "utf-16" });

        sql.Should().Be("""SELECT $ INTO orders:OBJECTID FROM $file({"filename":"/data/in.csv","format":"csv","encoding":"utf-16","delimiter":";"})""");
    }

    [Fact]
    public void Options_are_escaped_so_any_file_name_is_read_back_as_it_is()
    {
        const string name = "it's \"odd\" \\ ünï, {x}.json";
        var sql = TransferSql.Export(ExportSource.FromCollection("orders"), name, Json);

        var options = sql["SELECT $ INTO $file(".Length..sql.LastIndexOf(") FROM", StringComparison.Ordinal)];

        new LiteDB.JsonReader(new StringReader(options)).Deserialize()["filename"].AsString.Should().Be(name);
    }

    [Theory]
    [InlineData("DELETE orders")]
    [InlineData("SELECT $ FROM a; SELECT $ FROM b")]
    [InlineData("SELECT $ INTO copy FROM orders")]
    [InlineData("SELECT a AS b INTO copy FROM orders")]
    [InlineData("SELECT a into copy FROM orders")]
    [InlineData("SELECT {a: 1} INTO copy FROM orders")]
    [InlineData("SELECT $ FROM $query('INSERT INTO victim VALUES {_id: 9}')")]
    [InlineData("SELECT $ FROM $QUERY('SELECT $ FROM orders')")]
    [InlineData("SELECT $ FROM orders WHERE _id IN (SELECT $ FROM $query('DELETE orders'))")]
    [InlineData("")]
    public void An_export_query_must_be_one_select_that_does_not_write(string sql)
    {
        var source = () => ExportSource.FromQuery(sql);

        source.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData("SELECT x.into FROM orders")]
    [InlineData("SELECT a, $.into FROM orders")]
    [InlineData("SELECT $.into FROM orders")]
    [InlineData("SELECT $.a.into FROM orders")]
    [InlineData("SELECT $ FROM orders WHERE $.into = 'INTO'")]
    public void An_export_query_may_name_a_field_into(string sql)
    {
        ExportSource.FromQuery(sql).Should().BeOfType<ExportSource.Query>().Which.Sql.Should().Be(sql);
    }

    [Fact]
    public async Task A_field_named_into_exports_as_a_field()
    {
        await Seed("source", new BsonDocument { ["_id"] = 1, ["into"] = "x", ["a"] = 2 });
        var filename = _folder.File("into.json");
        var runner = new TransferRunner(_database);

        await runner.ExportAsync(ExportSource.FromQuery("SELECT $.into, a AS into1 FROM source"), filename, Json);
        await runner.ImportAsync(filename, "copy", Json);

        var copy = (await All("copy")).Single();
        copy["into"].AsString.Should().Be("x");
        copy["into1"].AsInt32.Should().Be(2);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_nested_query_is_refused_before_it_can_write(bool readOnly)
    {
        await Seed("orders", new BsonDocument { ["_id"] = 1 });
        var target = _folder.File("victim.json");
        await File.WriteAllTextAsync(target, "keep", TestContext.Current.CancellationToken);
        if (readOnly)
        {
            await _database.CloseAsync();
            _database = await Open(ConnectionType.Direct, readOnly: true);
        }

        var runner = new TransferRunner(_database);
        var insert = () => runner.ExportAsync(ExportSource.FromQuery("SELECT $ FROM $query('INSERT INTO victim VALUES {_id: 9}')"), _folder.File("out.json"), Json);
        var overwrite = () => runner.ExportAsync(
            ExportSource.FromQuery($"SELECT $ FROM $query(\"SELECT $ INTO $file({{format: 'json', filename: {System.Text.Json.JsonSerializer.Serialize(target).Replace('"', '\'')}, overwritten: true}}) FROM orders\")"),
            _folder.File("out.json"),
            Json);

        await insert.Should().ThrowAsync<ArgumentException>();
        await overwrite.Should().ThrowAsync<ArgumentException>();
        (await _database.GetCollectionsAsync()).User.Should().Equal("orders");
        (await File.ReadAllTextAsync(target, TestContext.Current.CancellationToken)).Should().Be("keep");
        File.Exists(_folder.File("out.json")).Should().BeFalse();
    }

    [Theory]
    [InlineData("$cols")]
    [InlineData("bad name")]
    [InlineData("x FROM y")]
    public void Import_refuses_a_collection_sql_can_not_write_or_a_system_collection(string name)
    {
        var sql = () => TransferSql.Import(name, "/data/in.json", Json);

        sql.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Options_refuse_an_encoding_that_is_not_built_in_and_a_bad_delimiter()
    {
        var encoding = () => Csv with { Encoding = "windows-1252" };
        var delimiter = () => Csv with { Delimiter = '"' };

        encoding.Should().Throw<ArgumentException>();
        delimiter.Should().Throw<ArgumentException>();
        TransferOptions.Encodings.Should().Contain(["utf-8", "utf-16", "us-ascii"]);
    }

    [Fact]
    public async Task Json_round_trips_every_bson_type()
    {
        var documents = new[]
        {
            new BsonDocument
            {
                ["_id"] = ObjectId.NewObjectId(),
                ["min"] = BsonValue.MinValue,
                ["max"] = BsonValue.MaxValue,
                ["null"] = BsonValue.Null,
                ["int"] = int.MinValue,
                ["long"] = long.MaxValue,
                ["double"] = 1234.123456789,
                ["whole"] = 3.0,
                ["decimal"] = 79228162514264337593543950335m,
                ["string"] = "quote \" backslash \\ line\nbreak ünï 😀",
                ["document"] = new BsonDocument { ["a"] = 1, ["b"] = new BsonDocument { ["c"] = "d" } },
                ["array"] = new BsonArray { 1, "two", new BsonArray { 3.5 }, new BsonDocument { ["x"] = true } },
                ["binary"] = new byte[] { 0, 1, 2, 255 },
                ["guid"] = Guid.NewGuid(),
                ["bool"] = false,
                ["date"] = new DateTime(2024, 2, 29, 23, 59, 58, 123, DateTimeKind.Utc),
            },
            new BsonDocument { ["_id"] = 2, ["other"] = "shape" },
            new BsonDocument { ["_id"] = "text id" },
            new BsonDocument { ["_id"] = Guid.NewGuid() },
        };
        await Seed("source", documents);
        var filename = _folder.File("all.json");
        var runner = new TransferRunner(_database);

        var exported = await runner.ExportAsync(ExportSource.FromCollection("source"), filename, Json with { Pretty = true });
        var imported = await runner.ImportAsync(filename, "copy", Json);

        exported.Should().Be(4);
        imported.Should().Be(4);
        var source = await All("source");
        var copy = await All("copy");
        copy.Should().Equal(source);
        copy.Select(Serialize).Should().Equal(source.Select(Serialize));
    }

    [Fact]
    public async Task A_flat_csv_round_trips_as_strings_with_the_last_row()
    {
        await Seed(
            "source",
            new BsonDocument { ["_id"] = 1, ["name"] = "Ann", ["city"] = "Oslo, NO", ["age"] = 31 },
            new BsonDocument { ["_id"] = 2, ["name"] = "Bob", ["city"] = "", ["age"] = 42 },
            new BsonDocument { ["_id"] = 3, ["name"] = "Cé", ["city"] = "Lyon", ["age"] = 7 });
        var filename = _folder.File("people.csv");
        var runner = new TransferRunner(_database);

        var exported = await runner.ExportAsync(ExportSource.FromCollection("source"), filename, Csv);
        var imported = await runner.ImportAsync(filename, "copy", Csv);

        exported.Should().Be(3);
        imported.Should().Be(3);
        File.ReadAllText(filename).Should().EndWith(Environment.NewLine);
        var expected = (await All("source")).Select(AsStrings).ToList();
        (await All("copy")).Should().Equal(expected);
    }

    [Theory]
    [InlineData("utf-8", ',')]
    [InlineData("utf-16", ';')]
    [InlineData("utf-32", '\t')]
    public async Task A_csv_without_a_final_line_break_imports_its_last_row(string encoding, char delimiter)
    {
        var options = Csv with { Encoding = encoding, Delimiter = delimiter };
        var filename = _folder.File("no-break.csv");
        await File.WriteAllTextAsync(filename, $"a{delimiter}b\n1{delimiter}2\n3{delimiter}4", options.TextEncoding, TestContext.Current.CancellationToken);

        var imported = await new TransferRunner(_database).ImportAsync(filename, "items", options);

        imported.Should().Be(2);
        (await All("items")).Select(doc => (doc["a"].AsString, doc["b"].AsString)).Should().Equal(("1", "2"), ("3", "4"));
        (await File.ReadAllTextAsync(filename, options.TextEncoding, TestContext.Current.CancellationToken)).Should().EndWith("4");
    }

    [Theory]
    [InlineData("utf-16BE", "utf-16")]
    [InlineData("utf-16", "utf-8")]
    [InlineData("utf-32BE", "utf-8")]
    [InlineData("utf-8", "utf-16")]
    public async Task A_byte_order_mark_wins_over_the_chosen_encoding_and_keeps_the_last_row(string written, string chosen)
    {
        var encoding = System.Text.Encoding.GetEncoding(written);
        encoding.Preamble.Length.Should().BePositive();
        var filename = _folder.File("bom.csv");
        await File.WriteAllTextAsync(filename, "a,b\n1,2\n3,4", encoding, TestContext.Current.CancellationToken);

        var imported = await new TransferRunner(_database).ImportAsync(filename, "items", Csv with { Encoding = chosen });

        imported.Should().Be(2);
        (await All("items")).Select(doc => (doc["a"].AsString, doc["b"].AsString)).Should().Equal(("1", "2"), ("3", "4"));
    }

    [Fact]
    public async Task The_line_break_copy_is_removed_from_next_to_the_file()
    {
        var folder = Path.Combine(Path.GetDirectoryName(_folder.File("x"))!, "in");
        Directory.CreateDirectory(folder);
        var filename = Path.Combine(folder, "rows.csv");
        await File.WriteAllTextAsync(filename, "a\n1\n2", TestContext.Current.CancellationToken);

        var imported = await new TransferRunner(_database).ImportAsync(filename, "items", Csv);

        imported.Should().Be(2);
        Directory.GetFiles(folder).Select(Path.GetFileName).Should().Equal("rows.csv");
    }

    [Fact]
    [System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
    public async Task A_csv_in_a_folder_that_is_not_writable_is_copied_to_the_temp_folder()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Unix folder permissions.");
        var folder = Path.Combine(Path.GetDirectoryName(_folder.File("x"))!, "locked");
        Directory.CreateDirectory(folder);
        var filename = Path.Combine(folder, "rows.csv");
        await File.WriteAllTextAsync(filename, "a\n1\n2", TestContext.Current.CancellationToken);
        File.SetUnixFileMode(folder, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        try
        {
            var imported = await new TransferRunner(_database).ImportAsync(filename, "items", Csv);

            imported.Should().Be(2);
            Directory.GetFiles(folder).Select(Path.GetFileName).Should().Equal("rows.csv");
        }
        finally
        {
            File.SetUnixFileMode(folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
    }

    [Fact]
    public async Task A_file_with_a_name_at_the_length_limit_exports_and_imports()
    {
        await Seed("source", new BsonDocument { ["_id"] = 1, ["a"] = "x" });
        var csv = _folder.File(new string('n', 251) + ".csv");
        var runner = new TransferRunner(_database);

        await runner.ExportAsync(ExportSource.FromCollection("source"), csv, Csv);
        await File.WriteAllTextAsync(csv, "a\n1\n2", TestContext.Current.CancellationToken);
        var imported = await runner.ImportAsync(csv, "copy", Csv);

        imported.Should().Be(2);
        Directory.GetFiles(Path.GetDirectoryName(csv)!, "*.tmp").Should().BeEmpty();
    }

    [Fact]
    public void A_refused_into_says_how_to_name_a_field_into()
    {
        var source = () => ExportSource.FromQuery("SELECT a into FROM orders");

        source.Should().Throw<ArgumentException>().WithMessage("*can't be told apart from the keyword*$.into*");
    }

    [Fact]
    public async Task A_csv_export_without_a_header_writes_only_the_rows()
    {
        await Seed("source", new BsonDocument { ["_id"] = 1, ["a"] = "x" });
        var filename = _folder.File("rows.csv");

        await new TransferRunner(_database).ExportAsync(ExportSource.FromCollection("source"), filename, Csv with { Header = false });

        (await File.ReadAllTextAsync(filename, TestContext.Current.CancellationToken)).Should().Be($"1,\"x\"{Environment.NewLine}");
    }

    [Fact]
    public async Task A_csv_that_ends_with_a_line_break_imports_every_row_once()
    {
        var filename = _folder.File("break.csv");
        await File.WriteAllTextAsync(filename, "a\r\n1\r\n2\r\n", TestContext.Current.CancellationToken);

        var imported = await new TransferRunner(_database).ImportAsync(filename, "items", Csv);

        imported.Should().Be(2);
    }

    [Fact]
    public async Task Export_replaces_a_longer_file_without_leaving_its_tail()
    {
        await Seed("source", new BsonDocument { ["_id"] = 1 });
        var json = _folder.File("old.json");
        var csv = _folder.File("old.csv");
        await File.WriteAllTextAsync(json, new string('x', 10_000), TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(csv, new string('x', 10_000), TestContext.Current.CancellationToken);
        var runner = new TransferRunner(_database);

        await runner.ExportAsync(ExportSource.FromCollection("source"), json, Json);
        await runner.ExportAsync(ExportSource.FromCollection("source"), csv, Csv);

        (await File.ReadAllTextAsync(json, TestContext.Current.CancellationToken)).Should().NotContain("x").And.EndWith("]");
        (await File.ReadAllTextAsync(csv, TestContext.Current.CancellationToken)).Should().Be($"_id{Environment.NewLine}1{Environment.NewLine}");
        Directory.GetFiles(Path.GetDirectoryName(json)!, "*.tmp").Should().BeEmpty();
    }

    [Fact]
    public async Task A_failed_export_leaves_the_target_as_it_was()
    {
        var filename = _folder.File("keep.json");
        await File.WriteAllTextAsync(filename, "keep", TestContext.Current.CancellationToken);

        var export = () => new TransferRunner(_database).ExportAsync(ExportSource.FromQuery("SELECT $ FROM orders WHERE"), filename, Json);

        await export.Should().ThrowAsync<LiteException>();
        (await File.ReadAllTextAsync(filename, TestContext.Current.CancellationToken)).Should().Be("keep");
        Directory.GetFiles(Path.GetDirectoryName(filename)!, "*.tmp").Should().BeEmpty();
    }

    [Theory]
    [InlineData(TransferFormat.Json, "[]")]
    [InlineData(TransferFormat.Csv, "")]
    public async Task An_empty_result_gives_a_valid_empty_file(TransferFormat format, string text)
    {
        await Seed("source", new BsonDocument { ["_id"] = 1 });
        var options = new TransferOptions(format);
        var filename = _folder.File("empty" + format.Extension());
        var runner = new TransferRunner(_database);

        var exported = await runner.ExportAsync(ExportSource.FromQuery("SELECT $ FROM source WHERE _id = 2"), filename, options);
        var imported = await runner.ImportAsync(filename, "copy", options);

        exported.Should().Be(0);
        imported.Should().Be(0);
        (await File.ReadAllTextAsync(filename, TestContext.Current.CancellationToken)).Should().Be(text);
    }

    [Fact]
    public async Task A_query_with_more_than_a_thousand_rows_exports_in_full()
    {
        await Seed("many", [.. Enumerable.Range(1, 2500).Select(i => new BsonDocument { ["_id"] = i, ["even"] = i % 2 == 0 })]);
        var filename = _folder.File("many.json");
        var runner = new TransferRunner(_database);

        var exported = await runner.ExportAsync(ExportSource.FromQuery("SELECT $ FROM many WHERE even = true;"), filename, Json);
        var imported = await runner.ImportAsync(filename, "copy", Json);

        exported.Should().Be(1250);
        imported.Should().Be(1250);
        (await All("copy")).Select(doc => doc["_id"].AsInt32).Should().Equal(Enumerable.Range(1, 1250).Select(i => i * 2));
    }

    [Theory]
    [InlineData(ConnectionType.Direct)]
    [InlineData(ConnectionType.Shared)]
    public async Task A_read_only_database_exports_and_refuses_imports(ConnectionType connection)
    {
        await Seed("source", new BsonDocument { ["_id"] = 1, ["a"] = "x" });
        await _database.CloseAsync();
        await using var readOnly = await Open(connection, readOnly: true);
        var filename = _folder.File("ro.json");
        var runner = new TransferRunner(readOnly);

        var exported = await runner.ExportAsync(ExportSource.FromCollection("source"), filename, Json);
        var import = () => runner.ImportAsync(filename, "copy", Json);

        exported.Should().Be(1);
        await import.Should().ThrowAsync<InvalidOperationException>().WithMessage("*read-only*");
        (await readOnly.GetCollectionsAsync()).User.Should().Equal("source");
    }

    [Fact]
    public async Task A_shared_connection_runs_on_its_default_worker()
    {
        await Seed("source", new BsonDocument { ["_id"] = 1 });
        await _database.CloseAsync();
        await using var shared = await Open(ConnectionType.Shared);
        var filename = _folder.File("shared.json");
        var runner = new TransferRunner(shared);

        await runner.ExportAsync(ExportSource.FromCollection("source"), filename, Json);
        var imported = await runner.ImportAsync(filename, "copy", Json);

        imported.Should().Be(1);
        shared.Worker.IsRunning.Should().BeTrue();
    }

    [Theory]
    [InlineData(ConnectionType.Direct)]
    [InlineData(ConnectionType.Shared)]
    public async Task A_duplicate_id_rolls_the_whole_import_back(ConnectionType connection)
    {
        await Seed("target", new BsonDocument { ["_id"] = 3, ["kept"] = true });
        await _database.CloseAsync();
        _database = await Open(connection);
        var filename = _folder.File("dupes.json");
        await File.WriteAllTextAsync(filename, """[{"_id": 1}, {"_id": 2}, {"_id": 3}, {"_id": 4}]""", TestContext.Current.CancellationToken);

        var import = () => new TransferRunner(_database).ImportAsync(filename, "target", Json);

        (await import.Should().ThrowAsync<LiteException>()).Which.ErrorCode.Should().Be(LiteException.INDEX_DUPLICATE_KEY);
        (await All("target")).Should().Equal(new BsonDocument { ["_id"] = 3, ["kept"] = true });
    }

    [Fact]
    public async Task Import_into_a_new_collection_gives_objectid_ids()
    {
        var filename = _folder.File("no-ids.csv");
        await File.WriteAllTextAsync(filename, "a\n1\n2\n", TestContext.Current.CancellationToken);

        await new TransferRunner(_database).ImportAsync(filename, "fresh", Csv);

        (await All("fresh")).Should().HaveCount(2).And.OnlyContain(doc => doc["_id"].IsObjectId);
    }

    private static BsonDocument AsStrings(BsonDocument document)
    {
        var strings = new BsonDocument();
        foreach (var (key, value) in document)
        {
            strings[key] = value.IsString ? value.AsString : value.ToString();
        }

        return strings;
    }

    [Fact]
    public async Task An_export_to_the_open_database_or_its_files_is_refused_and_writes_nothing()
    {
        await Seed("source", new BsonDocument { ["_id"] = 1, ["a"] = "x" });
        var database = _database.Options.Filename;
        var folder = Path.GetDirectoryName(Path.GetFullPath(database))!;
        var before = ReadShared(database);
        var runner = new TransferRunner(_database);
        var targets = new List<string>
        {
            database,
            Path.GetRelativePath(Environment.CurrentDirectory, database),
            database + Path.DirectorySeparatorChar,
            Path.Combine(folder, "sub", "..", "data.db"),
            Path.Combine(folder, "data-log.db"),
        };
        if (OperatingSystem.IsWindows() || OperatingSystem.IsMacOS())
        {
            targets.Add(Path.Combine(folder, "DATA.DB"));
        }

        foreach (var target in targets)
        {
            var collection = () => runner.ExportAsync(ExportSource.FromCollection("source"), target, Json);
            var query = () => runner.ExportAsync(ExportSource.FromQuery("SELECT $ FROM source"), target, Csv);

            await collection.Should().ThrowAsync<InvalidOperationException>().WithMessage(FilePaths.DatabaseFileMessage);
            await query.Should().ThrowAsync<InvalidOperationException>().WithMessage(FilePaths.DatabaseFileMessage);
        }

        ReadShared(database).Should().Equal(before);
        (await All("source")).Should().ContainSingle();
        Directory.GetFiles(folder, ".ex-*").Should().BeEmpty("no export started");
    }

    [Fact]
    public async Task An_export_through_a_symbolic_link_to_the_open_database_is_refused()
    {
        await Seed("source", new BsonDocument { ["_id"] = 1, ["a"] = "x" });
        var database = _database.Options.Filename;
        var link = _folder.File("alias.json");
        try
        {
            File.CreateSymbolicLink(link, database);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Windows needs developer mode or elevation to create a symbolic link.
            Assert.Skip($"Symbolic links can't be created here: {ex.Message}");
        }

        var before = ReadShared(database);

        var export = () => new TransferRunner(_database).ExportAsync(ExportSource.FromCollection("source"), link, Json);

        await export.Should().ThrowAsync<InvalidOperationException>().WithMessage(FilePaths.DatabaseFileMessage);
        ReadShared(database).Should().Equal(before);
        new FileInfo(link).LinkTarget.Should().NotBeNull("the link was not replaced");
        (await All("source")).Should().ContainSingle();
    }

    [Fact]
    public async Task An_export_onto_another_open_database_or_its_log_file_is_refused()
    {
        await Seed("source", new BsonDocument { ["_id"] = 1, ["a"] = "x" });
        var other = _folder.CreateDatabase("other.db", null, "items");
        var runner = new TransferRunner(_database);
        await using (var second = new DatabaseService(new ConnectionOptions(other)))
        {
            await second.OpenAsync();
            var before = ReadShared(other);

            foreach (var target in new[] { other, _folder.File("other-log.db"), _folder.File("other-tmp.db") })
            {
                var collection = () => runner.ExportAsync(ExportSource.FromCollection("source"), target, Json);
                var query = () => runner.ExportAsync(ExportSource.FromQuery("SELECT $ FROM source"), target, Csv);

                await collection.Should().ThrowAsync<InvalidOperationException>().WithMessage(FilePaths.DatabaseFileMessage);
                await query.Should().ThrowAsync<InvalidOperationException>().WithMessage(FilePaths.DatabaseFileMessage);
            }

            ReadShared(other).Should().Equal(before);
            (await second.Worker.RunAsync(database => database.GetCollection("items").Count())).Should().Be(1);
        }

        // Once that database is closed, its file is an ordinary target again.
        (await runner.ExportAsync(ExportSource.FromCollection("source"), _folder.File("other-log.db"), Json)).Should().Be(1);
    }

    /// <summary>The file's bytes, read while the engine has it open.</summary>
    private static byte[] ReadShared(string filename)
    {
        using var stream = new FileStream(filename, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }

    private static string Serialize(BsonDocument document) => LiteDB.JsonSerializer.Serialize(document);

    private async Task<DatabaseService> Open(ConnectionType connection, bool readOnly = false)
    {
        var service = new DatabaseService(new ConnectionOptions(_folder.File("data.db")) { Connection = connection, ReadOnly = readOnly });
        await service.OpenAsync();
        return service;
    }

    private Task Seed(string collection, params BsonDocument[] documents) =>
        _database.Worker.RunAsync(database => database.GetCollection(collection).Insert(documents));

    private Task<List<BsonDocument>> All(string collection) =>
        _database.IsOpen
            ? _database.Worker.RunAsync(database => database.GetCollection(collection).FindAll().ToList())
            : throw new InvalidOperationException("The test database is closed.");
}
