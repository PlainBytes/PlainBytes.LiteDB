using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using PlainBytes.LiteDB.Studio.Controls.DocumentResults;
using PlainBytes.LiteDB.Studio.Services;
using PlainBytes.LiteDB.Studio.Shell;

namespace PlainBytes.LiteDB.Studio.Features.FileStorage;

/// <summary>
/// A tab with the files of one file storage, titled with its files collection. It closes with its database.
/// </summary>
public sealed partial class FileStorageViewModel : ObservableObject, IDocument, IDatabaseDocument
{
    private static readonly string[] SizeUnits = ["KB", "MB", "GB", "TB", "PB"];

    public FileStorageViewModel(DatabaseService database, FileStorageName name)
    {
        ArgumentNullException.ThrowIfNull(database);
        ArgumentNullException.ThrowIfNull(name);

        Database = database;
        Store = new FileStorageStore(database, name);
    }

    /// <summary>The columns of the file list, in order.</summary>
    public static IReadOnlyList<string> Columns { get; } = ["_id", "filename", "mimeType", "length", "chunks", "uploadDate", "metadata"];

    /// <summary>The loading state in words.</summary>
    public static string LoadingText => "Loading the files";

    public DatabaseService Database { get; }

    public FileStorageStore Store { get; }

    public FileStorageName Name => Store.Name;

    public string Title => Name.Files;

    /// <summary>The file list, one document per file with the <see cref="Columns"/>.</summary>
    public DocumentResultsViewModel Results { get; } = new();

    /// <summary>The files shown, in id order.</summary>
    public IReadOnlyList<LiteFileInfo<BsonValue>> Files { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsLoaded))]
    public partial bool IsLoading { get; private set; }

    /// <summary>Why the files could not be loaded, in words, or null.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError), nameof(IsLoaded))]
    public partial string? Error { get; private set; }

    public bool HasError => Error is not null;

    /// <summary>Whether the file list shows: not loading and no error.</summary>
    public bool IsLoaded => !IsLoading && Error is null;

    /// <summary>
    /// Lists the files on the database's worker, off the UI thread, and shows them. The first load
    /// also reads the database's collation, so later changes don't wait for it behind a transfer.
    /// A failure shows in <see cref="Error"/>; it is not thrown.
    /// </summary>
    public async Task LoadAsync()
    {
        IsLoading = true;
        Error = null;
        try
        {
            var files = await Store.ListAsync();
            Files = files;
            Results.Show(files.Select(file => (BsonValue)ToDocument(file)), Columns, Caption(files));
        }
        catch (Exception ex)
        {
            Files = [];
            Results.Clear();
            Error = $"The files of {Name.Files} could not be loaded. {ex.Message}";
        }
        finally
        {
            IsLoading = false;
        }
    }

    /// <summary>The file as a row of the file list.</summary>
    public static BsonDocument ToDocument(LiteFileInfo<BsonValue> file)
    {
        ArgumentNullException.ThrowIfNull(file);

        return new BsonDocument
        {
            ["_id"] = file.Id,
            ["filename"] = file.Filename,
            ["mimeType"] = file.MimeType,
            ["length"] = file.Length,
            ["chunks"] = file.Chunks,
            ["uploadDate"] = file.UploadDate,
            ["metadata"] = file.Metadata ?? new BsonDocument(),
        };
    }

    /// <summary>The file count and total size, such as "3 files · 12.4 MB", or "No files".</summary>
    public static string Caption(IReadOnlyCollection<LiteFileInfo<BsonValue>> files)
    {
        ArgumentNullException.ThrowIfNull(files);

        if (files.Count == 0)
        {
            return "No files";
        }

        var count = files.Count == 1 ? "1 file" : string.Create(CultureInfo.InvariantCulture, $"{files.Count:N0} files");
        return $"{count} · {FormatSize(files.Sum(file => file.Length))}";
    }

    /// <summary>A size in bytes in words, such as "512 B" or "12.4 MB", in units of 1,024.</summary>
    public static string FormatSize(long bytes)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(bytes);

        if (bytes < 1024)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{bytes} B");
        }

        var size = (double)bytes;
        var unit = -1;
        while (size >= 1024 && unit < SizeUnits.Length - 1)
        {
            size /= 1024;
            unit++;
        }

        return string.Create(CultureInfo.InvariantCulture, $"{size:0.0} {SizeUnits[unit]}");
    }
}
