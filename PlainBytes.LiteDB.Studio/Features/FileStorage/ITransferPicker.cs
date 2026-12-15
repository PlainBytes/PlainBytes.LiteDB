using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform.Storage;

namespace PlainBytes.LiteDB.Studio.Features.FileStorage;

/// <summary>A file the user picked to upload from or to download to.</summary>
public interface ITransferFile
{
    /// <summary>The file's name without its folder, such as <c>report.pdf</c>.</summary>
    string Name { get; }

    /// <summary>
    /// The file's full path on the local file system, or null when it has none, such as a file
    /// a platform's storage provider only gives as a stream.
    /// </summary>
    string? LocalPath { get; }

    /// <summary>Opens the file to read from its start.</summary>
    Task<Stream> OpenReadAsync();

    /// <summary>Opens the file to write, emptied first.</summary>
    Task<Stream> OpenWriteAsync();

    /// <summary>Deletes the file, such as after a download that did not finish.</summary>
    Task DeleteAsync();
}

/// <summary>Asks the user for the files to upload and where to save a download.</summary>
public interface ITransferPicker
{
    /// <summary>Picks one or more files to upload. Returns none if the user cancelled.</summary>
    Task<IReadOnlyList<ITransferFile>> PickUploadsAsync();

    /// <summary>Picks where to save a download. Returns null if the user cancelled.</summary>
    /// <param name="suggestedName">The name the picker suggests, such as the stored file name.</param>
    Task<ITransferFile?> PickDownloadAsync(string suggestedName);
}

/// <summary>
/// Picks files with the platform's file dialogs, through a window's storage provider. Without a
/// window to show them over, it picks nothing.
/// </summary>
public sealed class StorageTransferPicker(Func<TopLevel?> topLevel) : ITransferPicker
{
    /// <summary>Shows the dialogs over the main window.</summary>
    public StorageTransferPicker()
        : this(static () => Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime { MainWindow: { } window } ? window : null)
    {
    }

    public async Task<IReadOnlyList<ITransferFile>> PickUploadsAsync()
    {
        if (topLevel() is not { } owner)
        {
            return [];
        }

        var files = await owner.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Upload files",
            AllowMultiple = true,
        });

        return [.. files.Select(file => new StorageTransferFile(file))];
    }

    public async Task<ITransferFile?> PickDownloadAsync(string suggestedName)
    {
        if (topLevel() is not { } owner)
        {
            return null;
        }

        var file = await owner.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Download file",
            SuggestedFileName = suggestedName,
            ShowOverwritePrompt = true,
        });

        return file is null ? null : new StorageTransferFile(file);
    }

    private sealed class StorageTransferFile(IStorageFile file) : ITransferFile
    {
        public string Name => file.Name;

        public string? LocalPath => file.TryGetLocalPath();

        public Task<Stream> OpenReadAsync() => file.OpenReadAsync();

        public async Task<Stream> OpenWriteAsync()
        {
            var stream = await file.OpenWriteAsync();
            try
            {
                if (stream.CanSeek)
                {
                    // Some platforms open an existing file without emptying it.
                    stream.SetLength(0);
                }
            }
            catch
            {
                await stream.DisposeAsync();
                throw;
            }

            return stream;
        }

        public Task DeleteAsync() => file.DeleteAsync();
    }
}
