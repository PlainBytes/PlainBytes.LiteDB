using PlainBytes.LiteDB.Studio.Services;

namespace PlainBytes.LiteDB.Studio.Features.FileStorage;

/// <summary>
/// Reads and writes the files of one file storage. Ids are <see cref="BsonValue"/>s, so files
/// stored with string, int or ObjectId ids all work. Nothing runs on the calling thread: uploads
/// and downloads run on their own worker for a direct connection and on the default worker for a
/// shared one, and everything else runs on the default worker. On a read-only database the
/// writes throw before any work is queued.
/// </summary>
public sealed class FileStorageStore
{
    /// <summary>The size of the blocks uploads and downloads copy, and report progress after.</summary>
    public const int BlockSize = 1024 * 1024;

    /// <summary>
    /// The <see cref="Exception.Data"/> key of the error raised while cleaning up after a stopped or
    /// failed upload, kept on the original exception so the real cause stays the one thrown.
    /// </summary>
    public const string CleanupErrorKey = "FileStorage.CleanupError";

    /// <summary>
    /// The uploads in progress in this process. The engine writes a file document only when the
    /// upload ends, so a second upload of the same id cannot see the first and would mix its
    /// chunks into it; each id is claimed here before its upload is queued.
    /// </summary>
    private static readonly List<UploadClaim> Uploading = [];

    private static readonly Lock UploadingGate = new();

    private readonly DatabaseService _database;

    private Task<Collation>? _collation;

    public FileStorageStore(DatabaseService database, FileStorageName name)
    {
        ArgumentNullException.ThrowIfNull(database);
        ArgumentNullException.ThrowIfNull(name);

        _database = database;
        Name = name;
    }

    public FileStorageName Name { get; }

    /// <summary>
    /// Lists the files, in id order. Until the database's collation is known, the list reads it
    /// too, so a later upload, delete or change doesn't wait for it behind a running transfer.
    /// </summary>
    public async Task<IReadOnlyList<LiteFileInfo<BsonValue>>> ListAsync()
    {
        if (_collation is not null)
        {
            return await _database.Worker.RunAsync<IReadOnlyList<LiteFileInfo<BsonValue>>>(database => [.. Storage(database).FindAll()]);
        }

        var (files, collation) = await _database.Worker.RunAsync(database =>
        {
            IReadOnlyList<LiteFileInfo<BsonValue>> found = [.. Storage(database).FindAll()];
            return (found, database.Collation);
        });
        _collation ??= Task.FromResult(collation);
        return files;
    }

    /// <summary>
    /// Uploads <paramref name="source"/>, from its current position to its end, as the file
    /// <paramref name="id"/>. Copies it in blocks of <see cref="BlockSize"/>, reports progress
    /// after each block, and checks <paramref name="stop"/> before each block. A stopped or failed
    /// upload leaves neither the file nor any of its chunks behind, and the task ends with the
    /// error, or with an <see cref="OperationCanceledException"/> when stopped. If that clean-up
    /// fails too, its error is in the original exception's <see cref="Exception.Data"/> under
    /// <see cref="CleanupErrorKey"/>. While the file is being uploaded, deleted or changed, another
    /// upload of it throws an <see cref="InvalidOperationException"/> before it is queued.
    /// </summary>
    /// <param name="replace">
    /// Whether to replace a file that already has the id. Without it, such an upload throws an
    /// <see cref="InvalidOperationException"/> before anything is written. With it, the old content
    /// is deleted when the upload starts, so a stopped or failed replace loses the original file.
    /// </param>
    /// <returns>The stored file.</returns>
    public Task<LiteFileInfo<BsonValue>> UploadAsync(
        BsonValue id,
        string filename,
        Stream source,
        BsonDocument? metadata = null,
        bool replace = false,
        IProgress<TransferProgress>? progress = null,
        CancellationToken stop = default)
    {
        ThrowIfInvalidId(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(filename);
        ArgumentNullException.ThrowIfNull(source);
        ThrowIfReadOnly();

        return WithClaimAsync(id, () => RunTransferAsync(database => Upload(database, id, filename, source, metadata, replace, progress, stop)));
    }

    /// <summary>
    /// Copies the file <paramref name="id"/> to <paramref name="target"/> in blocks of
    /// <see cref="BlockSize"/>, reports progress after each block, and checks
    /// <paramref name="stop"/> before each block.
    /// </summary>
    public Task DownloadAsync(
        BsonValue id,
        Stream target,
        IProgress<TransferProgress>? progress = null,
        CancellationToken stop = default)
    {
        ThrowIfInvalidId(id);
        ArgumentNullException.ThrowIfNull(target);

        return RunTransferAsync(database =>
        {
            Download(database, id, target, progress, stop);
            return true;
        });
    }

    /// <summary>
    /// Deletes the file and its chunks. Returns false if there is no such file. Throws an
    /// <see cref="InvalidOperationException"/> before queuing the delete while the file is being uploaded.
    /// </summary>
    public Task<bool> DeleteAsync(BsonValue id)
    {
        ThrowIfInvalidId(id);
        ThrowIfReadOnly();

        return WithClaimAsync(id, () => _database.Worker.RunAsync(database => Storage(database).Delete(id)));
    }

    /// <summary>
    /// Replaces the metadata of the file. Returns false if there is no such file. Throws an
    /// <see cref="InvalidOperationException"/> before queuing the change while the file is being uploaded.
    /// </summary>
    public Task<bool> SetMetadataAsync(BsonValue id, BsonDocument metadata)
    {
        ThrowIfInvalidId(id);
        ArgumentNullException.ThrowIfNull(metadata);
        ThrowIfReadOnly();

        return WithClaimAsync(id, () => _database.Worker.RunAsync(database => Storage(database).SetMetadata(id, metadata)));
    }

    /// <summary>Whether a file has the id, compared with the database's collation.</summary>
    public Task<bool> ExistsAsync(BsonValue id)
    {
        ThrowIfInvalidId(id);

        return _database.Worker.RunAsync(database => Storage(database).Exists(id));
    }

    /// <summary>Reads up to <paramref name="maxBytes"/> bytes from the start of the file, for a preview.</summary>
    public Task<byte[]> ReadHeadAsync(BsonValue id, int maxBytes)
    {
        ThrowIfInvalidId(id);
        ArgumentOutOfRangeException.ThrowIfNegative(maxBytes);

        return _database.Worker.RunAsync(database =>
        {
            using var reader = Storage(database).OpenRead(id);
            var head = new byte[(int)Math.Min(maxBytes, reader.Length)];
            var read = reader.ReadAtLeast(head, head.Length, throwOnEndOfStream: false);
            return read == head.Length ? head : head[..read];
        });
    }

    private ILiteStorage<BsonValue> Storage(LiteDatabase database) => database.GetStorage<BsonValue>(Name.Files, Name.Chunks);

    /// <summary>
    /// Runs a long transfer on its own worker for a direct connection, so other work is not held
    /// up behind it. A shared connection runs all its work on the default worker.
    /// </summary>
    private async Task<T> RunTransferAsync<T>(Func<LiteDatabase, T> work)
    {
        if (_database.Options.Connection == ConnectionType.Shared)
        {
            return await _database.Worker.RunAsync(work);
        }

        var worker = _database.CreateWorker();
        try
        {
            return await worker.RunAsync(work);
        }
        finally
        {
            await Task.Run(worker.Dispose);
        }
    }

    private LiteFileInfo<BsonValue> Upload(
        LiteDatabase database,
        BsonValue id,
        string filename,
        Stream source,
        BsonDocument? metadata,
        bool replace,
        IProgress<TransferProgress>? progress,
        CancellationToken stop)
    {
        stop.ThrowIfCancellationRequested();

        var storage = Storage(database);
        if (!replace && storage.Exists(id))
        {
            throw new InvalidOperationException($"A file with the id {id} already exists. Upload it with replace to overwrite it.");
        }

        var total = source.CanSeek ? Math.Max(0, source.Length - source.Position) : -1;
        var buffer = new byte[BlockSize];
        long done = 0;

        try
        {
            var writer = storage.OpenWrite(id, filename, metadata);
            progress?.Report(new TransferProgress(0, total));

            while (true)
            {
                stop.ThrowIfCancellationRequested();

                var read = source.ReadAtLeast(buffer, buffer.Length, throwOnEndOfStream: false);
                if (read == 0)
                {
                    break;
                }

                writer.Write(buffer, 0, read);
                done += read;
                progress?.Report(new TransferProgress(done, total < 0 ? -1 : Math.Max(done, total)));
            }

            // The engine writes the last chunk and the file document only when the stream is disposed.
            // A stopped or failed writer is not disposed, so it never stores a file document that
            // looks complete; it holds only a memory buffer.
            writer.Dispose();

            if (total < 0 || done != total)
            {
                progress?.Report(new TransferProgress(done, done));
            }

            return storage.FindById(id);
        }
        catch (Exception error)
        {
            var cleanupErrors = Remove(database, id);
            if (cleanupErrors.Count > 0)
            {
                error.Data[CleanupErrorKey] = cleanupErrors.Count == 1 ? cleanupErrors[0] : new AggregateException(cleanupErrors);
            }

            throw;
        }
    }

    /// <summary>
    /// Removes every chunk of the file and its file document, which a replaced file still has,
    /// trying both even if one fails. Returns the errors.
    /// </summary>
    private List<Exception> Remove(LiteDatabase database, BsonValue id)
    {
        var errors = new List<Exception>();
        try
        {
            database.GetCollection(Name.Chunks).DeleteMany("_id BETWEEN { f: @0, n: 0 } AND { f: @0, n: @1 }", id, int.MaxValue);
        }
        catch (Exception error)
        {
            errors.Add(error);
        }

        try
        {
            database.GetCollection(Name.Files).Delete(id);
        }
        catch (Exception error)
        {
            errors.Add(error);
        }

        return errors;
    }

    /// <summary>
    /// Claims the id for the length of <paramref name="work"/>, so an upload, a delete or a
    /// metadata change of one file never runs while another is in progress.
    /// </summary>
    private async Task<T> WithClaimAsync<T>(BsonValue id, Func<Task<T>> work)
    {
        var claim = Claim(id, await GetCollationAsync());
        try
        {
            return await work();
        }
        finally
        {
            Release(claim);
        }
    }

    /// <summary>The database's collation, which decides which ids are the same; read once.</summary>
    private async Task<Collation> GetCollationAsync()
    {
        var collation = _collation ??= _database.Worker.RunAsync(database => database.Collation);
        try
        {
            return await collation;
        }
        catch
        {
            _collation = null;
            throw;
        }
    }

    private UploadClaim Claim(BsonValue id, Collation collation)
    {
        var claim = new UploadClaim(FilePaths.Normalize(_database.Options.Filename), Name.Files, id, collation);
        lock (UploadingGate)
        {
            if (Uploading.Exists(claim.Matches))
            {
                throw new InvalidOperationException($"The file with the id {id} is being uploaded or changed. Try again when that has finished.");
            }

            Uploading.Add(claim);
        }

        return claim;
    }

    private static void Release(UploadClaim claim)
    {
        lock (UploadingGate)
        {
            Uploading.Remove(claim);
        }
    }

    /// <summary>
    /// One upload, delete or metadata change in progress. Collection names compare ignoring case
    /// and ids with the database's collation, as in the engine.
    /// </summary>
    private sealed class UploadClaim(string path, string files, BsonValue id, Collation collation)
    {
        public string Path { get; } = path;

        public string Files { get; } = files;

        public BsonValue Id { get; } = id;

        public bool Matches(UploadClaim other) =>
            FilePaths.Comparer.Equals(Path, other.Path)
            && string.Equals(Files, other.Files, StringComparison.OrdinalIgnoreCase)
            && Id.CompareTo(other.Id, collation) == 0;
    }

    private void Download(LiteDatabase database, BsonValue id, Stream target, IProgress<TransferProgress>? progress, CancellationToken stop)
    {
        stop.ThrowIfCancellationRequested();

        using var reader = Storage(database).OpenRead(id);
        var total = reader.Length;
        var buffer = new byte[BlockSize];
        long done = 0;

        progress?.Report(new TransferProgress(0, total));

        while (true)
        {
            stop.ThrowIfCancellationRequested();

            var read = reader.ReadAtLeast(buffer, buffer.Length, throwOnEndOfStream: false);
            if (read == 0)
            {
                break;
            }

            target.Write(buffer, 0, read);
            done += read;
            progress?.Report(new TransferProgress(done, Math.Max(done, total)));
        }

        if (done != total)
        {
            progress?.Report(new TransferProgress(done, done));
        }
    }

    private void ThrowIfReadOnly()
    {
        if (_database.Options.ReadOnly)
        {
            throw new InvalidOperationException("The database is open read-only, so its files cannot be changed.");
        }
    }

    private static void ThrowIfInvalidId(BsonValue id)
    {
        ArgumentNullException.ThrowIfNull(id);
        if (id.IsNull || id.IsMinValue || id.IsMaxValue)
        {
            throw new ArgumentException("A file id cannot be null, MinValue or MaxValue.", nameof(id));
        }
    }
}
