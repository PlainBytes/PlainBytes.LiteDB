using CommunityToolkit.Mvvm.Input;

namespace PlainBytes.LiteDB.Studio.Features.FileStorage;

/// <summary>
/// The file storage tab's buttons in the results toolbar, as its
/// <see cref="Controls.DocumentResults.DocumentResultsViewModel.ToolbarContent"/>. A data template
/// in <see cref="FileStorageView"/> shows it.
/// </summary>
public sealed class FileStorageToolbar(
    IAsyncRelayCommand upload,
    IAsyncRelayCommand download,
    IAsyncRelayCommand editMetadata,
    IAsyncRelayCommand delete)
{
    public const string UploadHeader = "Upload files";

    public const string DownloadHeader = "Download file";

    public const string EditMetadataHeader = MetadataEditorViewModel.Title;

    public const string DeleteHeader = "Delete files";

    /// <summary>Uploads one or more files, one after another. Disabled on a read-only database and during a transfer.</summary>
    public IAsyncRelayCommand UploadCommand { get; } = upload;

    /// <summary>Downloads the one selected file. Disabled during a transfer.</summary>
    public IAsyncRelayCommand DownloadCommand { get; } = download;

    /// <summary>Edits the metadata of the one selected file. Disabled on a read-only database.</summary>
    public IAsyncRelayCommand EditMetadataCommand { get; } = editMetadata;

    /// <summary>Deletes the selected files, after asking. Disabled on a read-only database.</summary>
    public IAsyncRelayCommand DeleteCommand { get; } = delete;
}
