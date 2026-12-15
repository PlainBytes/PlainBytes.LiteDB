using System.Security.Cryptography;
using AwesomeAssertions;
using PlainBytes.LiteDB.Studio.Features.FileStorage;
using PlainBytes.LiteDB.Studio.Services;
using PlainBytes.LiteDB.Studio.Tests.Services;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Features.FileStorage;

public sealed class FileStorageStoreTests : IDisposable
{
    private readonly TempFolder _folder = new();

    private static CancellationToken Stop => TestContext.Current.CancellationToken;

    public void Dispose() => _folder.Dispose();

    [Theory]
    [InlineData(ConnectionType.Direct)]
    [InlineData(ConnectionType.Shared)]
    public async Task An_uploaded_file_downloads_byte_identical(ConnectionType connection)
    {
        var data = RandomBytes(1_000_003);
        await using var service = await OpenAsync(_folder.File("files.db"), connection);
        var store = new FileStorageStore(service, FileStorageName.Default);

        var stored = await store.UploadAsync("report.bin", "report.bin", new MemoryStream(data), stop: Stop);
        var target = new MemoryStream();
        await store.DownloadAsync("report.bin", target, stop: Stop);

        stored.Length.Should().Be(data.Length);
        stored.Filename.Should().Be("report.bin");
        SHA256.HashData(target.ToArray()).Should().Equal(SHA256.HashData(data));
        (await store.ListAsync()).Should().ContainSingle().Which.Id.Should().Be(new BsonValue("report.bin"));
    }

    [Fact]
    public async Task Deleting_a_file_removes_its_chunks_and_keeps_the_others()
    {
        await using var service = await OpenAsync(_folder.File("files.db"));
        var store = new FileStorageStore(service, FileStorageName.Default);
        await store.UploadAsync("a", "a.bin", new MemoryStream(RandomBytes(600_000)), stop: Stop);
        await store.UploadAsync("b", "b.bin", new MemoryStream(RandomBytes(600_000)), stop: Stop);
        var chunksBefore = await CountChunksAsync(service, "_chunks", "a");

        (await store.DeleteAsync("a")).Should().BeTrue();

        chunksBefore.Should().BeGreaterThan(1);
        (await CountChunksAsync(service, "_chunks", "a")).Should().Be(0);
        (await CountChunksAsync(service, "_chunks", "b")).Should().BeGreaterThan(1);
        (await store.ListAsync()).Should().ContainSingle().Which.Id.Should().Be(new BsonValue("b"));
        (await store.DeleteAsync("a")).Should().BeFalse();
    }

    [Fact]
    public async Task A_file_with_an_int_id_lists_and_downloads()
    {
        var data = RandomBytes(300_000);
        await using var service = await OpenAsync(_folder.File("files.db"));
        await service.Worker.RunAsync(database => database.GetStorage<int>().Upload(42, "photo.png", new MemoryStream(data)));
        var store = new FileStorageStore(service, FileStorageName.Default);

        var file = (await store.ListAsync()).Should().ContainSingle().Subject;
        var target = new MemoryStream();
        await store.DownloadAsync(file.Id, target, stop: Stop);

        file.Id.Should().Be(new BsonValue(42));
        file.Id.IsInt32.Should().BeTrue();
        file.MimeType.Should().Be("image/png");
        target.ToArray().Should().Equal(data);
    }

    [Fact]
    public async Task An_object_id_works_as_a_file_id()
    {
        var id = ObjectId.NewObjectId();
        await using var service = await OpenAsync(_folder.File("files.db"));
        var store = new FileStorageStore(service, FileStorageName.Default);

        await store.UploadAsync(id, "notes.txt", new MemoryStream("hello"u8.ToArray()), stop: Stop);

        (await store.ListAsync()).Should().ContainSingle().Which.Id.AsObjectId.Should().Be(id);
        (await store.ReadHeadAsync(id, 100)).Should().Equal("hello"u8.ToArray());
    }

    [Fact]
    public async Task A_custom_prefix_uses_its_own_collections()
    {
        var data = RandomBytes(400_000);
        await using var service = await OpenAsync(_folder.File("files.db"));
        var store = new FileStorageStore(service, FileStorageName.FromPrefix("img"));

        await store.UploadAsync("logo", "logo.png", new MemoryStream(data), stop: Stop);
        var target = new MemoryStream();
        await store.DownloadAsync("logo", target, stop: Stop);

        store.Name.Files.Should().Be("img_files");
        store.Name.Chunks.Should().Be("img_chunks");
        target.ToArray().Should().Equal(data);
        (await CountChunksAsync(service, "img_chunks", "logo")).Should().BeGreaterThan(0);
        (await service.GetCollectionsAsync()).User.Should().Equal("img_chunks", "img_files");
        (await new FileStorageStore(service, FileStorageName.Default).ListAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task Detect_finds_every_files_collection_with_its_chunks_ignoring_case()
    {
        var filename = _folder.CreateDatabase("files.db", null, "orders", "_files", "_chunks", "IMG_files", "img_Chunks", "logs_files", "_chunksx");
        await using var service = await OpenAsync(filename);

        var names = FileStorageName.Detect(await service.GetCollectionsAsync());

        names.Should().Equal(
            FileStorageName.Default,
            new FileStorageName("IMG", "IMG_files", "img_Chunks"),
            new FileStorageName("logs", "logs_files", "logs_chunks"));
    }

    [Fact]
    public async Task Detect_finds_a_storage_of_empty_files_without_a_chunks_collection()
    {
        await using var service = await OpenAsync(_folder.File("files.db"));
        var store = new FileStorageStore(service, FileStorageName.FromPrefix("docs"));
        await store.UploadAsync("empty", "empty.txt", new MemoryStream(), stop: Stop);

        var names = FileStorageName.Detect(await service.GetCollectionsAsync());
        var target = new MemoryStream();
        await store.DownloadAsync("empty", target, stop: Stop);

        (await service.GetCollectionsAsync()).User.Should().Equal("docs_files");
        names.Should().Equal(new FileStorageName("docs", "docs_files", "docs_chunks"));
        (await store.ListAsync()).Should().ContainSingle().Which.Length.Should().Be(0);
        target.Length.Should().Be(0);
    }

    [Fact]
    public async Task Uploading_to_an_existing_id_throws_and_keeps_the_original()
    {
        var original = RandomBytes(600_000);
        await using var service = await OpenAsync(_folder.File("files.db"));
        var store = new FileStorageStore(service, FileStorageName.Default);
        await store.UploadAsync("a", "a.bin", new MemoryStream(original), stop: Stop);
        var source = new MemoryStream(RandomBytes(300_000));
        var progress = new ProgressRecorder();

        var upload = () => store.UploadAsync("a", "other.bin", source, progress: progress, stop: Stop);

        (await upload.Should().ThrowAsync<InvalidOperationException>()).Which.Message.Should().Contain("already exists");
        source.Position.Should().Be(0);
        progress.Reports.Should().BeEmpty();
        var target = new MemoryStream();
        await store.DownloadAsync("a", target, stop: Stop);
        target.ToArray().Should().Equal(original);
        (await store.ListAsync()).Should().ContainSingle().Which.Filename.Should().Be("a.bin");
    }

    [Fact]
    public async Task Uploading_with_replace_overwrites_an_existing_file()
    {
        var replacement = RandomBytes(300_000);
        await using var service = await OpenAsync(_folder.File("files.db"));
        var store = new FileStorageStore(service, FileStorageName.Default);
        await store.UploadAsync("a", "a.bin", new MemoryStream(RandomBytes(600_000)), stop: Stop);

        var stored = await store.UploadAsync("a", "other.bin", new MemoryStream(replacement), replace: true, stop: Stop);
        var target = new MemoryStream();
        await store.DownloadAsync("a", target, stop: Stop);

        stored.Filename.Should().Be("other.bin");
        target.ToArray().Should().Equal(replacement);
        (await store.ListAsync()).Should().ContainSingle();
        (await CountChunksAsync(service, "_chunks", "a")).Should().Be(stored.Chunks);
    }

    [Fact]
    public async Task A_failed_clean_up_is_attached_to_the_original_error()
    {
        await using var service = await OpenAsync(_folder.File("files.db"));
        var store = new FileStorageStore(service, FileStorageName.Default);
        await service.Worker.RunAsync(database => database.Timeout = TimeSpan.FromSeconds(1));

        // Another worker holds the write lock on _files, so the clean-up cannot delete the file document.
        // The holder locks only _files, so the chunk delete is never blocked.
        var holder = service.CreateWorker();
        await holder.RunAsync(database =>
        {
            database.BeginTrans();
            database.GetCollection("_files").Insert(new BsonDocument { ["_id"] = "held" });
        });

        using var stop = new CancellationTokenSource();
        var progress = new ProgressRecorder(report =>
        {
            if (report.BytesDone > 0)
            {
                stop.Cancel();
            }
        });

        var upload = () => store.UploadAsync("partial", "partial.bin", new MemoryStream(RandomBytes(3_000_000)), progress: progress, stop: stop.Token);

        OperationCanceledException error;
        try
        {
            error = (await upload.Should().ThrowAsync<OperationCanceledException>()).Which;
        }
        finally
        {
            await Task.Run(holder.Dispose, Stop);
        }

        error.Data[FileStorageStore.CleanupErrorKey].Should().BeOfType<LiteException>();
        (await CountChunksAsync(service, "_chunks", "partial")).Should().Be(0);
        (await store.ListAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task A_second_upload_of_an_id_in_progress_is_refused()
    {
        var data = RandomBytes(1_200_000);
        await using var service = await OpenAsync(_folder.File("files.db"));
        var store = new FileStorageStore(service, FileStorageName.Default);
        var other = new FileStorageStore(service, FileStorageName.Default with { Files = "_FILES" });
        using var source = new GatedStream(data);

        var first = store.UploadAsync("a", "a.bin", source, stop: Stop);
        source.Started.Wait(Stop);
        var second = () => store.UploadAsync("A", "b.bin", new MemoryStream(RandomBytes(10)), stop: Stop);
        var replace = () => other.UploadAsync("a", "b.bin", new MemoryStream(RandomBytes(10)), replace: true, stop: Stop);

        try
        {
            await second.Should().ThrowAsync<InvalidOperationException>().WithMessage("*being uploaded*");
            await replace.Should().ThrowAsync<InvalidOperationException>().WithMessage("*being uploaded*");
        }
        finally
        {
            source.Release.Set();
        }

        await first;
        var target = new MemoryStream();
        await store.DownloadAsync("a", target, stop: Stop);
        SHA256.HashData(target.ToArray()).Should().Equal(SHA256.HashData(data));
        (await store.ListAsync()).Should().ContainSingle();

        await store.UploadAsync("a", "a.bin", new MemoryStream(data), replace: true, stop: Stop);
    }

    [Fact]
    public async Task Deleting_or_changing_a_file_while_it_is_replaced_is_refused()
    {
        var data = RandomBytes(1_200_000);
        await using var service = await OpenAsync(_folder.File("files.db"));
        var store = new FileStorageStore(service, FileStorageName.Default);
        await store.UploadAsync("a", "a.bin", new MemoryStream(RandomBytes(600_000)), stop: Stop);
        using var source = new GatedStream(data);

        var upload = store.UploadAsync("a", "a.bin", source, replace: true, stop: Stop);
        source.Started.Wait(Stop);
        var delete = () => store.DeleteAsync("a");
        var setMetadata = () => store.SetMetadataAsync("a", new BsonDocument { ["x"] = 1 });

        try
        {
            await delete.Should().ThrowAsync<InvalidOperationException>().WithMessage("*being uploaded*");
            await setMetadata.Should().ThrowAsync<InvalidOperationException>().WithMessage("*being uploaded*");
        }
        finally
        {
            source.Release.Set();
        }

        var stored = await upload;
        var target = new MemoryStream();
        await store.DownloadAsync("a", target, stop: Stop);
        SHA256.HashData(target.ToArray()).Should().Equal(SHA256.HashData(data));
        stored.Metadata.Count.Should().Be(0);
        (await CountChunksAsync(service, "_chunks", "a")).Should().Be(stored.Chunks);
        (await store.DeleteAsync("a")).Should().BeTrue();
    }

    [Fact]
    public async Task Upload_and_download_progress_increase_and_end_at_the_total()
    {
        var data = RandomBytes(2_500_000);
        await using var service = await OpenAsync(_folder.File("files.db"));
        var store = new FileStorageStore(service, FileStorageName.Default);
        var upload = new ProgressRecorder();
        var download = new ProgressRecorder();

        await store.UploadAsync("big", "big.bin", new MemoryStream(data), progress: upload, stop: Stop);
        await store.DownloadAsync("big", Stream.Null, download, stop: Stop);

        foreach (var reports in new[] { upload.Reports, download.Reports })
        {
            reports.Count.Should().BeGreaterThan(2);
            reports.Select(report => report.BytesDone).Should().BeInAscendingOrder();
            reports.Should().OnlyContain(report => report.BytesTotal == data.Length);
            reports[^1].Should().Be(new TransferProgress(data.Length, data.Length));
        }
    }

    [Fact]
    public async Task Progress_of_a_stream_of_unknown_length_ends_at_the_bytes_read()
    {
        var data = RandomBytes(1_500_000);
        await using var service = await OpenAsync(_folder.File("files.db"));
        var store = new FileStorageStore(service, FileStorageName.Default);
        var progress = new ProgressRecorder();

        await store.UploadAsync("pipe", "pipe.bin", new UnseekableStream(data), progress: progress, stop: Stop);

        progress.Reports[0].IsTotalKnown.Should().BeFalse();
        progress.Reports[^1].Should().Be(new TransferProgress(data.Length, data.Length));
    }

    [Theory]
    [InlineData(ConnectionType.Direct)]
    [InlineData(ConnectionType.Shared)]
    public async Task A_stopped_upload_leaves_no_file_and_no_chunks(ConnectionType connection)
    {
        await using var service = await OpenAsync(_folder.File("files.db"), connection);
        var store = new FileStorageStore(service, FileStorageName.Default);
        using var stop = new CancellationTokenSource();
        var progress = new ProgressRecorder(report =>
        {
            if (report.BytesDone > 0)
            {
                stop.Cancel();
            }
        });

        var upload = () => store.UploadAsync("partial", "partial.bin", new MemoryStream(RandomBytes(3_000_000)), progress: progress, stop: stop.Token);

        await upload.Should().ThrowAsync<OperationCanceledException>();
        progress.Reports[^1].BytesDone.Should().Be(FileStorageStore.BlockSize);
        (await store.ListAsync()).Should().BeEmpty();
        (await CountChunksAsync(service, "_chunks", "partial")).Should().Be(0);
    }

    [Fact]
    public async Task A_stopped_upload_keeps_the_other_files()
    {
        await using var service = await OpenAsync(_folder.File("files.db"));
        var store = new FileStorageStore(service, FileStorageName.Default);
        await store.UploadAsync("kept", "kept.bin", new MemoryStream(RandomBytes(500_000)), stop: Stop);
        using var stop = new CancellationTokenSource();
        stop.Cancel();

        var upload = () => store.UploadAsync("partial", "partial.bin", new MemoryStream(RandomBytes(500_000)), stop: stop.Token);

        await upload.Should().ThrowAsync<OperationCanceledException>();
        (await store.ListAsync()).Should().ContainSingle().Which.Id.Should().Be(new BsonValue("kept"));
        (await CountChunksAsync(service, "_chunks", "kept")).Should().BeGreaterThan(0);
    }

    [Fact]
    public async Task Transfers_on_a_direct_connection_run_on_their_own_worker()
    {
        await using var service = await OpenAsync(_folder.File("files.db"));
        var store = new FileStorageStore(service, FileStorageName.Default);
        var upload = new ProgressRecorder();
        var download = new ProgressRecorder();

        await store.UploadAsync("a", "a.bin", new MemoryStream(RandomBytes(10)), progress: upload, stop: Stop);
        await store.DownloadAsync("a", Stream.Null, download, stop: Stop);

        foreach (var recorder in new[] { upload, download })
        {
            recorder.ThreadIds.Should().OnlyContain(id => id != service.Worker.ManagedThreadId && id != Environment.CurrentManagedThreadId);
            recorder.ThreadNames.Should().OnlyContain(name => name != null && name.Contains(" #"));
        }

        upload.ThreadIds.Distinct().Should().ContainSingle();
    }

    [Fact]
    public async Task Transfers_on_a_shared_connection_run_on_the_default_worker()
    {
        await using var service = await OpenAsync(_folder.File("files.db"), ConnectionType.Shared);
        var store = new FileStorageStore(service, FileStorageName.Default);
        var upload = new ProgressRecorder();
        var download = new ProgressRecorder();

        await store.UploadAsync("a", "a.bin", new MemoryStream(RandomBytes(10)), progress: upload, stop: Stop);
        await store.DownloadAsync("a", Stream.Null, download, stop: Stop);

        upload.ThreadIds.Concat(download.ThreadIds).Should().OnlyContain(id => id == service.Worker.ManagedThreadId);
    }

    [Fact]
    public async Task A_read_only_database_refuses_writes_before_queuing_and_still_reads()
    {
        var filename = _folder.File("files.db");
        var data = RandomBytes(100_000);
        using (var database = new LiteDatabase(filename))
        {
            database.FileStorage.Upload("a", "a.bin", new MemoryStream(data));
        }

        await using var service = await OpenAsync(filename, readOnly: true);
        var store = new FileStorageStore(service, FileStorageName.Default);
        using var release = new ManualResetEventSlim();
        var busy = service.Worker.RunAsync(() => release.Wait());
        var source = new MemoryStream(data);

        try
        {
            Action upload = () => store.UploadAsync("b", "b.bin", source, stop: Stop);
            Action delete = () => store.DeleteAsync("a");
            Action setMetadata = () => store.SetMetadataAsync("a", new BsonDocument { ["x"] = 1 });

            upload.Should().Throw<InvalidOperationException>();
            delete.Should().Throw<InvalidOperationException>();
            setMetadata.Should().Throw<InvalidOperationException>();
            source.Position.Should().Be(0);
        }
        finally
        {
            release.Set();
            await busy;
        }

        var target = new MemoryStream();
        await store.DownloadAsync("a", target, stop: Stop);
        target.ToArray().Should().Equal(data);
        (await store.ListAsync()).Should().ContainSingle();
    }

    [Fact]
    public async Task Metadata_is_replaced_and_the_head_reads_the_first_bytes()
    {
        var data = RandomBytes(700_000);
        await using var service = await OpenAsync(_folder.File("files.db"));
        var store = new FileStorageStore(service, FileStorageName.Default);
        await store.UploadAsync("a", "a.bin", new MemoryStream(data), new BsonDocument { ["old"] = true }, stop: Stop);

        (await store.SetMetadataAsync("a", new BsonDocument { ["tag"] = "new" })).Should().BeTrue();
        (await store.SetMetadataAsync("missing", new BsonDocument())).Should().BeFalse();

        var metadata = (await store.ListAsync()).Single().Metadata;
        metadata.Keys.Should().Equal("tag");
        metadata["tag"].AsString.Should().Be("new");
        (await store.ReadHeadAsync("a", 300_000)).Should().Equal(data[..300_000]);
        (await store.ReadHeadAsync("a", 2_000_000)).Should().Equal(data);
    }

    private static async Task<DatabaseService> OpenAsync(string filename, ConnectionType connection = ConnectionType.Direct, bool readOnly = false)
    {
        var service = new DatabaseService(new ConnectionOptions(filename) { Connection = connection, ReadOnly = readOnly });
        await service.OpenAsync();
        return service;
    }

    private static Task<int> CountChunksAsync(DatabaseService service, string chunks, BsonValue id) =>
        service.Worker.RunAsync(database => database.GetCollection(chunks).Count("_id.f = @0", id));

    private static byte[] RandomBytes(int length)
    {
        var bytes = new byte[length];
        new Random(length).NextBytes(bytes);
        return bytes;
    }

    /// <summary>Records each report, with the thread it came from, as it is made.</summary>
    private sealed class ProgressRecorder(Action<TransferProgress>? onReport = null) : IProgress<TransferProgress>
    {
        public List<TransferProgress> Reports { get; } = [];

        public List<int> ThreadIds { get; } = [];

        public List<string?> ThreadNames { get; } = [];

        public void Report(TransferProgress value)
        {
            Reports.Add(value);
            ThreadIds.Add(Environment.CurrentManagedThreadId);
            ThreadNames.Add(Thread.CurrentThread.Name);
            onReport?.Invoke(value);
        }
    }

    /// <summary>A stream whose first read waits until <see cref="Release"/> is set.</summary>
    private sealed class GatedStream(byte[] data) : MemoryStream(data)
    {
        public ManualResetEventSlim Started { get; } = new();

        public ManualResetEventSlim Release { get; } = new();

        public override int Read(byte[] buffer, int offset, int count)
        {
            Wait();
            return base.Read(buffer, offset, count);
        }

        public override int Read(Span<byte> buffer)
        {
            Wait();
            return base.Read(buffer);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                Started.Dispose();
                Release.Dispose();
            }

            base.Dispose(disposing);
        }

        private void Wait()
        {
            Started.Set();
            Release.Wait();
        }
    }

    private sealed class UnseekableStream(byte[] data) : MemoryStream(data)
    {
        public override bool CanSeek => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }
    }
}
