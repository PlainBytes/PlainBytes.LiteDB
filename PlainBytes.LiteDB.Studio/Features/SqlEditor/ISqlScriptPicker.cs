using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform.Storage;

namespace PlainBytes.LiteDB.Studio.Features.SqlEditor;

/// <summary>Asks the user for a script file to open or to save to.</summary>
public interface ISqlScriptPicker
{
    /// <summary>Picks a script to open. Returns its local path, or null if the user cancelled.</summary>
    Task<string?> PickOpenAsync();

    /// <summary>Picks where to save a script. Returns its local path, or null if the user cancelled.</summary>
    /// <param name="suggestedName">The file name the picker suggests, such as <c>Query 1.sql</c>.</param>
    Task<string?> PickSaveAsync(string suggestedName);
}

/// <summary>
/// Picks script files with the platform's file dialogs, through a window's storage provider.
/// Without a window to show them over, or for a file with no local path, it picks nothing.
/// </summary>
public sealed class StorageSqlScriptPicker(Func<TopLevel?> topLevel) : ISqlScriptPicker
{
    private static readonly FilePickerFileType[] FileTypes =
    [
        new("SQL scripts") { Patterns = ["*." + SqlScriptFile.Extension] },
        new("All files") { Patterns = ["*"] },
    ];

    /// <summary>Shows the dialogs over the main window.</summary>
    public StorageSqlScriptPicker()
        : this(static () => Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime { MainWindow: { } window } ? window : null)
    {
    }

    public async Task<string?> PickOpenAsync()
    {
        if (topLevel() is not { } owner)
        {
            return null;
        }

        var files = await owner.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Open script",
            AllowMultiple = false,
            FileTypeFilter = FileTypes,
        });

        return files.Count > 0 ? files[0].TryGetLocalPath() : null;
    }

    public async Task<string?> PickSaveAsync(string suggestedName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(suggestedName);

        if (topLevel() is not { } owner)
        {
            return null;
        }

        var file = await owner.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Save script",
            DefaultExtension = SqlScriptFile.Extension,
            SuggestedFileName = suggestedName,
            FileTypeChoices = FileTypes,
            ShowOverwritePrompt = true,
        });

        return file?.TryGetLocalPath();
    }
}
