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

    /// <summary>What a screen reader calls the storage in a list.</summary>
    public string AccessibleName => $"{Files}, {Chunks}";

    /// <summary>The storage with the given prefix; "" is the default storage.</summary>
    public static FileStorageName FromPrefix(string prefix)
    {
        ArgumentNullException.ThrowIfNull(prefix);
        return new FileStorageName(prefix, prefix + FilesSuffix, prefix + ChunksSuffix);
    }

    /// <summary>
    /// The storage a collection belongs to, by its name: <c>&lt;prefix&gt;_files</c> or
    /// <c>&lt;prefix&gt;_chunks</c>, compared ignoring case. The given name keeps its case, and the
    /// other collection gets the derived name. Null for any other name.
    /// </summary>
    public static FileStorageName? FromCollection(string collection)
    {
        ArgumentNullException.ThrowIfNull(collection);

        if (collection.EndsWith(FilesSuffix, StringComparison.OrdinalIgnoreCase))
        {
            var prefix = collection[..^FilesSuffix.Length];
            return new FileStorageName(prefix, collection, prefix + ChunksSuffix);
        }

        if (collection.EndsWith(ChunksSuffix, StringComparison.OrdinalIgnoreCase))
        {
            var prefix = collection[..^ChunksSuffix.Length];
            return new FileStorageName(prefix, prefix + FilesSuffix, collection);
        }

        return null;
    }

    /// <summary>
    /// Why the prefix can't name a storage, in words, or null if it can. Follows the engine's rules
    /// for collection names: letters, digits, <c>_</c> and <c>$</c>, not starting with a digit or
    /// <c>$</c>. The engine checks that a name fits the file's header when it creates the collection.
    /// </summary>
    public static string? CheckPrefix(string prefix)
    {
        ArgumentNullException.ThrowIfNull(prefix);

        if (prefix.Length == 0)
        {
            return null;
        }

        if (prefix[0] == '$')
        {
            return "A prefix can't start with $, which is kept for system collections.";
        }

        if (char.IsDigit(prefix[0]))
        {
            return "A prefix can't start with a digit. Start it with a letter or _.";
        }

        if (!prefix.All(c => char.IsLetterOrDigit(c) || c is '_' or '$') || !(char.IsLetter(prefix[0]) || prefix[0] == '_'))
        {
            return "Use only letters, digits, _ and $ in a prefix.";
        }

        return null;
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
