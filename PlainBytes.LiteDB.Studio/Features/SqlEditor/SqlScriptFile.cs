using System.Text;
using PlainBytes.LiteDB.Studio.Services;

namespace PlainBytes.LiteDB.Studio.Features.SqlEditor;

/// <summary>
/// How a script file is written: with or without a UTF-8 byte order mark, and with which line
/// ending, so a script saved back keeps the form it was opened in.
/// </summary>
/// <param name="HasBom">Whether the file starts with the UTF-8 byte order mark.</param>
/// <param name="LineEnding">
/// The one line ending the file uses, <c>\r\n</c>, <c>\n</c> or <c>\r</c>, which every line break
/// is written as; null when it has no line break or mixes them, so the text is written as it is.
/// </param>
public sealed record SqlScriptFormat(bool HasBom, string? LineEnding)
{
    /// <summary>A new script: UTF-8 without a byte order mark, its line breaks as typed.</summary>
    public static SqlScriptFormat New { get; } = new(false, null);
}

/// <summary>A script read from a file: its text and the form to write it back in.</summary>
public sealed record SqlScriptContent(string Text, SqlScriptFormat Format);

/// <summary>
/// Reads and writes <c>.sql</c> scripts as UTF-8 text. A file that is too big, isn't valid UTF-8
/// or holds binary data is refused with an <see cref="InvalidDataException"/> that says why in
/// words, rather than opened garbled. A save writes a temporary file beside the target and then
/// moves it into place, so a failed save leaves the old file whole. The new file takes the old
/// one's permission bits, but as a new file it breaks any hard link to the old one, and its owner
/// and group are the user's own.
/// </summary>
public static class SqlScriptFile
{
    /// <summary>The largest script opened: 5 MB.</summary>
    public const long MaxBytes = 5 * 1024 * 1024;

    /// <summary>The file extension of scripts, without its dot.</summary>
    public const string Extension = "sql";

    private const int MoveAttempts = 5;

    private static readonly byte[] Bom = [0xEF, 0xBB, 0xBF];

    private static readonly UTF8Encoding Strict = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    /// <summary>Reads the script, off the calling thread.</summary>
    /// <exception cref="InvalidDataException">The file is over <see cref="MaxBytes"/>, isn't UTF-8 or is binary.</exception>
    /// <exception cref="IOException">The file can't be read.</exception>
    /// <exception cref="UnauthorizedAccessException">The file may not be read.</exception>
    public static Task<SqlScriptContent> ReadAsync(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        return Task.Run(() => Read(path));
    }

    /// <inheritdoc cref="ReadAsync"/>
    public static SqlScriptContent Read(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        return Read(stream);
    }

    /// <summary>
    /// Reads the script from the stream, at most <see cref="MaxBytes"/> and one byte more, so a
    /// stream that never ends, such as a device file, is refused too.
    /// </summary>
    /// <exception cref="InvalidDataException">The stream holds over <see cref="MaxBytes"/>, isn't UTF-8 or is binary.</exception>
    public static SqlScriptContent Read(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);

        if (stream.CanSeek && stream.Length - stream.Position > MaxBytes)
        {
            throw new InvalidDataException(TooBigText);
        }

        // Read to what comes rather than to the length seen, which a growing or endless file doesn't keep.
        var expected = stream.CanSeek ? stream.Length - stream.Position : 0;
        using var buffer = new MemoryStream((int)Math.Min(expected + 1, MaxBytes + 1));
        var chunk = new byte[81920];
        while (true)
        {
            var count = stream.Read(chunk, 0, (int)Math.Min(chunk.Length, MaxBytes + 1 - buffer.Length));
            if (count == 0)
            {
                break;
            }

            buffer.Write(chunk, 0, count);
            if (buffer.Length > MaxBytes)
            {
                throw new InvalidDataException(TooBigText);
            }
        }

        return Decode(buffer.GetBuffer().AsSpan(0, (int)buffer.Length));
    }

    /// <summary>
    /// The script in the bytes: UTF-8, with or without a byte order mark, and no NUL character.
    /// </summary>
    /// <exception cref="InvalidDataException">The bytes aren't UTF-8 text.</exception>
    public static SqlScriptContent Decode(ReadOnlySpan<byte> bytes)
    {
        var hasBom = bytes.StartsWith(Bom);
        if (hasBom)
        {
            bytes = bytes[Bom.Length..];
        }
        else if (bytes.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xFE]) || bytes.StartsWith((ReadOnlySpan<byte>)[0xFE, 0xFF]))
        {
            throw new InvalidDataException(NotUtf8Text);
        }

        string text;
        try
        {
            text = Strict.GetString(bytes);
        }
        catch (DecoderFallbackException)
        {
            throw new InvalidDataException(NotUtf8Text);
        }

        // Valid UTF-8 can still be binary; text never holds a NUL.
        if (text.Contains('\0', StringComparison.Ordinal))
        {
            throw new InvalidDataException(BinaryText);
        }

        return new SqlScriptContent(text, new SqlScriptFormat(hasBom, LineEndingOf(text)));
    }

    /// <summary>
    /// Writes the script in the format, off the calling thread: into a temporary file beside the
    /// target, then moved into place. A path through a symbolic link writes the file it points to.
    /// </summary>
    /// <exception cref="InvalidDataException">The text has a character UTF-8 can't hold, such as half a surrogate pair.</exception>
    /// <exception cref="IOException">The file or its folder can't be written, or the file is an open database or a file the engine keeps next to one.</exception>
    /// <exception cref="UnauthorizedAccessException">The file is read-only, or its folder may not be written.</exception>
    public static Task SaveAsync(string path, string text, SqlScriptFormat format)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(format);

        return Task.Run(() => Save(path, text, format));
    }

    /// <inheritdoc cref="SaveAsync"/>
    public static void Save(string path, string text, SqlScriptFormat format)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(format);

        byte[] bytes;
        try
        {
            bytes = Strict.GetBytes(WithLineEnding(text, format.LineEnding));
        }
        catch (EncoderFallbackException)
        {
            throw new InvalidDataException(UnencodableText);
        }

        var name = Path.GetFileName(path);
        var target = FilePaths.Normalize(path);
        if (FilePaths.IsOpenDatabaseFile(target))
        {
            // Moving the script into place would replace the database under the engine on Linux and macOS.
            throw new IOException(FilePaths.DatabaseFileMessage);
        }

        // Moving a file into place ignores the target's own permissions on Linux and macOS.
        var exists = File.Exists(target) && EnsureWritable(target, name);

        var temporary = $"{target}.{Guid.NewGuid():N}.tmp";
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                if (format.HasBom)
                {
                    stream.Write(Bom);
                }

                stream.Write(bytes);
                stream.Flush(flushToDisk: true);
            }

            if (exists && !OperatingSystem.IsWindows())
            {
                CopyMode(target, temporary);
            }

            Move(temporary, target);
        }
        catch (UnauthorizedAccessException ex)
        {
            // Not the error's own text: that names the temporary file.
            throw new UnauthorizedAccessException($"The folder of {name} may not be written.", ex);
        }
        catch (DirectoryNotFoundException ex)
        {
            throw new DirectoryNotFoundException($"The folder of {name} doesn't exist.", ex);
        }
        catch (IOException ex)
        {
            throw new IOException($"{name} could not be written. The disk may be full, or its folder unavailable.", ex);
        }
        finally
        {
            DeleteQuietly(temporary);
        }
    }

    /// <summary>The one line ending the text uses, or null when it has none or mixes them.</summary>
    public static string? LineEndingOf(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        string? found = null;
        for (var i = 0; i < text.Length; i++)
        {
            string ending;
            if (text[i] == '\r')
            {
                ending = i + 1 < text.Length && text[i + 1] == '\n' ? "\r\n" : "\r";
                i += ending.Length - 1;
            }
            else if (text[i] == '\n')
            {
                ending = "\n";
            }
            else
            {
                continue;
            }

            if (found is null)
            {
                found = ending;
            }
            else if (found != ending)
            {
                return null;
            }
        }

        return found;
    }

    /// <summary>The text with every line break written as <paramref name="lineEnding"/>, or as it is when that is null.</summary>
    public static string WithLineEnding(string text, string? lineEnding)
    {
        ArgumentNullException.ThrowIfNull(text);

        if (lineEnding is null || LineEndingOf(text) is { } same && same == lineEnding)
        {
            return text;
        }

        // Not string.ReplaceLineEndings: that also takes form feeds and Unicode line separators.
        var written = new StringBuilder(text.Length + text.Length / 16);
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c == '\r')
            {
                if (i + 1 < text.Length && text[i + 1] == '\n')
                {
                    i++;
                }

                written.Append(lineEnding);
            }
            else if (c == '\n')
            {
                written.Append(lineEnding);
            }
            else
            {
                written.Append(c);
            }
        }

        return written.ToString();
    }

    /// <summary>Why a file over <see cref="MaxBytes"/> doesn't open.</summary>
    public static string TooBigText => $"The file is over {MaxBytes / (1024 * 1024)} MB, too big to open as a script.";

    /// <summary>Why a file that isn't UTF-8 doesn't open.</summary>
    public const string NotUtf8Text = "The file isn't UTF-8 text, so it doesn't open as a script.";

    /// <summary>Why text with a character UTF-8 can't hold doesn't save.</summary>
    public const string UnencodableText = "The text has a character that can't be saved as UTF-8.";

    /// <summary>Why a binary file doesn't open.</summary>
    public const string BinaryText = "The file holds binary data, not text, so it doesn't open as a script.";

    /// <summary>
    /// Opens the existing file for writing and closes it again, to tell whether it may be
    /// replaced, trying again a few times while another program holds it, as the move does.
    /// </summary>
    /// <returns>True when it may be replaced; false when it is gone meanwhile, so it saves as a new file.</returns>
    private static bool EnsureWritable(string target, string name)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                using var probe = new FileStream(target, FileMode.Open, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
                return true;
            }
            catch (UnauthorizedAccessException ex)
            {
                throw new UnauthorizedAccessException($"{name} is read-only.", ex);
            }
            catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
            {
                return false;
            }
            catch (IOException) when (attempt < MoveAttempts)
            {
                Thread.Sleep(20 * attempt);
            }
            catch (IOException ex)
            {
                throw new IOException(
                    IsSharingViolation(ex) ? $"{name} is in use by another program, so it could not be saved." : $"{name} could not be written.",
                    ex);
            }
        }
    }

    /// <summary>
    /// Whether another program holds the file open in a way that keeps it from being written:
    /// Windows' sharing or lock violation. Elsewhere .NET reports a conflicting lock with the raw
    /// errno, which says less, so it counts as any other failure to write.
    /// </summary>
    private static bool IsSharingViolation(IOException ex) =>
        (ex.HResult & 0xFFFF) is ErrorSharingViolation or ErrorLockViolation;

    private const int ErrorSharingViolation = 32;
    private const int ErrorLockViolation = 33;

    /// <summary>
    /// Gives the new file the old one's mode, which it would otherwise take from the umask, such
    /// as 0664 for a 0600 script. A file gone meanwhile leaves the new file's own.
    /// </summary>
    [System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
    private static void CopyMode(string target, string temporary)
    {
        UnixFileMode mode;
        try
        {
            mode = File.GetUnixFileMode(target);
        }
        catch (FileNotFoundException)
        {
            return;
        }

        File.SetUnixFileMode(temporary, mode);
    }

    private static void DeleteQuietly(string temporary)
    {
        try
        {
            File.Delete(temporary);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // A temporary file left behind does no harm; the save's own error matters more.
        }
    }

    /// <summary>
    /// Moves the temporary file into place, trying again a few times while another program, such
    /// as a virus scanner on Windows, holds the target open.
    /// </summary>
    private static void Move(string temporary, string target)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                File.Move(temporary, target, overwrite: true);
                return;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException && attempt < MoveAttempts)
            {
                Thread.Sleep(20 * attempt);
            }
        }
    }
}
