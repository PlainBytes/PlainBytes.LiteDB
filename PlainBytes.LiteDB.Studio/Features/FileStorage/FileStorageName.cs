using PlainBytes.LiteDB.Studio.Services;

namespace PlainBytes.LiteDB.Studio.Features.FileStorage;

/// <summary>
/// The two collections of one file storage. The default storage, prefix "", is the engine's
/// <c>_files</c> and <c>_chunks</c>; any other is <c>&lt;prefix&gt;_files</c> and <c>&lt;prefix&gt;_chunks</c>.
/// </summary>
public sealed record FileStorageName(string Prefix, string Files, string Chunks)
{
    public const string FilesSuffix = "_files";

    public const string ChunksSuffix = "_chunks";

    /// <summary>The engine's default storage, <c>_files</c> and <c>_chunks</c>.</summary>
    public static FileStorageName Default { get; } = FromPrefix("");

    public bool IsDefault => Prefix.Length == 0;

    /// <summary>The storage with the given prefix; "" is the default storage.</summary>
    public static FileStorageName FromPrefix(string prefix)
    {
        ArgumentNullException.ThrowIfNull(prefix);
        return new FileStorageName(prefix, prefix + FilesSuffix, prefix + ChunksSuffix);
    }

    /// <summary>
    /// Finds every file storage among the user collections: each collection whose name ends with
    /// <c>_files</c>, with its matching <c>_chunks</c> collection, compared ignoring case. A storage
    /// without a chunks collection, which holds only empty files, gets the derived name. The names
    /// keep the case they have in the database. The default storage comes first, then the others
    /// by prefix.
    /// </summary>
    public static IReadOnlyList<FileStorageName> Detect(DatabaseCollections collections)
    {
        ArgumentNullException.ThrowIfNull(collections);

        var chunks = collections.User
            .Where(name => name.EndsWith(ChunksSuffix, StringComparison.OrdinalIgnoreCase))
            .ToDictionary(name => name[..^ChunksSuffix.Length], StringComparer.OrdinalIgnoreCase);

        var found = new List<FileStorageName>();
        foreach (var files in collections.User)
        {
            if (!files.EndsWith(FilesSuffix, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            // A storage that holds only empty files has no chunks collection yet.
            var prefix = files[..^FilesSuffix.Length];
            found.Add(new FileStorageName(prefix, files, chunks.GetValueOrDefault(prefix, prefix + ChunksSuffix)));
        }

        return
        [
            .. found
                .OrderBy(name => name.IsDefault ? 0 : 1)
                .ThenBy(name => name.Prefix, StringComparer.OrdinalIgnoreCase)
                .ThenBy(name => name.Prefix, StringComparer.Ordinal),
        ];
    }
}
