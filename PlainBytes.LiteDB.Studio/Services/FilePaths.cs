namespace PlainBytes.LiteDB.Studio.Services;

/// <summary>How the Studio decides that two file names are the same file.</summary>
public static class FilePaths
{
    /// <summary>Compares normalized paths: ignoring case on Windows and macOS, exactly elsewhere.</summary>
    public static StringComparer Comparer { get; } =
        OperatingSystem.IsWindows() || OperatingSystem.IsMacOS() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    /// <summary>Why a file can't be written: it is an open database or one of its files, in words.</summary>
    public const string DatabaseFileMessage =
        "That file is an open database or a file a database keeps next to it, so writing it would damage the database. Choose another file.";

    /// <summary>
    /// Whether <paramref name="path"/> names the database file <paramref name="database"/>, or a
    /// file the engine keeps next to it (its <c>-log</c> and <c>-tmp</c> files), however either is
    /// spelled and through any symbolic link. A file that does not exist yet is compared by its
    /// folder, resolved, and its name.
    /// </summary>
    public static bool IsDatabaseFile(string path, string database)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentException.ThrowIfNullOrWhiteSpace(database);

        return IsDatabaseFile(path, [database]);
    }

    /// <summary>
    /// Whether <paramref name="path"/> names any of the <paramref name="databases"/> or a file the
    /// engine keeps next to one, as <see cref="IsDatabaseFile(string, string)"/> compares them.
    /// </summary>
    public static bool IsDatabaseFile(string path, IEnumerable<string> databases)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(databases);

        var target = Normalize(path);
        return databases.SelectMany(DatabaseFiles).Any(file => Comparer.Equals(file, target));
    }

    /// <summary>
    /// Whether <paramref name="path"/> names a database open in this process, or a file the engine
    /// keeps next to one: writing it would damage that database.
    /// </summary>
    public static bool IsOpenDatabaseFile(string path) => IsDatabaseFile(path, DatabaseService.OpenFilenames);

    /// <summary>
    /// The database file and its sidecar files, named as the engine names them from the path it
    /// was given and from that path resolved, each normalized.
    /// </summary>
    private static IEnumerable<string> DatabaseFiles(string database)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(database);

        var given = Path.GetFullPath(database);
        foreach (var file in new[] { given, Normalize(given) }.Distinct(Comparer))
        {
            yield return Normalize(file);
            yield return Normalize(Sidecar(file, "-log"));
            yield return Normalize(Sidecar(file, "-tmp"));
        }
    }

    /// <summary>A file next to the database, named as the engine's FileHelper.GetSuffixFile names it.</summary>
    private static string Sidecar(string database, string suffix) =>
        Path.Combine(
            Path.GetDirectoryName(database) ?? string.Empty,
            Path.GetFileNameWithoutExtension(database) + suffix + Path.GetExtension(database));

    /// <summary>The full path with every symbolic link along it resolved.</summary>
    public static string Normalize(string filename)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filename);

        var full = Path.GetFullPath(filename);
        var root = Path.GetPathRoot(full) ?? string.Empty;
        var resolved = root;

        foreach (var part in full[root.Length..].Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries))
        {
            resolved = Path.Combine(resolved, part);
            FileSystemInfo entry = Directory.Exists(resolved) ? new DirectoryInfo(resolved) : new FileInfo(resolved);
            if (entry.Exists && entry.LinkTarget is not null)
            {
                resolved = entry.ResolveLinkTarget(returnFinalTarget: true)?.FullName ?? resolved;
            }
        }

        return Path.TrimEndingDirectorySeparator(resolved);
    }
}
