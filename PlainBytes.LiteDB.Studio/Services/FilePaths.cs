namespace PlainBytes.LiteDB.Studio.Services;

/// <summary>How the Studio decides that two file names are the same file.</summary>
public static class FilePaths
{
    /// <summary>Compares normalized paths: ignoring case on Windows and macOS, exactly elsewhere.</summary>
    public static StringComparer Comparer { get; } =
        OperatingSystem.IsWindows() || OperatingSystem.IsMacOS() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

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
