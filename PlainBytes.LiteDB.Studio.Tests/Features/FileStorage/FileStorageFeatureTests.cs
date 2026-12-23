using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AwesomeAssertions;
using CommunityToolkit.Mvvm.Input;
using PlainBytes.LiteDB.Studio.Controls.DocumentResults;
using PlainBytes.LiteDB.Studio.Features;
using CollectionBrowserFeature = PlainBytes.LiteDB.Studio.Features.CollectionBrowser.CollectionBrowserFeature;
using PlainBytes.LiteDB.Studio.Features.FileStorage;
using PlainBytes.LiteDB.Studio.Features.Workspace;
using PlainBytes.LiteDB.Studio.Services;
using PlainBytes.LiteDB.Studio.Shell;
using PlainBytes.LiteDB.Studio.Tests.Services;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Features.FileStorage;

public sealed class FileStorageFeatureTests : IDisposable
{
    private readonly TempFolder _folder = new();
    private readonly FakeDialogs _dialogs = new();

    public void Dispose() => _folder.Dispose();

    [AvaloniaFact]
    public async Task Storage_collections_get_open_file_storage_and_the_browser_stays_their_default()
    {
        var shell = new MainWindowViewModel([new WorkspaceFeature(), new CollectionBrowserFeature(), new FileStorageFeature(_dialogs)]);
        await using var database = new DatabaseService(new ConnectionOptions(_folder.File("unopened.db")));

        foreach (var name in new[] { "_files", "_chunks", "photos_files", "Photos_CHUNKS" })
        {
            var node = new SidebarNode(SidebarNodeKind.Collection, database, name);
            shell.GetSidebarContext(node).Select(item => item.Header).Should().Contain(FileStorageFeature.OpenHeader, name);
            shell.GetSidebarContext(node).Select(item => item.Header).Should().NotContain(FileStorageFeature.OpenDialogHeader, name);
        }

        foreach (var name in new[] { "orders", "files", "chunks_x" })
        {
            shell.GetSidebarContext(new SidebarNode(SidebarNodeKind.Collection, database, name))
                .Select(item => item.Header).Should().NotContain(FileStorageFeature.OpenHeader, name);
        }

        shell.GetSidebarContext(new SidebarNode(SidebarNodeKind.SystemCollection, database, "$cols"))
            .Select(item => item.Header).Should().NotContain(FileStorageFeature.OpenHeader);
        shell.GetSidebarContext(new SidebarNode(SidebarNodeKind.Database, database))
            .Select(item => item.Header).Should().ContainSingle(header => header.StartsWith(FileStorageFeature.OpenHeader, StringComparison.Ordinal))
            .Which.Should().Be(FileStorageFeature.OpenDialogHeader);

        shell.Registry.SidebarContexts.Where(item => item.Header.StartsWith(FileStorageFeature.OpenHeader, StringComparison.Ordinal))
            .Should().HaveCount(2).And.OnlyContain(item => !item.IsDefault);
        var files = new SidebarNode(SidebarNodeKind.Collection, database, "_files");
        shell.GetSidebarDefault(files).Should().NotBeNull();
        new MainWindowViewModel([new FileStorageFeature(_dialogs)]).GetSidebarDefault(files).Should().BeNull();
    }

    [AvaloniaFact]
    public async Task A_chunks_collection_opens_its_storage_once_in_a_tab()
    {
        var file = CreateDatabase("files.db", "photos", 3);
        var shell = new MainWindowViewModel([new WorkspaceFeature(), new FileStorageFeature(_dialogs)]);
        var window = new MainWindow { DataContext = shell };
        window.Show();
        try
        {
            await shell.OpenAsync(new ConnectionOptions(file));
            var database = shell.Workspace.Databases[0].Database;
            var node = new SidebarNode(SidebarNodeKind.Collection, database, "photos_chunks");

            await RunAsync(shell, node, FileStorageFeature.OpenHeader);

            var tab = shell.Documents.Should().ContainSingle().Which.Should().BeOfType<FileStorageViewModel>().Subject;
            await UiWait.UntilAsync(() => tab.IsLoaded);
            tab.Title.Should().Be("photos_files");
            tab.Name.Should().Be(FileStorageName.FromPrefix("photos"));
            tab.Should().BeAssignableTo<IDatabaseDocument>().Which.Database.Should().BeSameAs(database);
            tab.Results.Columns.Should().Equal("_id", "filename", "mimeType", "length", "chunks", "uploadDate", "metadata");
            tab.Results.CountText.Should().Be("3 files · 300.0 KB");
            shell.ActiveDocument.Should().BeSameAs(tab);

            var view = window.GetVisualDescendants().OfType<FileStorageView>().Single();
            view.GetVisualDescendants().OfType<DocumentResultsView>().Should().ContainSingle();
            view.GetVisualDescendants().OfType<TextBlock>().Should().Contain(text => text.Text == "3 files · 300.0 KB" && text.IsEffectivelyVisible);

            await RunAsync(shell, new SidebarNode(SidebarNodeKind.Collection, database, "PHOTOS_files"), FileStorageFeature.OpenHeader);
            shell.Documents.Should().ContainSingle().Which.Should().BeSameAs(tab);

            (await shell.CloseDatabaseAsync(database)).Should().BeTrue();
            shell.Documents.Should().BeEmpty();
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task The_tab_shows_its_loading_state_and_errors_in_words()
    {
        var file = CreateDatabase("files.db", "", 1);
        var shell = new MainWindowViewModel([new WorkspaceFeature(), new FileStorageFeature(_dialogs)]);
        var window = new MainWindow { DataContext = shell };
        window.Show();
        using var gate = new ManualResetEventSlim();
        Task? blocker = null;
        try
        {
            await shell.OpenAsync(new ConnectionOptions(file));
            var database = shell.Workspace.Databases[0].Database;

            blocker = database.Worker.RunAsync(() => gate.Wait());
            var opening = RunAsync(shell, new SidebarNode(SidebarNodeKind.Collection, database, "_files"), FileStorageFeature.OpenHeader);
            Dispatcher.UIThread.RunJobs();

            var tab = shell.Documents.OfType<FileStorageViewModel>().Single();
            tab.IsLoading.Should().BeTrue();
            var view = window.GetVisualDescendants().OfType<FileStorageView>().Single();
            view.GetVisualDescendants().OfType<TextBlock>()
                .Should().Contain(text => text.Text == FileStorageViewModel.LoadingText && text.IsEffectivelyVisible);

            gate.Set();
            await opening;
            tab.IsLoaded.Should().BeTrue();

            // A files collection the engine refuses makes the load fail.
            var broken = new FileStorageViewModel(database, new FileStorageName("x", "$bad", "x_chunks"));
            shell.OpenDocument(broken);
            await broken.LoadAsync();
            Dispatcher.UIThread.RunJobs();

            broken.HasError.Should().BeTrue();
            var brokenView = window.GetVisualDescendants().OfType<FileStorageView>().Single(candidate => candidate.DataContext == broken);
            brokenView.GetVisualDescendants().OfType<TextBlock>()
                .Should().Contain(text => text.Text == broken.Error && text.IsEffectivelyVisible && text.Classes.Contains("error"));
        }
        finally
        {
            gate.Set();
            if (blocker is not null)
            {
                await blocker;
            }

            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task The_database_dialog_lists_the_storages_and_opens_the_chosen_one()
    {
        var file = CreateDatabase("files.db", "", 1);
        using (var database = new LiteDatabase(file))
        {
            database.GetStorage<string>("Photos_files", "Photos_chunks").Upload("p", "p.png", new MemoryStream(new byte[10]));
        }

        var shell = new MainWindowViewModel([new WorkspaceFeature(), new FileStorageFeature(_dialogs)]);
        try
        {
            await shell.OpenAsync(new ConnectionOptions(file));
            var service = shell.Workspace.Databases[0].Database;
            _dialogs.Answer = async viewModel =>
            {
                await UiWait.UntilAsync(() => !viewModel.IsLoading);
                viewModel.Storages.Should().Equal(FileStorageName.Default, new FileStorageName("Photos", "Photos_files", "Photos_chunks"));
                viewModel.Prefix.Should().BeEmpty();
                viewModel.SelectedStorage.Should().Be(FileStorageName.Default);
                viewModel.HasNoStorages.Should().BeFalse();

                viewModel.Prefix = "photos";
                viewModel.SelectedStorage.Should().Be(viewModel.Storages[1]);
                viewModel.Prefix.Should().Be("photos");
                viewModel.OpenCommand.Execute(null);
            };

            await RunAsync(shell, new SidebarNode(SidebarNodeKind.Database, service), FileStorageFeature.OpenDialogHeader);

            _dialogs.Shown.Should().ContainSingle().Which.Result.Should().Be(new FileStorageName("Photos", "Photos_files", "Photos_chunks"));
            var tab = shell.Documents.OfType<FileStorageViewModel>().Should().ContainSingle().Subject;
            await UiWait.UntilAsync(() => tab.IsLoaded);
            tab.Title.Should().Be("Photos_files");
            tab.Results.CountText.Should().Be("1 file · 10 B");

            // The same storage from its collection activates the tab.
            await RunAsync(shell, new SidebarNode(SidebarNodeKind.Collection, service, "Photos_files"), FileStorageFeature.OpenHeader);
            shell.Documents.Should().ContainSingle();
        }
        finally
        {
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task A_database_without_storage_opens_the_default_one_from_the_dialog()
    {
        var file = _folder.CreateDatabase("plain.db", null, "orders");
        var shell = new MainWindowViewModel([new WorkspaceFeature(), new FileStorageFeature(_dialogs)]);
        try
        {
            await shell.OpenAsync(new ConnectionOptions(file));
            var service = shell.Workspace.Databases[0].Database;
            _dialogs.Answer = async viewModel =>
            {
                await UiWait.UntilAsync(() => !viewModel.IsLoading);
                viewModel.Storages.Should().BeEmpty();
                viewModel.HasNoStorages.Should().BeTrue();
                viewModel.CollectionsText.Should().Be("_files and _chunks");
                viewModel.OpenCommand.CanExecute(null).Should().BeTrue();
                viewModel.OpenCommand.Execute(null);
            };

            await RunAsync(shell, new SidebarNode(SidebarNodeKind.Database, service), FileStorageFeature.OpenDialogHeader);

            var tab = shell.Documents.OfType<FileStorageViewModel>().Should().ContainSingle().Subject;
            await UiWait.UntilAsync(() => tab.IsLoaded);
            tab.Name.Should().Be(FileStorageName.Default);
            tab.Title.Should().Be("_files");
            tab.Results.CountText.Should().Be("No files");
        }
        finally
        {
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task Cancelling_the_dialog_opens_nothing()
    {
        var file = _folder.CreateDatabase("plain.db", null, "orders");
        var shell = new MainWindowViewModel([new WorkspaceFeature(), new FileStorageFeature(_dialogs)]);
        try
        {
            await shell.OpenAsync(new ConnectionOptions(file));
            _dialogs.Answer = viewModel =>
            {
                viewModel.CancelCommand.Execute(null);
                return Task.CompletedTask;
            };

            await RunAsync(shell, new SidebarNode(SidebarNodeKind.Database, shell.Workspace.Databases[0].Database), FileStorageFeature.OpenDialogHeader);

            _dialogs.Shown.Should().ContainSingle().Which.Result.Should().BeNull();
            shell.Documents.Should().BeEmpty();
        }
        finally
        {
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaTheory]
    [InlineData("1photos", "A prefix can't start with a digit. Start it with a letter or _.")]
    [InlineData("$photos", "A prefix can't start with $, which is kept for system collections.")]
    [InlineData("my photos", "Use only letters, digits, _ and $ in a prefix.")]
    [InlineData("photos-2", "Use only letters, digits, _ and $ in a prefix.")]
    public async Task An_invalid_prefix_shows_why_in_signal_fail_words(string prefix, string error)
    {
        await using var service = await OpenAsync(_folder.CreateDatabase("plain.db", null, "orders"));
        var viewModel = new OpenFileStorageViewModel(service);
        await viewModel.LoadAsync();
        var dialog = new OpenFileStorageDialog { DataContext = viewModel };
        dialog.Show();
        try
        {
            viewModel.Prefix = prefix;
            Dispatcher.UIThread.RunJobs();

            viewModel.PrefixError.Should().Be(error);
            viewModel.OpenCommand.CanExecute(null).Should().BeFalse();
            viewModel.Resolve().Should().BeNull();
            var text = Find<TextBlock>(dialog, "PrefixErrorText");
            text.IsEffectivelyVisible.Should().BeTrue();
            text.Text.Should().Be(error);
            text.Classes.Should().Contain("error");
            Find<TextBlock>(dialog, "CollectionsText").IsVisible.Should().BeFalse();
            Find<Button>(dialog, "OpenButton").IsEffectivelyEnabled.Should().BeFalse();

            viewModel.Prefix = "photos";
            Dispatcher.UIThread.RunJobs();

            text.IsVisible.Should().BeFalse();
            Find<TextBlock>(dialog, "CollectionsText").Text.Should().Be("photos_files and photos_chunks");
            Find<Button>(dialog, "OpenButton").IsEffectivelyEnabled.Should().BeTrue();
        }
        finally
        {
            dialog.Close();
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("photos")]
    [InlineData("_x")]
    [InlineData("a$1")]
    [InlineData("Ünïcode")]
    public void Valid_prefixes_follow_the_engine_rules(string prefix)
    {
        FileStorageName.CheckPrefix(prefix).Should().BeNull();

        // The engine accepts the collections the prefix names.
        using var database = new LiteDatabase(new MemoryStream());
        var name = FileStorageName.FromPrefix(prefix);
        database.GetStorage<string>(name.Files, name.Chunks).Upload("a", "a.txt", new MemoryStream([1, 2, 3]));
        database.GetCollectionNames().Should().Contain([name.Files, name.Chunks]);
    }

    [Theory]
    [InlineData("1photos")]
    [InlineData("$photos")]
    [InlineData("my photos")]
    [InlineData("photos-2")]
    public void Invalid_prefixes_are_ones_the_engine_refuses(string prefix)
    {
        FileStorageName.CheckPrefix(prefix).Should().NotBeNull();

        using var database = new LiteDatabase(new MemoryStream());
        var name = FileStorageName.FromPrefix(prefix);
        var upload = () => database.GetStorage<string>(name.Files, name.Chunks).Upload("a", "a.txt", new MemoryStream([1, 2, 3]));
        upload.Should().Throw<LiteException>();
    }

    [AvaloniaFact]
    public async Task The_dialog_lists_storages_and_shows_its_states_in_words()
    {
        var file = CreateDatabase("files.db", "photos", 1);
        await using var service = await OpenAsync(file);
        var viewModel = new OpenFileStorageViewModel(service);
        var dialog = new OpenFileStorageDialog { DataContext = viewModel };
        dialog.Show();
        using var gate = new ManualResetEventSlim();
        var blocker = service.Worker.RunAsync(() => gate.Wait());
        try
        {
            var loading = viewModel.LoadAsync();
            Dispatcher.UIThread.RunJobs();

            dialog.Title.Should().Be("Open file storage");
            Find<TextBlock>(dialog, "LoadingText").IsEffectivelyVisible.Should().BeTrue();
            Find<TextBlock>(dialog, "LoadingText").Text.Should().Be(OpenFileStorageViewModel.LoadingText);
            Find<Button>(dialog, "OpenButton").Content.Should().Be("Open file storage");

            gate.Set();
            await loading;
            Dispatcher.UIThread.RunJobs();

            Find<TextBlock>(dialog, "LoadingText").IsEffectivelyVisible.Should().BeFalse();
            Find<TextBlock>(dialog, "NoStoragesText").IsVisible.Should().BeFalse();
            Find<ListBox>(dialog, "StorageList").IsEffectivelyVisible.Should().BeTrue();
            Find<ListBox>(dialog, "StorageList").ItemCount.Should().Be(1);

            Find<ListBox>(dialog, "StorageList").SelectedItem = viewModel.Storages[0];
            Dispatcher.UIThread.RunJobs();
            viewModel.Prefix.Should().Be("photos");
            Find<TextBox>(dialog, "PrefixBox").Text.Should().Be("photos");

            var closed = false;
            dialog.Closed += (_, _) => closed = true;
            Find<Button>(dialog, "OpenButton").Command!.Execute(null);
            Dispatcher.UIThread.RunJobs();
            closed.Should().BeTrue();
            viewModel.Result.Should().Be(FileStorageName.FromPrefix("photos"));
        }
        finally
        {
            gate.Set();
            await blocker;
            dialog.Close();
        }
    }

    [AvaloniaFact]
    public async Task A_failed_storage_list_shows_why_and_still_takes_a_prefix()
    {
        var service = await OpenAsync(_folder.CreateDatabase("plain.db", null, "orders"));
        await service.CloseAsync();
        var viewModel = new OpenFileStorageViewModel(service);
        var dialog = new OpenFileStorageDialog { DataContext = viewModel };
        dialog.Show();
        try
        {
            await viewModel.LoadAsync();
            Dispatcher.UIThread.RunJobs();

            viewModel.LoadError.Should().StartWith("The file storages of plain.db could not be listed.");
            var text = Find<TextBlock>(dialog, "LoadErrorText");
            text.IsEffectivelyVisible.Should().BeTrue();
            text.Classes.Should().Contain("error");
            viewModel.HasNoStorages.Should().BeFalse();
            viewModel.OpenCommand.CanExecute(null).Should().BeTrue();
        }
        finally
        {
            dialog.Close();
        }
    }

    private string CreateDatabase(string name, string prefix, int files)
    {
        var file = _folder.File(name);
        using var database = new LiteDatabase(file);
        var storageName = FileStorageName.FromPrefix(prefix);
        var storage = database.GetStorage<string>(storageName.Files, storageName.Chunks);
        for (var i = 1; i <= files; i++)
        {
            storage.Upload($"file{i}", $"file{i}.bin", new MemoryStream(new byte[100 * 1024]));
        }

        return file;
    }

    private static async Task<DatabaseService> OpenAsync(string file)
    {
        var database = new DatabaseService(new ConnectionOptions(file));
        await database.OpenAsync();
        return database;
    }

    private static Task RunAsync(MainWindowViewModel shell, SidebarNode node, string header) =>
        shell.GetSidebarContext(node).Single(item => item.Header == header)
            .Command.Should().BeAssignableTo<IAsyncRelayCommand>().Subject.ExecuteAsync(null);

    private static T Find<T>(Window window, string name)
        where T : Control =>
        window.GetVisualDescendants().OfType<T>().Single(control => control.Name == name);

    /// <summary>Answers the open dialog with <see cref="Answer"/>, as a user would, and records each one.</summary>
    private sealed class FakeDialogs : IFileStorageDialogs
    {
        public List<OpenFileStorageViewModel> Shown { get; } = [];

        public Func<OpenFileStorageViewModel, Task>? Answer { get; set; }

        public async Task ShowOpenAsync(OpenFileStorageViewModel viewModel)
        {
            Shown.Add(viewModel);
            if (Answer is not null)
            {
                await Answer(viewModel);
            }
        }

        public Task<bool> ConfirmAsync(ConfirmRequest request) => Task.FromResult(false);

        public Task ShowMetadataEditorAsync(MetadataEditorViewModel viewModel) => Task.CompletedTask;
    }
}
