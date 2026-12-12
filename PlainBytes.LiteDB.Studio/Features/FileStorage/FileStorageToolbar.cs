using CommunityToolkit.Mvvm.Input;

namespace PlainBytes.LiteDB.Studio.Features.FileStorage;

/// <summary>
/// The file storage tab's buttons in the results toolbar, as its
/// <see cref="Controls.DocumentResults.DocumentResultsViewModel.ToolbarContent"/>. A data template
/// in <see cref="FileStorageView"/> shows it.
/// </summary>
public sealed class FileStorageToolbar(IAsyncRelayCommand upload, IAsyncRelayCommand download)
{
    public const string UploadHeader = "Upload files";

    public const string DownloadHeader = "Download file";

    /// <summary>Uploads one or more files, one after another. Disabled on a read-only database and during a transfer.</summary>
    public IAsyncRelayCommand UploadCommand { get; } = upload;

    /// <summary>Downloads the one selected file. Disabled during a transfer.</summary>
    public IAsyncRelayCommand DownloadCommand { get; } = download;
}
