using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PlainBytes.LiteDB.Studio.Services;

namespace PlainBytes.LiteDB.Studio.Features.FileStorage;

/// <summary>
/// The open file storage dialog: the storages found in the database, and a prefix box that starts
/// at the default storage, so a database without a storage can still open one. Choosing a storage
/// fills in its prefix. Open sets <see cref="Result"/> and raises <see cref="CloseRequested"/>.
/// </summary>
public sealed partial class OpenFileStorageViewModel : ObservableObject
{
    public OpenFileStorageViewModel(DatabaseService database)
    {
        ArgumentNullException.ThrowIfNull(database);

        Database = database;
    }

    /// <summary>The loading state in words.</summary>
    public static string LoadingText => "Looking for file storages";

    /// <summary>Asks the view to close. <see cref="Result"/> says which storage to open.</summary>
    public event EventHandler? CloseRequested;

    public DatabaseService Database { get; }

    public string DatabaseName => Path.GetFileName(Database.Options.Filename);

    /// <summary>The storages found in the database, the default first.</summary>
    public ObservableCollection<FileStorageName> Storages { get; } = [];

    /// <summary>The storage to open, or null if the dialog was cancelled.</summary>
    public FileStorageName? Result { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNoStorages))]
    public partial bool IsLoading { get; private set; }

    /// <summary>Why the storages could not be listed, in words, or null.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLoadError), nameof(HasNoStorages))]
    public partial string? LoadError { get; private set; }

    public bool HasLoadError => LoadError is not null;

    /// <summary>Whether the database was searched and has no storage.</summary>
    public bool HasNoStorages => !IsLoading && LoadError is null && Storages.Count == 0;

    [ObservableProperty]
    public partial FileStorageName? SelectedStorage { get; set; }

    /// <summary>The prefix of the storage to open. Empty is the default storage.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PrefixError), nameof(HasPrefixError), nameof(CollectionsText))]
    [NotifyCanExecuteChangedFor(nameof(OpenCommand))]
    public partial string Prefix { get; set; } = string.Empty;

    /// <summary>Why the prefix can't name a storage, in words, or null.</summary>
    public string? PrefixError => FileStorageName.CheckPrefix(Prefix.Trim());

    public bool HasPrefixError => PrefixError is not null;

    /// <summary>The collections the prefix opens, such as "_files and _chunks", or empty while it is not valid.</summary>
    public string CollectionsText => Resolve() is { } name ? $"{name.Files} and {name.Chunks}" : string.Empty;

    /// <summary>
    /// Lists the storages on the database's worker, off the UI thread, and selects the one the
    /// prefix names. A failure shows in <see cref="LoadError"/>; it is not thrown.
    /// </summary>
    public async Task LoadAsync()
    {
        IsLoading = true;
        LoadError = null;
        try
        {
            var found = FileStorageName.Detect(await Database.GetCollectionsAsync());
            Storages.Clear();
            foreach (var storage in found)
            {
                Storages.Add(storage);
            }

            SelectedStorage = Find(Prefix.Trim());
        }
        catch (Exception ex)
        {
            Storages.Clear();
            LoadError = $"The file storages of {DatabaseName} could not be listed. {ex.Message} You can still open one by its prefix.";
        }
        finally
        {
            IsLoading = false;
            OnPropertyChanged(nameof(HasNoStorages));
            OnPropertyChanged(nameof(CollectionsText));
        }
    }

    /// <summary>
    /// The storage the prefix names: a storage found in the database, with the case of its
    /// collections, or a new one. Null while the prefix is not valid.
    /// </summary>
    public FileStorageName? Resolve()
    {
        var prefix = Prefix.Trim();
        if (FileStorageName.CheckPrefix(prefix) is not null)
        {
            return null;
        }

        return Find(prefix) ?? FileStorageName.FromPrefix(prefix);
    }

    partial void OnSelectedStorageChanged(FileStorageName? value)
    {
        // Keeps what was typed when it differs only in case.
        if (value is not null && !string.Equals(Prefix.Trim(), value.Prefix, StringComparison.OrdinalIgnoreCase))
        {
            Prefix = value.Prefix;
        }
    }

    partial void OnPrefixChanged(string value)
    {
        var match = Find(value.Trim());
        if (!Equals(SelectedStorage, match))
        {
            SelectedStorage = match;
        }
    }

    private FileStorageName? Find(string prefix) =>
        Storages.FirstOrDefault(storage => string.Equals(storage.Prefix, prefix, StringComparison.OrdinalIgnoreCase));

    private bool CanOpen() => Resolve() is not null;

    [RelayCommand(CanExecute = nameof(CanOpen))]
    private void Open()
    {
        if (Resolve() is not { } name)
        {
            return;
        }

        Result = name;
        CloseRequested?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void Cancel()
    {
        Result = null;
        CloseRequested?.Invoke(this, EventArgs.Empty);
    }
}
