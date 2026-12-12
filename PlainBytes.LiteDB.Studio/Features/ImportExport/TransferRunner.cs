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
    public Task<int> ExportAsync(ExportSource source, string filename, TransferOptions options)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentException.ThrowIfNullOrEmpty(filename);
        ArgumentNullException.ThrowIfNull(options);

        var target = Path.GetFullPath(filename);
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

    private static int Export(LiteDatabase database, ExportSource source, string target, TransferOptions options)
    {
        var folder = Path.GetDirectoryName(target) ?? throw new ArgumentException("The file has no folder.", nameof(target));
        var temp = Path.Combine(folder, $".{Path.GetFileName(target)}.{Guid.NewGuid():N}.tmp");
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
            File.Delete(temp);
        }
    }

    private static int Import(LiteDatabase database, string source, string collection, TransferOptions options)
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

            return Execute(database, TransferSql.Import(collection, copy ?? source, options));
        }
        finally
        {
            if (copy is not null)
            {
                File.Delete(copy);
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
    /// Copies the file with a line break added, next to it when its folder is writable, else in the
    /// temp folder, which may be a small in-memory file system.
    /// </summary>
    private static string CopyWithLineBreak(string source, System.Text.Encoding encoding)
    {
        var name = $".{Path.GetFileName(source)}.{Guid.NewGuid():N}.tmp";
        var sibling = Path.Combine(Path.GetDirectoryName(source) ?? Path.GetTempPath(), name);
        try
        {
            return CopyTo(sibling);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            return CopyTo(Path.Combine(Path.GetTempPath(), name));
        }

        string CopyTo(string copy)
        {
            try
            {
                File.Copy(source, copy);
                using var stream = new FileStream(copy, FileMode.Append, FileAccess.Write);
                stream.Write(encoding.GetBytes(Environment.NewLine));
                return copy;
            }
            catch
            {
                File.Delete(copy);
                throw;
            }
        }
    }

    private static int Execute(LiteDatabase database, string sql)
    {
        using var reader = database.Execute(sql);
        return reader.Read() ? reader.Current.AsInt32 : 0;
    }

    private async Task<int> RunAsync(Func<LiteDatabase, int> work)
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
