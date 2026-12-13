using System.Diagnostics;
using System.Runtime.Versioning;
using AwesomeAssertions;
using PlainBytes.LiteDB.Studio.Features.ImportExport;
using PlainBytes.LiteDB.Studio.Services;
using PlainBytes.LiteDB.Studio.Tests.Services;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Features.ImportExport;

public sealed class ImportViewModelTests : IAsyncLifetime
{
    private readonly TempFolder _folder = new();
    private readonly ExportViewModelTests.FakePicker _picker = new();
    private DatabaseService _database = null!;
    private int _refreshed;

    public async ValueTask InitializeAsync() => _database = await Open(ConnectionType.Direct);

    public async ValueTask DisposeAsync()
    {
        await _database.DisposeAsync();
        _folder.Dispose();
    }

    [Fact]
    public void It_starts_with_json_into_a_new_collection_and_no_file()
    {
        var viewModel = Create();

        viewModel.Format.Should().Be(TransferFormat.Json);
        viewModel.IsNewCollection.Should().BeTrue();
        viewModel.NewCollectionName.Should().BeEmpty();
        viewModel.FileText.Should().Be("No file chosen");
        viewModel.FirstLineHasNames.Should().BeTrue();
        viewModel.HasFieldNames.Should().BeFalse();
        viewModel.Encoding.Should().Be("utf-8");
        viewModel.HasPreview.Should().BeFalse();
        viewModel.CloseText.Should().Be("Cancel");

        var onCollection = new ImportViewModel(_database, _picker, "orders");
        onCollection.IsExistingCollection.Should().BeTrue();
        onCollection.ExistingCollection.Should().Be("orders");
    }

    [Fact]
    public async Task Load_reads_the_user_collections()
    {
        await Seed("people", 1);
        await Seed("orders", 1);
        var viewModel = Create();

        await viewModel.LoadAsync();

        viewModel.Collections.Should().Equal("orders", "people");
    }

    [Theory]
    [InlineData("people.csv", TransferFormat.Csv, "people")]
    [InlineData("people.JSON", TransferFormat.Json, "people")]
    [InlineData("2024 data.csv", TransferFormat.Csv, "_2024_data")]
    public async Task A_picked_file_sets_the_format_from_its_extension_and_names_a_new_collection(string name, TransferFormat format, string collection)
    {
        var viewModel = Create();
        viewModel.Format = format == TransferFormat.Json ? TransferFormat.Csv : TransferFormat.Json;
        _picker.Answer = _folder.File(name);

        await viewModel.BrowseCommand.ExecuteAsync(null);

        viewModel.Filename.Should().Be(_folder.File(name));
        viewModel.Format.Should().Be(format);
        viewModel.NewCollectionName.Should().Be(collection);
    }

    [Fact]
    public void The_file_shows_by_its_name()
    {
        var viewModel = Create();

        viewModel.Filename = _folder.File("suppliers.csv");

        viewModel.FileText.Should().Be("suppliers.csv");
        viewModel.Filename.Should().Be(_folder.File("suppliers.csv"), "the full path is still the one read");
    }

    [Fact]
    public void Another_extension_keeps_the_format_chosen()
    {
        var viewModel = Create();
        viewModel.IsCsv = true;

        viewModel.Filename = _folder.File("data.txt");

        viewModel.Format.Should().Be(TransferFormat.Csv);
    }

    [Fact]
    public void Check_file_refuses_anything_but_an_existing_non_empty_regular_file()
    {
        var empty = _folder.File("empty.json");
        File.WriteAllText(empty, string.Empty);
        var full = _folder.File("full.json");
        File.WriteAllText(full, "[]");

        ImportViewModel.CheckFile(_folder.File("missing.json")).Should().Be("missing.json doesn't exist or isn't a file.");
        ImportViewModel.CheckFile(Path.GetDirectoryName(full)!).Should().EndWith("doesn't exist or isn't a file.");
        ImportViewModel.CheckFile(empty).Should().Be("empty.json is empty, or isn't a regular file, such as a pipe or a device.");
        ImportViewModel.CheckFile(full).Should().BeNull();
    }

    [Fact]
    [UnsupportedOSPlatform("windows")]
    public async Task A_pipe_or_a_device_is_refused_before_the_worker_opens_it()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Unix pipes and devices.");
        var fifo = _folder.File("pipe.json");
        using (var mkfifo = Process.Start("mkfifo", fifo))
        {
            await mkfifo.WaitForExitAsync(TestContext.Current.CancellationToken);
        }

        ImportViewModel.CheckFile(fifo).Should().Be("pipe.json is empty, or isn't a regular file, such as a pipe or a device.");
        ImportViewModel.CheckFile("/dev/zero").Should().NotBeNull();

        var link = _folder.File("link.json");
        File.CreateSymbolicLink(link, fifo);
        ImportViewModel.CheckFile(link).Should().NotBeNull();

        var viewModel = Create();
        viewModel.Filename = fifo;
        var preview = viewModel.PreviewCommand.ExecuteAsync(null);
        (await Task.WhenAny(preview, Task.Delay(TimeSpan.FromSeconds(20), TestContext.Current.CancellationToken))).Should().BeSameAs(preview);
        viewModel.Error.Should().Be("pipe.json is empty, or isn't a regular file, such as a pipe or a device.");
    }

    [Fact]
    public void A_link_to_a_regular_file_is_accepted()
    {
        var target = _folder.File("target.json");
        File.WriteAllText(target, "[]");
        var link = _folder.File("link.json");
        File.CreateSymbolicLink(link, target);

        ImportViewModel.CheckFile(link).Should().BeNull();
    }

    [Fact]
    public async Task Preview_shows_the_first_hundred_documents_and_writes_nothing()
    {
        var filename = await WriteJson("many.json", 150);
        var viewModel = Create();
        viewModel.Filename = filename;

        await viewModel.PreviewCommand.ExecuteAsync(null);

        viewModel.Error.Should().BeNull();
        viewModel.HasPreview.Should().BeTrue();
        viewModel.Preview.Count.Should().Be(ImportViewModel.PreviewLimit);
        viewModel.Preview.CountText.Should().Be("The first 100 documents of the file");
        viewModel.Preview.Values[0]["_id"].AsInt32.Should().Be(1);
        viewModel.IsBusy.Should().BeFalse();
        (await _database.GetCollectionsAsync()).User.Should().BeEmpty();
    }

    [Fact]
    public async Task Preview_reads_csv_with_the_import_options_and_keeps_the_last_row()
    {
        var filename = _folder.File("rows.csv");
        await File.WriteAllTextAsync(filename, "1;Ann\n2;Bob", TestContext.Current.CancellationToken);
        var viewModel = Create();
        viewModel.Filename = filename;
        viewModel.Delimiter = ImportViewModel.Delimiters.Single(choice => choice.Value == ';');
        viewModel.FirstLineHasNames = false;
        viewModel.FieldNames = "id, name";

        await viewModel.PreviewCommand.ExecuteAsync(null);

        viewModel.Error.Should().BeNull();
        viewModel.Preview.CountText.Should().Be("2 documents in the file");
        viewModel.Preview.Values.Should().Equal(
            new BsonDocument { ["id"] = "1", ["name"] = "Ann" },
            new BsonDocument { ["id"] = "2", ["name"] = "Bob" });
        Directory.GetFiles(Path.GetDirectoryName(filename)!, "*.tmp").Should().BeEmpty();
    }

    [Fact]
    public async Task A_file_of_exactly_the_limit_does_not_claim_to_be_longer()
    {
        var viewModel = Create();
        viewModel.Filename = await WriteJson("hundred.json", ImportViewModel.PreviewLimit);

        await viewModel.PreviewCommand.ExecuteAsync(null);

        viewModel.Preview.Count.Should().Be(100);
        viewModel.Preview.CountText.Should().Be("100 documents in the file");

        viewModel.Filename = await WriteJson("more.json", ImportViewModel.PreviewLimit + 1);
        await viewModel.PreviewCommand.ExecuteAsync(null);

        viewModel.Preview.Count.Should().Be(100);
        viewModel.Preview.CountText.Should().Be("The first 100 documents of the file");
    }

    [Theory]
    [InlineData("format")]
    [InlineData("encoding")]
    [InlineData("delimiter")]
    [InlineData("header")]
    [InlineData("fields")]
    [InlineData("file")]
    public async Task Changing_an_option_the_import_uses_clears_the_preview(string option)
    {
        var filename = _folder.File("rows.csv");
        await File.WriteAllTextAsync(filename, "a,b\n1,2\n", TestContext.Current.CancellationToken);
        var viewModel = Create();
        viewModel.Filename = filename;
        await viewModel.PreviewCommand.ExecuteAsync(null);
        viewModel.HasPreview.Should().BeTrue();

        switch (option)
        {
            case "format": viewModel.IsJson = true; break;
            case "encoding": viewModel.Encoding = "utf-16"; break;
            case "delimiter": viewModel.Delimiter = ImportViewModel.Delimiters[1]; break;
            case "header": viewModel.FirstLineHasNames = false; break;
            case "fields": viewModel.FieldNames = "x, y"; break;
            case "file": viewModel.Filename = _folder.File("other.csv"); break;
        }

        viewModel.HasPreview.Should().BeFalse(option);
        viewModel.Preview.Count.Should().Be(0, option);
    }

    [Fact]
    public async Task The_new_collection_name_follows_the_file_unless_the_user_typed_one()
    {
        var viewModel = Create();

        viewModel.Filename = _folder.File("people.json");
        viewModel.NewCollectionName.Should().Be("people");
        viewModel.Filename = _folder.File("orders.json");
        viewModel.NewCollectionName.Should().Be("orders");

        viewModel.NewCollectionName = "mine";
        viewModel.Filename = _folder.File("other.json");
        viewModel.NewCollectionName.Should().Be("mine");

        viewModel.NewCollectionName = string.Empty;
        viewModel.Filename = _folder.File("last.json");
        viewModel.NewCollectionName.Should().Be("last");
        await Task.CompletedTask;
    }

    [Fact]
    public async Task A_field_named_twice_shows_why()
    {
        var viewModel = Create();
        viewModel.Filename = await WriteJson("x.csv", 1);
        viewModel.FirstLineHasNames = false;
        viewModel.FieldNames = "a, b, A";

        await viewModel.PreviewCommand.ExecuteAsync(null);

        viewModel.Error.Should().Be("The field name a is there more than once. Give each column its own name.");
    }

    [Fact]
    public async Task A_missing_field_name_shows_why()
    {
        var viewModel = Create();
        viewModel.Filename = await WriteJson("x.csv", 1);
        viewModel.FirstLineHasNames = false;
        viewModel.FieldNames = "a,,b";

        await viewModel.PreviewCommand.ExecuteAsync(null);

        viewModel.Error.Should().Be("Name every field, or read the names from the first line.");
    }

    [Fact]
    public async Task A_file_that_is_not_json_shows_the_engines_message()
    {
        var filename = _folder.File("broken.json");
        await File.WriteAllTextAsync(filename, "[{\"a\": ", TestContext.Current.CancellationToken);
        var viewModel = Create();
        viewModel.Filename = filename;

        await viewModel.PreviewCommand.ExecuteAsync(null);
        viewModel.Error.Should().StartWith("The file could not be read. ");

        viewModel.NewCollectionName = "broken";
        await viewModel.ImportCommand.ExecuteAsync(null);
        viewModel.Error.Should().StartWith("The import failed. ");
        (await _database.GetCollectionsAsync()).User.Should().BeEmpty();
    }

    [Fact]
    public async Task Import_into_a_new_collection_says_how_many_and_refreshes()
    {
        var viewModel = Create();
        viewModel.Filename = await WriteJson("people.json", 1234);

        await viewModel.ImportCommand.ExecuteAsync(null);

        viewModel.Error.Should().BeNull();
        viewModel.Imported.Should().Be(1234);
        viewModel.ResultText.Should().Be("Imported 1,234 documents into people.");
        viewModel.CloseText.Should().Be("Close");
        _refreshed.Should().Be(1);
        viewModel.Collections.Should().Equal("people");
        (await Count("people")).Should().Be(1234);

        await viewModel.ImportCommand.ExecuteAsync(null);
        viewModel.Error.Should().Be("A collection named people already exists. Choose it under Existing collection to add to it.");
        (await Count("people")).Should().Be(1234);
    }

    [Fact]
    public async Task Import_into_an_existing_collection_adds_to_it()
    {
        await Seed("people", 1);
        var viewModel = new ImportViewModel(_database, _picker, "people", Refresh);
        var filename = _folder.File("more.csv");
        await File.WriteAllTextAsync(filename, "name\nAnn\nBob", TestContext.Current.CancellationToken);
        viewModel.Filename = filename;

        await viewModel.ImportCommand.ExecuteAsync(null);

        viewModel.ResultText.Should().Be("Imported 2 documents into people.");
        (await Count("people")).Should().Be(3);
    }

    [Theory]
    [InlineData("", ImportViewModel.NoNameMessage)]
    [InlineData("  ", ImportViewModel.NoNameMessage)]
    [InlineData("$people", ImportViewModel.DollarNameMessage)]
    [InlineData("1people", ImportViewModel.NameCharsMessage)]
    [InlineData("bad name", ImportViewModel.NameCharsMessage)]
    [InlineData("a-b", ImportViewModel.NameCharsMessage)]
    [InlineData("PEOPLE", "A collection named people already exists. Choose it under Existing collection to add to it.")]
    public async Task A_new_collection_name_follows_the_engines_rule_and_is_not_taken(string name, string message)
    {
        await Seed("people", 1);
        var viewModel = Create();
        await viewModel.LoadAsync();
        viewModel.Filename = await WriteJson("x.json", 1);
        viewModel.NewCollectionName = name;

        await viewModel.ImportCommand.ExecuteAsync(null);

        viewModel.Error.Should().Be(message);
        (await _database.GetCollectionsAsync()).User.Should().Equal("people");
        viewModel.CheckNewName("_ok$1").Should().BeNull();
    }

    [Fact]
    public async Task A_name_taken_since_the_list_was_read_is_refused()
    {
        var viewModel = Create();
        await viewModel.LoadAsync();
        viewModel.Filename = await WriteJson("people.json", 1);
        await Seed("people", 1);

        await viewModel.ImportCommand.ExecuteAsync(null);

        viewModel.Error.Should().Be("A collection named people already exists. Choose it under Existing collection to add to it.");
        (await Count("people")).Should().Be(1);
    }

    [Fact]
    public async Task No_existing_collection_chosen_says_so()
    {
        var viewModel = Create();
        viewModel.Filename = await WriteJson("x.json", 1);
        viewModel.IsExistingCollection = true;

        await viewModel.ImportCommand.ExecuteAsync(null);

        viewModel.Error.Should().Be(ImportViewModel.NoCollectionMessage);
    }

    [Fact]
    public async Task A_duplicate_id_imports_nothing_and_says_why()
    {
        await Seed("people", 3);
        var viewModel = new ImportViewModel(_database, _picker, "people", Refresh);
        viewModel.Filename = await WriteJson("dupes.json", 5);

        await viewModel.ImportCommand.ExecuteAsync(null);

        viewModel.Error.Should().StartWith("The import failed. ").And.Contain("duplicate");
        viewModel.HasResultText.Should().BeFalse();
        _refreshed.Should().Be(0);
        (await Count("people")).Should().Be(3);
    }

    [Fact]
    public async Task A_read_only_database_refuses_the_import_in_words()
    {
        await Seed("people", 1);
        await _database.CloseAsync();
        _database = await Open(ConnectionType.Direct, readOnly: true);
        var viewModel = Create();
        viewModel.Filename = await WriteJson("x.json", 1);
        viewModel.NewCollectionName = "copy";

        await viewModel.ImportCommand.ExecuteAsync(null);

        viewModel.Error.Should().Be("The import failed. The database is open read-only, so nothing can be imported into it.");
        (await _database.GetCollectionsAsync()).User.Should().Equal("people");
    }

    [Fact]
    public async Task A_refresh_that_fails_says_the_documents_were_imported()
    {
        var viewModel = new ImportViewModel(_database, _picker, null, () => throw new InvalidOperationException("The sidebar is gone."));
        viewModel.Filename = await WriteJson("people.json", 1);

        await viewModel.ImportCommand.ExecuteAsync(null);

        viewModel.ResultText.Should().Be("Imported 1 document into people.");
        viewModel.Error.Should().Be("The documents were imported, but the collections could not be read again. The sidebar is gone.");
    }

    [Fact]
    public async Task It_is_busy_with_progress_in_words_and_says_why_it_stays_open()
    {
        await _database.CloseAsync();
        _database = await Open(ConnectionType.Shared);
        var viewModel = Create();
        viewModel.Filename = await WriteJson("people.json", 1);
        using var gate = new ManualResetEventSlim();
        var blocker = _database.Worker.RunAsync(() => gate.Wait());

        var import = viewModel.ImportCommand.ExecuteAsync(null);
        try
        {
            viewModel.IsBusy.Should().BeTrue();
            viewModel.CanEdit.Should().BeFalse();
            viewModel.ProgressText.Should().Be("Importing people.json into people…");
            viewModel.ImportCommand.CanExecute(null).Should().BeFalse();
            viewModel.PreviewCommand.CanExecute(null).Should().BeFalse();
            viewModel.CloseCommand.CanExecute(null).Should().BeFalse();

            viewModel.RefuseClose();
            viewModel.RefuseClose();
            viewModel.ProgressText.Should().Be("Importing people.json into people… The import is still running.");
        }
        finally
        {
            gate.Set();
            await blocker;
            await import;
        }

        viewModel.IsBusy.Should().BeFalse();
        viewModel.HasProgressText.Should().BeFalse();
        viewModel.ResultText.Should().Be("Imported 1 document into people.");
    }

    [Fact]
    public void Describe_counts_in_words()
    {
        ImportViewModel.Describe(0, "people").Should().Be("The file has no documents, so nothing was imported into people.");
        ImportViewModel.Describe(1, "people").Should().Be("Imported 1 document into people.");
        ImportViewModel.Describe(1234, "people").Should().Be("Imported 1,234 documents into people.");
    }

    private ImportViewModel Create() => new(_database, _picker, null, Refresh);

    private Task Refresh()
    {
        _refreshed++;
        return Task.CompletedTask;
    }

    private async Task<DatabaseService> Open(ConnectionType connection, bool readOnly = false)
    {
        var service = new DatabaseService(new ConnectionOptions(_folder.File("data.db")) { Connection = connection, ReadOnly = readOnly });
        await service.OpenAsync();
        return service;
    }

    private async Task<string> WriteJson(string name, int count)
    {
        var filename = _folder.File(name);
        var documents = new BsonArray(Enumerable.Range(1, count).Select(i => new BsonDocument { ["_id"] = i, ["name"] = $"person {i}" }));
        await File.WriteAllTextAsync(filename, JsonSerializer.Serialize(documents), TestContext.Current.CancellationToken);
        return filename;
    }

    private Task Seed(string collection, int count) =>
        _database.Worker.RunAsync(database => database.GetCollection(collection)
            .InsertBulk(Enumerable.Range(1, count).Select(i => new BsonDocument { ["_id"] = i, ["name"] = $"person {i}" })));

    private Task<int> Count(string collection) => _database.Worker.RunAsync(database => database.GetCollection(collection).Count());
}
