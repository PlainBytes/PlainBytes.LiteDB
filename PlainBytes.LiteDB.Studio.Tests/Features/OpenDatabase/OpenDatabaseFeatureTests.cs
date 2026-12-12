using Avalonia.Input;
using AwesomeAssertions;
using PlainBytes.LiteDB.Studio.Features;
using PlainBytes.LiteDB.Studio.Features.OpenDatabase;
using PlainBytes.LiteDB.Studio.Services;
using PlainBytes.LiteDB.Studio.Shell;
using PlainBytes.LiteDB.Studio.Tests.Services;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Features.OpenDatabase;

public sealed class OpenDatabaseFeatureTests : IDisposable
{
    private readonly TempFolder _folder = new();
    private readonly List<OpenDatabaseViewModel> _shown = [];
    private readonly FakeOpener _opener = new();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void It_is_registered_with_the_features()
    {
        FeatureRegistrations.All.Should().ContainSingle(feature => feature is OpenDatabaseFeature);
    }

    [Fact]
    public void It_adds_open_and_new_to_the_file_menu_with_their_shortcuts()
    {
        var registry = new StudioRegistry([Create(_ => _opener)]);

        registry.Menus.Select(menu => (menu.Menu, menu.Header, menu.Group)).Should().Equal(
            ("File", "Open database…", "open"),
            ("File", "New database…", "open"));
        registry.Menus[0].Gesture.Should().Be(new KeyGesture(Key.O, OpenDatabaseFeature.CommandModifier));
        registry.Menus[1].Gesture.Should().Be(new KeyGesture(Key.N, OpenDatabaseFeature.CommandModifier));
    }

    [Theory]
    [InlineData(0, OpenDatabaseMode.OpenExisting)]
    [InlineData(1, OpenDatabaseMode.CreateNew)]
    public async Task Each_item_shows_the_dialog_in_its_mode(int item, OpenDatabaseMode mode)
    {
        var registry = new StudioRegistry([Create(_ => _opener)]);
        var context = new StudioContext(new MainWindowViewModel([]), null);

        registry.Menus[item].CanExecute!(context).Should().BeTrue();
        await registry.Menus[item].Execute(context);

        _shown.Should().ContainSingle().Which.Mode.Should().Be(mode);
    }

    [Fact]
    public async Task Without_an_opener_the_items_are_disabled_and_do_nothing()
    {
        var registry = new StudioRegistry([Create(_ => null)]);
        var context = new StudioContext(new MainWindowViewModel([]), null);

        registry.Menus.Should().OnlyContain(menu => !menu.CanExecute!(context));
        await registry.Menus[0].Execute(context);

        _shown.Should().BeEmpty();
    }

    [Fact]
    public void By_default_the_shell_is_the_opener()
    {
        var registry = new StudioRegistry([new OpenDatabaseFeature()]);

        registry.Menus[0].CanExecute!(new StudioContext(new PlainShell(), null)).Should().BeFalse();
        registry.Menus[0].CanExecute!(new StudioContext(new OpeningShell(), null)).Should().BeTrue();
        registry.Menus[0].CanExecute!(new StudioContext(new MainWindowViewModel([]), null)).Should().BeTrue();
    }

    [Fact]
    public void With_the_shell_open_and_new_database_are_enabled()
    {
        var shell = new MainWindowViewModel([new OpenDatabaseFeature()]);

        shell.Menus.Single().Items.Select(item => item.Header).Should().Equal(OpenDatabaseFeature.OpenHeader, OpenDatabaseFeature.NewHeader);
        shell.Menus.Single().Items.Should().OnlyContain(item => item.Command!.CanExecute(null));
    }

    private OpenDatabaseFeature Create(Func<StudioContext, IDatabaseOpener?> openerFor) =>
        new(
            new RecentFilesStore(_folder.File("recent-files.json")),
            viewModel =>
            {
                _shown.Add(viewModel);
                return Task.CompletedTask;
            },
            openerFor);

    /// <summary>A shell that can open databases, as the main window's shell does.</summary>
    private sealed class OpeningShell : PlainShell, IDatabaseOpener
    {
        public Task OpenAsync(ConnectionOptions options) => Task.CompletedTask;
    }

    /// <summary>A shell that cannot open databases.</summary>
    private class PlainShell : IStudioShell
    {
        public SidebarNode? SelectedNode => null;

        public IReadOnlyList<IDocument> Documents => [];

        public IDocument? ActiveDocument => null;

        public void OpenDocument(IDocument document)
        {
        }

        public IDocument OpenDocument(string kind, SidebarNode? node = null) => throw new KeyNotFoundException(kind);

        public Task<bool> CloseDocumentAsync(IDocument document) => Task.FromResult(true);

        public void InvalidateCommands()
        {
        }

        public void ShowError(string message)
        {
        }
    }
}
