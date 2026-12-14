using PlainBytes.LiteDB.Studio.Services;

namespace PlainBytes.LiteDB.Studio.Features.ImportExport;

/// <summary>
/// Runs imports and exports through <see cref="TransferSql"/>. Nothing runs on the calling thread:
/// each run has a worker of its own for a direct connection, and runs on the default worker for a
/// shared one. The engine's file limits that can be worked around are worked around here:
/// <list type="bullet">
/// <item>An export goes to a new file next to the target, which then replaces the target, so no
/// tail of an older, longer file is left and a failed export leaves the target as it was. So an
/// export needs write access to the target's folder, replaces a symbolic link with a regular file
/// and gives the target the permissions of a new file, not the ones it had.</item>
/// <item>An empty result gives a valid empty file: <c>[]</c> for JSON, an empty file for CSV.</item>
/// <item>A CSV export ends with a line break, and a CSV import reads a copy with one added when
/// the file ends without it, so the last row is not dropped. The copy goes next to the file when
/// that folder is writable, else to the temp folder. A byte order mark wins over the chosen
/// encoding, as it does in the engine's reader.</item>
/// </list>
/// An import is one engine insert: when a document fails, such as on a duplicate _id, none is kept.
/// On a read-only database an import throws before any work is queued.
/// </summary>
public sealed class TransferRunner
{
    private readonly DatabaseService _database;

    public TransferRunner(DatabaseService database)
    {
        ArgumentNullException.ThrowIfNull(database);

        _database = database;
    }

    /// <summary>Writes the documents of <paramref name="source"/> to <paramref name="filename"/>, replacing it.</summary>
    /// <returns>The number of documents written.</returns>
    /// <exception cref="InvalidOperationException">The file is an open database or a file the engine keeps next to one.</exception>
    public Task<int> ExportAsync(ExportSource source, string filename, TransferOptions options)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentException.ThrowIfNullOrEmpty(filename);
        ArgumentNullException.ThrowIfNull(options);

        var target = Path.GetFullPath(filename);
        if (FilePaths.IsDatabaseFile(target, [_database.Options.Filename, .. DatabaseService.OpenFilenames]))
        {
            // Replacing the open file succeeds on Linux and macOS and would swap the database out under the engine.
            throw new InvalidOperationException(FilePaths.DatabaseFileMessage);
        }

        return RunAsync(database => Export(database, source, target, options));
    }

    /// <summary>Inserts the documents of <paramref name="filename"/> into <paramref name="collection"/>, creating it if needed.</summary>
    /// <returns>The number of documents inserted.</returns>
    public Task<int> ImportAsync(string filename, string collection, TransferOptions options)
    {
        ArgumentException.ThrowIfNullOrEmpty(filename);
        ArgumentNullException.ThrowIfNull(options);

        if (_database.Options.ReadOnly)
        {
            // A write on a read-only file fails in the engine in a way that closes it.
            throw new InvalidOperationException("The database is open read-only, so nothing can be imported into it.");
        }

        var source = Path.GetFullPath(filename);

        // Checks the name before any work is queued.
        _ = TransferSql.Import(collection, source, options);
        return RunAsync(database => Import(database, source, collection, options));
    }

    /// <summary>
    /// Reads the first <paramref name="limit"/> documents an import of the file would insert, with
    /// the same options and line-break fix-up, without writing anything to the database.
    /// </summary>
    public Task<IReadOnlyList<BsonDocument>> PreviewAsync(string filename, TransferOptions options, int limit)
    {
        ArgumentException.ThrowIfNullOrEmpty(filename);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limit);

        var source = Path.GetFullPath(filename);
        return RunAsync(database => ReadFixed(source, options, path =>
        {
            using var reader = database.Execute(TransferSql.Preview(path, options, limit));
            var documents = new List<BsonDocument>();
            while (reader.Read())
            {
                documents.Add(reader.Current.AsDocument);
            }

            return (IReadOnlyList<BsonDocument>)documents;
        }));
    }

    private static int Export(LiteDatabase database, ExportSource source, string target, TransferOptions options)
    {
        var folder = Path.GetDirectoryName(target) ?? throw new ArgumentException("The file has no folder.", nameof(target));
        var temp = Path.Combine(folder, TempName("ex"));
        try
        {
            var count = Execute(database, TransferSql.Export(source, temp, options));
            if (count == 0)
            {
                // The engine writes no file for an empty result.
                using var writer = new StreamWriter(temp, append: false, options.TextEncoding);
                if (options.Format == TransferFormat.Json)
                {
                    writer.Write("[]");
                }
            }
            else if (options.Format == TransferFormat.Csv)
            {
                using var stream = new FileStream(temp, FileMode.Append, FileAccess.Write);
                stream.Write(options.TextEncoding.GetBytes(Environment.NewLine));
            }

            File.Move(temp, target, overwrite: true);
            return count;
        }
        finally
        {
            TryDelete(temp);
        }
    }

    private static int Import(LiteDatabase database, string source, string collection, TransferOptions options) =>
        ReadFixed(source, options, path => Execute(database, TransferSql.Import(collection, path, options)));

    /// <summary>Reads the file, or a copy with the final line break a CSV file lacks.</summary>
    private static T ReadFixed<T>(string source, TransferOptions options, Func<string, T> read)
    {
        string? copy = null;
        try
        {
            if (options.Format == TransferFormat.Csv)
            {
                var encoding = ReadEncoding(source, options.TextEncoding);
                if (!EndsWithLineBreak(source, encoding))
                {
                    copy = CopyWithLineBreak(source, encoding);
                }
            }

            return read(copy ?? source);
        }
        finally
        {
            if (copy is not null)
            {
                TryDelete(copy);
            }
        }
    }

    /// <summary>
    /// The encoding the engine's reader uses: the one its byte order mark names, as
    /// <see cref="StreamReader"/> detects it, or else the chosen one.
    /// </summary>
    private static System.Text.Encoding ReadEncoding(string filename, System.Text.Encoding chosen)
    {
        Span<byte> start = stackalloc byte[4];
        int read;
        using (var stream = new FileStream(filename, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        {
            read = stream.ReadAtLeast(start, start.Length, throwOnEndOfStream: false);
        }

        var bytes = start[..read];
        return bytes switch
        {
            [0xFF, 0xFE, 0x00, 0x00] => new System.Text.UTF32Encoding(bigEndian: false, byteOrderMark: true),
            [0x00, 0x00, 0xFE, 0xFF] => new System.Text.UTF32Encoding(bigEndian: true, byteOrderMark: true),
            [0xEF, 0xBB, 0xBF, ..] => new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: true),
            [0xFF, 0xFE, ..] => new System.Text.UnicodeEncoding(bigEndian: false, byteOrderMark: true),
            [0xFE, 0xFF, ..] => new System.Text.UnicodeEncoding(bigEndian: true, byteOrderMark: true),
            _ => chosen,
        };
    }

    /// <summary>Whether the file is empty, holds only a byte order mark, or ends with a line break.</summary>
    private static bool EndsWithLineBreak(string filename, System.Text.Encoding encoding)
    {
        using var stream = new FileStream(filename, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        if (stream.Length == 0)
        {
            return true;
        }

        var preamble = encoding.Preamble;
        if (stream.Length == preamble.Length)
        {
            var start = new byte[preamble.Length];
            stream.ReadExactly(start);
            if (start.AsSpan().SequenceEqual(preamble))
            {
                return true;
            }
        }

        foreach (var lineBreak in new[] { "\n", "\r" })
        {
            var bytes = encoding.GetBytes(lineBreak);
            if (stream.Length < bytes.Length)
            {
                continue;
            }

            var tail = new byte[bytes.Length];
            stream.Seek(-bytes.Length, SeekOrigin.End);
            stream.ReadExactly(tail);
            if (tail.AsSpan().SequenceEqual(bytes))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Copies the file with a line break added, next to it when a file can be created in its
    /// folder, else in the temp folder, which may be a small in-memory file system. Only a folder
    /// that refuses the new file falls back: an error while copying, such as a full disk, is thrown.
    /// </summary>
    private static string CopyWithLineBreak(string source, System.Text.Encoding encoding)
    {
        FileStream target;
        try
        {
            target = CreateNew(Path.Combine(Path.GetDirectoryName(source) ?? Path.GetTempPath(), TempName("lb")));
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException and not FileNotFoundException)
        {
            target = CreateNew(Path.Combine(Path.GetTempPath(), TempName("lb")));
        }

        var copy = target.Name;
        try
        {
            using (target)
            {
                using (var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    input.CopyTo(target);
                }

                target.Write(encoding.GetBytes(Environment.NewLine));
            }

            return copy;
        }
        catch
        {
            TryDelete(copy);
            throw;
        }

        static FileStream CreateNew(string path) => new(path, FileMode.CreateNew, FileAccess.Write);
    }

    /// <summary>A short hidden file name, such as <c>.lb-1a2b3c4d.tmp</c>, that fits any file system's name limit.</summary>
    private static string TempName(string kind) => $".{kind}-{Guid.NewGuid().ToString("N")[..8]}.tmp";

    /// <summary>Deletes the file if it can, so a failed cleanup never hides the error being thrown.</summary>
    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Best effort: a hidden temp file is left behind.
        }
    }

    private static int Execute(LiteDatabase database, string sql)
    {
        using var reader = database.Execute(sql);
        return reader.Read() ? reader.Current.AsInt32 : 0;
    }

    private async Task<T> RunAsync<T>(Func<LiteDatabase, T> work)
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
}
