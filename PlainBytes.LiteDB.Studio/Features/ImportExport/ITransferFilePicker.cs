using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform.Storage;

namespace PlainBytes.LiteDB.Studio.Features.ImportExport;

/// <summary>
/// Asks the user where to export to. The engine writes the file itself, by its path, so the picker
/// answers with a local path. Headless tests answer with a fake.
/// </summary>
public interface ITransferFilePicker
{
    /// <summary>Picks where to save an export. Returns null if the user cancelled.</summary>
    /// <param name="suggestedName">The name the picker suggests, such as <c>orders.json</c>.</param>
    /// <param name="format">The format, for the picker's file type.</param>
    /// <exception cref="NotSupportedException">The place picked is not a local file, so the engine can't write it.</exception>
    Task<string?> PickExportAsync(string suggestedName, TransferFormat format);
}

/// <summary>
/// Picks files with the platform's file dialogs, through a window's storage provider. Without a
/// window to show them over, it picks nothing.
/// </summary>
public sealed class StorageTransferFilePicker(Func<TopLevel?> topLevel) : ITransferFilePicker
{
    /// <summary>Shows the dialogs over the active window, such as the export dialog, or else the main window.</summary>
    public StorageTransferFilePicker()
        : this(static () => Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime lifetime
            ? lifetime.Windows.LastOrDefault(window => window.IsActive) ?? lifetime.MainWindow
            : null)
    {
    }

    public async Task<string?> PickExportAsync(string suggestedName, TransferFormat format)
    {
        if (topLevel() is not { } owner)
        {
            return null;
        }

        var file = await owner.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Export to",
            SuggestedFileName = suggestedName,
            DefaultExtension = format.Extension().TrimStart('.'),
            FileTypeChoices = [FileType(format)],
            ShowOverwritePrompt = true,
        });

        if (file is null)
        {
            return null;
        }

        return file.TryGetLocalPath() ?? throw new NotSupportedException("The place picked is not a file on this computer, so the export can't write to it. Pick a local folder.");
    }

    private static FilePickerFileType FileType(TransferFormat format) => format switch
    {
        TransferFormat.Json => new FilePickerFileType("JSON") { Patterns = ["*.json"], MimeTypes = ["application/json"] },
        _ => new FilePickerFileType("CSV") { Patterns = ["*.csv"], MimeTypes = ["text/csv"] },
    };
}
