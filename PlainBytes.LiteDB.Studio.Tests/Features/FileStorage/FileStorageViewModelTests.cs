using AwesomeAssertions;
using PlainBytes.LiteDB.Studio.Features.FileStorage;
using PlainBytes.LiteDB.Studio.Services;
using PlainBytes.LiteDB.Studio.Shell;
using PlainBytes.LiteDB.Studio.Tests.Services;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Features.FileStorage;

public sealed class FileStorageViewModelTests : IDisposable
{
    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public async Task Loading_lists_the_files_with_their_columns_count_and_total_size()
    {
        var file = _folder.File("files.db");
        using (var database = new LiteDatabase(file))
        {
            var storage = database.GetStorage<string>("photos_files", "photos_chunks");
            storage.Upload("a", "a.png", new MemoryStream(new byte[1024 * 1024]), new BsonDocument { ["camera"] = "x" });
            storage.Upload("b", "b.txt", new MemoryStream(new byte[300 * 1024]));
            storage.Upload("c", "c.bin", new MemoryStream());
        }

        await using var service = await OpenAsync(file);
        var tab = new FileStorageViewModel(service, FileStorageName.FromPrefix("photos"));

        await tab.LoadAsync();

        tab.Should().BeAssignableTo<IDatabaseDocument>().Which.Database.Should().BeSameAs(service);
        tab.Title.Should().Be("photos_files");
        tab.IsLoaded.Should().BeTrue();
        tab.Error.Should().BeNull();
        tab.Files.Select(info => info.Id.AsString).Should().Equal("a", "b", "c");
        tab.Results.Columns.Should().Equal("_id", "filename", "mimeType", "length", "chunks", "uploadDate", "metadata");
        tab.Results.CountText.Should().Be("3 files · 1.3 MB");

        var first = tab.Results.Values[0].AsDocument;
        first["_id"].AsString.Should().Be("a");
        first["filename"].AsString.Should().Be("a.png");
        first["mimeType"].AsString.Should().Be("image/png");
        first["length"].AsInt64.Should().Be(1024 * 1024);
        first["chunks"].AsInt32.Should().BeGreaterThan(0);
        first["uploadDate"].IsDateTime.Should().BeTrue();
        first["metadata"].AsDocument["camera"].AsString.Should().Be("x");
    }

    [Fact]
    public async Task A_storage_without_collections_loads_empty()
    {
        await using var service = await OpenAsync(_folder.File("empty.db"));
        var tab = new FileStorageViewModel(service, FileStorageName.Default);

        await tab.LoadAsync();

        tab.Title.Should().Be("_files");
        tab.IsLoaded.Should().BeTrue();
        tab.Results.Count.Should().Be(0);
        tab.Results.Columns.Should().Equal(FileStorageViewModel.Columns);
        tab.Results.CountText.Should().Be("No files");
    }

    [Fact]
    public async Task A_failed_load_shows_an_error_in_words()
    {
        var service = await OpenAsync(_folder.File("closed.db"));
        await service.CloseAsync();
        var tab = new FileStorageViewModel(service, FileStorageName.Default);

        await tab.LoadAsync();

        tab.HasError.Should().BeTrue();
        tab.IsLoaded.Should().BeFalse();
        tab.IsLoading.Should().BeFalse();
        tab.Error.Should().StartWith("The files of _files could not be loaded.");
        tab.Results.Count.Should().Be(0);
    }

    [Fact]
    public async Task The_load_runs_on_the_database_worker_and_shows_its_state()
    {
        await using var service = await OpenAsync(_folder.File("files.db"));
        var tab = new FileStorageViewModel(service, FileStorageName.Default);
        using var gate = new ManualResetEventSlim();
        var blocker = service.Worker.RunAsync(() => gate.Wait());
        try
        {
            var loading = tab.LoadAsync();

            tab.IsLoading.Should().BeTrue();
            tab.IsLoaded.Should().BeFalse();
            loading.IsCompleted.Should().BeFalse();

            gate.Set();
            await loading;
            tab.IsLoaded.Should().BeTrue();
        }
        finally
        {
            gate.Set();
            await blocker;
        }
    }

    [Fact]
    public async Task Loading_reads_the_collation_so_a_later_change_does_not_wait_for_it()
    {
        await using var service = await OpenAsync(_folder.File("files.db"));
        // Uploaded past the store, which would read the collation itself.
        await service.Worker.RunAsync(database => database.GetStorage<string>().Upload("a", "a.txt", new MemoryStream("hello"u8.ToArray())));
        var tab = new FileStorageViewModel(service, FileStorageName.Default);
        await tab.LoadAsync();

        using var gate = new ManualResetEventSlim();
        var blocker = service.Worker.RunAsync(() => gate.Wait());
        try
        {
            // The first delete claims the file at once, behind the busy worker, so the second is refused at once.
            var first = tab.Store.DeleteAsync("a");
            var second = tab.Store.DeleteAsync("a");

            second.IsFaulted.Should().BeTrue();
            second.Exception!.InnerException.Should().BeOfType<InvalidOperationException>();
            first.IsCompleted.Should().BeFalse();

            gate.Set();
            (await first).Should().BeTrue();
        }
        finally
        {
            gate.Set();
            await blocker;
        }
    }

    [Theory]
    [InlineData(0, "0 B")]
    [InlineData(1023, "1023 B")]
    [InlineData(1024, "1.0 KB")]
    [InlineData(1536, "1.5 KB")]
    [InlineData(13_002_342, "12.4 MB")]
    [InlineData(5L * 1024 * 1024 * 1024, "5.0 GB")]
    // At each unit boundary the unit is chosen after rounding, so no size shows as 1024.0 of a unit.
    [InlineData(1_048_524, "1023.9 KB")]
    [InlineData(1_048_525, "1.0 MB")]
    [InlineData(1_048_575, "1.0 MB")]
    [InlineData(1_048_576, "1.0 MB")]
    [InlineData(1_073_689_395, "1023.9 MB")]
    [InlineData(1_073_689_396, "1.0 GB")]
    [InlineData(1_073_741_823, "1.0 GB")]
    [InlineData(1_099_457_940_684, "1023.9 GB")]
    [InlineData(1_099_457_940_685, "1.0 TB")]
    [InlineData(1_099_511_627_775, "1.0 TB")]
    [InlineData(1_125_899_906_842_623, "1.0 PB")]
    [InlineData(long.MaxValue, "8192.0 PB")]
    public void Sizes_show_in_units_of_1024(long bytes, string expected)
    {
        FileStorageViewModel.FormatSize(bytes).Should().Be(expected);
    }

    [Fact]
    public async Task One_file_shows_in_the_singular()
    {
        await using var service = await OpenAsync(_folder.File("files.db"));
        var tab = new FileStorageViewModel(service, FileStorageName.Default);
        await tab.Store.UploadAsync("a", "a.txt", new MemoryStream("hello"u8.ToArray()), stop: TestContext.Current.CancellationToken);

        await tab.LoadAsync();

        tab.Results.CountText.Should().Be("1 file · 5 B");
    }

    private static async Task<DatabaseService> OpenAsync(string file)
    {
        var database = new DatabaseService(new ConnectionOptions(file));
        await database.OpenAsync();
        return database;
    }
}
