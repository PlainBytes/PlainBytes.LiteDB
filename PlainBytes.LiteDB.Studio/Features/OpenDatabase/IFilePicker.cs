using Avalonia.Controls;
using Avalonia.Platform.Storage;

namespace PlainBytes.LiteDB.Studio.Features.OpenDatabase;

/// <summary>Asks the user for a database file.</summary>
public interface IFilePicker
{
    /// <summary>Picks a file to open. Returns its local path, or null if the user cancelled.</summary>
    Task<string?> PickExistingAsync();

    /// <summary>Picks where to create a new file. Returns its local path, or null if the user cancelled.</summary>
    Task<string?> PickNewAsync();
}

/// <summary>Picks files with the platform's file dialogs, through the window's storage provider.</summary>
public sealed class StorageFilePicker(TopLevel topLevel) : IFilePicker
{
    private static readonly FilePickerFileType[] FileTypes =
    [
        new("LiteDB databases") { Patterns = ["*.db", "*.litedb"] },
        new("All files") { Patterns = ["*"] },
    ];

    public async Task<string?> PickExistingAsync()
    {
        var files = await topLevel.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Open database",
            AllowMultiple = false,
            FileTypeFilter = FileTypes,
        });

        return files.Count > 0 ? files[0].TryGetLocalPath() : null;
    }

    public async Task<string?> PickNewAsync()
    {
        var file = await topLevel.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "New database",
            DefaultExtension = "db",
            SuggestedFileName = "database.db",
            FileTypeChoices = FileTypes,
            ShowOverwritePrompt = false,
        });

        return file?.TryGetLocalPath();
    }
}
