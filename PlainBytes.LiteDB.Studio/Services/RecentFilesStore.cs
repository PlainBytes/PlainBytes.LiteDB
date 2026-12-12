using System.Text.Json;
using System.Text.Json.Serialization;

namespace PlainBytes.LiteDB.Studio.Services;

/// <summary>
/// The recently opened database files, most recent first, kept as JSON in the per-user app data
/// folder. Each entry holds the path and the options that are safe to store: never a password.
/// A missing or damaged file reads as an empty list, and a file that can't be written is skipped,
/// so the list never stops a database from opening.
/// </summary>
public sealed class RecentFilesStore
{
    /// <summary>The most entries the list keeps.</summary>
    public const int Capacity = 10;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly Lock _gate = new();

    /// <param name="path">The JSON file. Null uses <see cref="DefaultPath"/>.</param>
    public RecentFilesStore(string? path = null)
    {
        Path = path ?? DefaultPath;
    }

    /// <summary><c>recent-files.json</c> in the Studio's folder under the per-user app data folder.</summary>
    public static string DefaultPath { get; } = System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.DoNotVerify),
        "PlainBytes.LiteDB.Studio",
        "recent-files.json");

    public string Path { get; }

    /// <summary>Reads the list. A missing or damaged file gives an empty list.</summary>
    public IReadOnlyList<ConnectionOptions> Load()
    {
        lock (_gate)
        {
            return Read();
        }
    }

    /// <summary>
    /// Puts the file first in the list without its password, replacing an entry for the same file,
    /// and keeps the newest <see cref="Capacity"/> entries. A path that can't be resolved, for example
    /// one with a symbolic link loop, leaves the list as it is.
    /// </summary>
    /// <returns>The list as it is now.</returns>
    public IReadOnlyList<ConnectionOptions> Add(ConnectionOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        lock (_gate)
        {
            if (TryNormalize(options.Filename) is not { } normalized)
            {
                return Read();
            }

            var entry = options.WithoutPassword() with { Filename = normalized };
            var list = Read()
                .Where(existing => !FilePaths.Comparer.Equals(existing.Filename, normalized))
                .Prepend(entry)
                .Take(Capacity)
                .ToList();
            Write(list);
            return list;
        }
    }

    /// <summary>Takes the file out of the list.</summary>
    /// <returns>The list as it is now.</returns>
    public IReadOnlyList<ConnectionOptions> Remove(string filename)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filename);

        lock (_gate)
        {
            if (TryNormalize(filename) is not { } normalized)
            {
                return Read();
            }

            var list = Read().Where(existing => !FilePaths.Comparer.Equals(existing.Filename, normalized)).ToList();
            Write(list);
            return list;
        }
    }

    private List<ConnectionOptions> Read()
    {
        List<RecentFile?>? entries;
        try
        {
            using var stream = File.OpenRead(Path);
            entries = System.Text.Json.JsonSerializer.Deserialize<List<RecentFile?>>(stream, JsonOptions);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or NotSupportedException)
        {
            return [];
        }

        var list = new List<ConnectionOptions>();
        foreach (var entry in entries ?? [])
        {
            if (entry?.ToOptions() is not { } options)
            {
                continue;
            }

            if (TryNormalize(options.Filename) is not { } normalized)
            {
                continue;
            }

            if (list.Count < Capacity && !list.Exists(existing => FilePaths.Comparer.Equals(existing.Filename, normalized)))
            {
                list.Add(options with { Filename = normalized });
            }
        }

        return list;
    }

    private static string? TryNormalize(string filename)
    {
        try
        {
            return FilePaths.Normalize(filename);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return null;
        }
    }

    private void Write(List<ConnectionOptions> list)
    {
        var temporary = $"{Path}.{Guid.NewGuid():N}.tmp";
        var moved = false;
        try
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(Path))!);
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write))
            {
                System.Text.Json.JsonSerializer.Serialize(stream, list.Select(RecentFile.From).ToList(), JsonOptions);
                stream.Flush(flushToDisk: true);
            }

            File.Move(temporary, Path, overwrite: true);
            moved = true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            // The list is a convenience: a file that can't be written leaves the old list in place.
        }
        finally
        {
            if (!moved)
            {
                TryDelete(temporary);
            }
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            // Nothing more to do: a stray temporary file is harmless.
        }
    }

    /// <summary>One entry as stored. It has no password field, so a password can't reach the file.</summary>
    private sealed record RecentFile(
        string? Filename,
        bool ReadOnly,
        ConnectionType Connection,
        string? Collation,
        bool Upgrade,
        long InitialSize,
        bool AutoRebuild)
    {
        public static RecentFile From(ConnectionOptions options) => new(
            options.Filename,
            options.ReadOnly,
            options.Connection,
            options.Collation,
            options.Upgrade,
            options.InitialSize,
            options.AutoRebuild);

        public ConnectionOptions? ToOptions() =>
            string.IsNullOrWhiteSpace(Filename)
                ? null
                : new ConnectionOptions(Filename)
                {
                    ReadOnly = ReadOnly,
                    Connection = Enum.IsDefined(Connection) ? Connection : ConnectionType.Direct,
                    Collation = Collation,
                    Upgrade = Upgrade,
                    InitialSize = Math.Max(0, InitialSize),
                    AutoRebuild = AutoRebuild,
                };
    }
}
