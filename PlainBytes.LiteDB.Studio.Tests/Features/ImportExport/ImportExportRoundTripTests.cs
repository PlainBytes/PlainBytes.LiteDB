using AwesomeAssertions;
using PlainBytes.LiteDB.Studio.Features.ImportExport;
using PlainBytes.LiteDB.Studio.Services;
using PlainBytes.LiteDB.Studio.Tests.Services;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Features.ImportExport;

/// <summary>Exports through the export dialog and imports through the import dialog, end to end, over a real temporary database.</summary>
public sealed class ImportExportRoundTripTests : IAsyncLifetime
{
    private readonly TempFolder _folder = new();
    private readonly ExportViewModelTests.FakePicker _picker = new();
    private DatabaseService _database = null!;

    public async ValueTask InitializeAsync()
    {
        _database = new DatabaseService(new ConnectionOptions(_folder.File("data.db")));
        await _database.OpenAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await _database.DisposeAsync();
        _folder.Dispose();
    }

    [Fact]
    public async Task A_json_round_trip_gives_equal_documents()
    {
        await Seed(
            new BsonDocument
            {
                ["_id"] = ObjectId.NewObjectId(),
                ["min"] = BsonValue.MinValue,
                ["max"] = BsonValue.MaxValue,
                ["null"] = BsonValue.Null,
                ["int"] = 42,
                ["long"] = 5_000_000_000L,
                ["double"] = 3.141592653,
                ["decimal"] = 12.345m,
                ["string"] = "quote \" backslash \\ line\nbreak ünï",
                ["document"] = new BsonDocument { ["nested"] = new BsonArray { 1, "two" } },
                ["binary"] = new byte[] { 1, 2, 3 },
                ["guid"] = Guid.NewGuid(),
                ["bool"] = true,
                ["date"] = new DateTime(2025, 6, 1, 12, 30, 15, 250, DateTimeKind.Utc),
            },
            new BsonDocument { ["_id"] = 7, ["other"] = "shape" });
        var filename = _folder.File("source.json");

        var exported = await Export(TransferFormat.Json, filename, pretty: true);
        var imported = await Import(filename, "copy", csv: false);

        exported.Should().Be(2);
        imported.Should().Be(2);
        var source = await All("source");
        var copy = await All("copy");
        copy.Should().Equal(source);
        copy.Select(document => JsonSerializer.Serialize(document)).Should().Equal(source.Select(document => JsonSerializer.Serialize(document)));
    }

    [Fact]
    public async Task A_csv_round_trip_holds_within_the_pinned_limits()
    {
        await Seed(
            new BsonDocument { ["_id"] = 1, ["name"] = "Ann", ["city"] = "Oslo, NO", ["age"] = 31, ["tags"] = new BsonArray { "a" } },
            new BsonDocument { ["_id"] = 2, ["name"] = "Bob", ["city"] = "", ["age"] = 42.5 },
            new BsonDocument { ["_id"] = 3, ["name"] = "Cé", ["city"] = "Lyon", ["age"] = BsonValue.Null, ["extra"] = "dropped" });
        var filename = _folder.File("source.csv");

        var exported = await Export(TransferFormat.Csv, filename, pretty: false);
        var imported = await Import(filename, "copy", csv: true);

        exported.Should().Be(3);
        imported.Should().Be(3);
        (await All("copy")).Should().Equal(
            new BsonDocument { ["_id"] = "1", ["name"] = "Ann", ["city"] = "Oslo, NO", ["age"] = "31", ["tags"] = "null" },
            new BsonDocument { ["_id"] = "2", ["name"] = "Bob", ["city"] = "", ["age"] = "42.5", ["tags"] = "null" },
            new BsonDocument { ["_id"] = "3", ["name"] = "Cé", ["city"] = "Lyon", ["age"] = "null", ["tags"] = "null" });
    }

    private async Task<int> Export(TransferFormat format, string filename, bool pretty)
    {
        var export = new ExportViewModel(_database, ExportSource.FromCollection("source"), "source", _picker, _ => Task.FromResult(true))
        {
            Format = format,
            Filename = filename,
            Pretty = pretty,
        };

        await export.ExportCommand.ExecuteAsync(null);

        export.Error.Should().BeNull();
        return export.Exported!.Value;
    }

    private async Task<int> Import(string filename, string collection, bool csv)
    {
        var import = new ImportViewModel(_database, _picker);
        await import.LoadAsync();
        import.Filename = filename;
        import.Format.Should().Be(csv ? TransferFormat.Csv : TransferFormat.Json, "the format comes from the extension");
        import.NewCollectionName = collection;

        await import.PreviewCommand.ExecuteAsync(null);
        import.Error.Should().BeNull();
        var preview = import.Preview.Values.ToList();

        await import.ImportCommand.ExecuteAsync(null);

        import.Error.Should().BeNull();
        if (!csv)
        {
            preview.Should().Equal((await All(collection)).Select(document => (BsonValue)document), "the preview reads what the import inserts");
        }

        return import.Imported!.Value;
    }

    private Task Seed(params BsonDocument[] documents) =>
        _database.Worker.RunAsync(database => database.GetCollection("source").Insert(documents));

    private Task<List<BsonDocument>> All(string collection) =>
        _database.Worker.RunAsync(database => database.GetCollection(collection).FindAll().ToList());
}
