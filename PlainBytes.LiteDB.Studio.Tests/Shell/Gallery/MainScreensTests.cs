using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AwesomeAssertions;
using PlainBytes.LiteDB.Studio.Controls.DocumentResults;
using PlainBytes.LiteDB.Studio.Features;
using PlainBytes.LiteDB.Studio.Features.CollectionBrowser;
using PlainBytes.LiteDB.Studio.Features.DatabaseAdmin;
using PlainBytes.LiteDB.Studio.Features.FileStorage;
using PlainBytes.LiteDB.Studio.Features.ImportExport;
using PlainBytes.LiteDB.Studio.Features.OpenDatabase;
using PlainBytes.LiteDB.Studio.Features.SqlEditor;
using PlainBytes.LiteDB.Studio.Features.SystemCollections;
using PlainBytes.LiteDB.Studio.Features.Workspace;
using PlainBytes.LiteDB.Studio.Services;
using PlainBytes.LiteDB.Studio.Shell;
using PlainBytes.LiteDB.Studio.Shell.Sidebar;
using PlainBytes.LiteDB.Studio.Tests.Features;
using PlainBytes.LiteDB.Studio.Tests.Features.DatabaseAdmin;
using PlainBytes.LiteDB.Studio.Tests.Features.ImportExport;
using PlainBytes.LiteDB.Studio.Tests.Features.OpenDatabase;
using PlainBytes.LiteDB.Studio.Tests.Features.SqlEditor;
using PlainBytes.LiteDB.Studio.Tests.Services;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Shell.Gallery;

/// <summary>
/// Shows the Studio's real screens, the main window with each kind of document and every dialog,
/// in light and dark, and audits each against all the style rules the gallery's families check,
/// at rest and with its controls hovered and pressed. A screen listed in <see cref="StylePending"/>
/// must still break that group's rules. Set STUDIO_GALLERY_DIR to a folder to keep
/// each frame as a PNG there.
/// </summary>
public sealed class MainScreensTests(ITestOutputHelper output) : IDisposable
{
    private const int MainWidth = 1100;
    private const int MainHeight = 800;

    private readonly TempFolder _folder = new();
    private readonly List<Func<Task>> _cleanup = [];

    // Opens a screen's popups once the audit has resolved its theme brushes in a probe window of
    // its own, which would take the focus and close them.
    private Action? _openPopups;

    private static readonly string[] _screens =
    [
        "main", "browser-grid", "browser-json", "browser-indexes", "sql", "files", "properties",
        "open-database", "create-database", "rebuild", "import", "export",
        "sql-plan", "system-collection", "files-image",
        "browser-confirm", "create-index", "json-insert", "json-edit", "name", "file-confirm", "metadata",
        "open-file-storage", "open-file-storage-listed",
        "confirm-replace", "confirm-close", "confirm-save",
        "main-error", "properties-error", "create-database-error", "open-file-storage-error", "create-index-error",
        "rebuild-error", "import-error", "export-error", "system-collection-error",
        "main-empty", "browser-empty", "files-empty", "sql-empty", "open-database-empty", "system-prompt", "system-empty", "files-loading", "system-loading",
        "import-empty", "indexes-empty-short", "sql-empty-small", "files-empty-small",
    ];

    public static TheoryData<string> ScreenNames() => [.. _screens];

    public static TheoryData<string, string> Screens()
    {
        var data = new TheoryData<string, string>();
        foreach (var screen in _screens)
        {
            data.Add(screen, "Light");
            data.Add(screen, "Dark");
        }

        return data;
    }

    public void Dispose() => _folder.Dispose();

    [AvaloniaTheory]
    [MemberData(nameof(Screens))]
    public async Task Each_screen_follows_the_style_rules(string screen, string theme)
    {
        var variant = theme == "Dark" ? ThemeVariant.Dark : ThemeVariant.Light;
        Window? window = null;
        GalleryStage? open = null;
        try
        {
            (window, var popups) = await ShowAsync(screen, variant);
            Settle();
            var gallery = ControlGallery.ForScreen(window);
            gallery.AddStage("rest").AddPopups(popups);
            foreach (var (name, state, pseudoClass) in new[] { ("hover", GalleryState.Hover, ":pointerover"), ("pressed", GalleryState.Pressed, ":pressed") })
            {
                var stage = gallery.AddStage(name, state).AddPopups(popups);
                var targets = Pointable(window);
                stage.Opens(() => ControlGallery.Force(targets, pseudoClass, true), () => ControlGallery.Force(targets, pseudoClass, false));
            }

            // The first text box focused from the keyboard with its text selected, then the first
            // drop-down, so their focused edges, text and selection show.
            if (Focusable<TextBox>(window) is { } box)
            {
                gallery.AddStage("focus-textbox").Opens(
                    () =>
                    {
                        box.Focus(NavigationMethod.Tab);
                        box.SelectAll();
                    },
                    () => box.ClearSelection());
            }

            if (Focusable<ComboBox>(window) is { } combo)
            {
                gallery.AddStage("focus-combobox").Opens(() => combo.Focus(NavigationMethod.Tab), () => { });
            }

            var audit = new StyleAudit(gallery, window);
            _openPopups?.Invoke();
            Settle();
            foreach (var stage in gallery.Stages)
            {
                open = stage;
                stage.Open();
                Settle(stage.SettleFrames);
                Save(window.CaptureRenderedFrame(), screen, theme, stage == gallery.Stages[0] ? null : stage.Name);
                audit.Check(stage);
                stage.Close();
                open = null;
                Settle();
            }

            var violations = audit.Finish();
            output.WriteLine($"{screen} {theme}: {violations.Count} violations");
            foreach (var violation in violations)
            {
                output.WriteLine(violation.ToString());
            }

            StylePending.Verify($"screen {screen}", violations);
        }
        finally
        {
            open?.Close();
            window?.Close();
            foreach (var cleanup in Enumerable.Reverse(_cleanup))
            {
                await cleanup();
            }
        }
    }

    // The first click of a destructive action is a danger button; the dialog it opens confirms it.
    [AvaloniaTheory]
    [InlineData("browser-grid", "DeleteButton")]
    [InlineData("browser-indexes", "DropIndexButton")]
    [InlineData("files", "DeleteButton")]
    public async Task Delete_and_drop_buttons_are_danger_buttons(string screen, string name)
    {
        Window? window = null;
        try
        {
            (window, _) = await ShowAsync(screen, ThemeVariant.Light);
            Settle();
            window.GetVisualDescendants().OfType<Button>().Where(b => b.Name == name && b.IsEffectivelyVisible)
                .Should().ContainSingle().Which.Classes.Should().Contain("danger");
        }
        finally
        {
            window?.Close();
            foreach (var cleanup in Enumerable.Reverse(_cleanup))
            {
                await cleanup();
            }
        }
    }

    // Focused from the keyboard, each control's ring shows in full: nothing that clips, up from the
    // control or from the ring in its template, cuts it.
    [AvaloniaTheory]
    [MemberData(nameof(Screens))]
    public async Task No_focus_ring_is_clipped(string screen, string theme)
    {
        Window? window = null;
        try
        {
            (window, _) = await ShowAsync(screen, theme == "Dark" ? ThemeVariant.Dark : ThemeVariant.Light);
            Settle();
            var cuts = new List<string>();
            int rings = 0;
            foreach (var control in window.GetVisualDescendants().OfType<Control>().Where(c => c.Focusable).ToList())
            {
                // The keys that move through a grid's cells scroll to them, but the focus alone doesn't.
                if (control is DataGridCell { DataContext: { } row } && control.FindAncestorOfType<DataGrid>() is { } grid)
                {
                    grid.ScrollIntoView(row, grid.Columns.FirstOrDefault(c => c.GetCellContent(row)?.FindAncestorOfType<DataGridCell>() == control));
                    Settle(2);
                }

                // A control can be gone or hidden once another has had the focus. One that has the
                // focus already, as a dialog's first button, shows its ring once it gets it by key.
                window.FocusManager!.Focus(null);
                if (!control.IsAttachedToVisualTree() || !control.IsEffectivelyVisible || !control.IsEffectivelyEnabled || !control.Focus(NavigationMethod.Tab))
                {
                    continue;
                }

                Settle(2);
                var found = FocusRings(control).ToList();
                output.WriteLine($"{Describe(control)}: {found.Count} rings");
                rings += found.Count;
                cuts.AddRange(found.SelectMany(ring => Cuts(ring, window, ClipsItself(control) ? control : null)).Select(cut => $"{Describe(control)}: {cut}"));
            }

            cuts.ForEach(output.WriteLine);
            rings.Should().BePositive("the screen has controls to focus");
            cuts.Should().BeEmpty();
        }
        finally
        {
            window?.Close();
            foreach (var cleanup in Enumerable.Reverse(_cleanup))
            {
                await cleanup();
            }
        }
    }

    // A screen reader says what a row, a tab or a strip of tabs shows: not nothing, the type of its
    // view model or a whole document.
    [AvaloniaTheory]
    [MemberData(nameof(ScreenNames))]
    public async Task Each_row_and_tab_has_an_accessible_name(string screen)
    {
        Window? window = null;
        try
        {
            (window, var popups) = await ShowAsync(screen, ThemeVariant.Light);
            Settle();
            _openPopups?.Invoke();
            Settle();
            var items = Items([window, .. popups.Select(popup => popup.Root()!)]).ToList();
            foreach (var combo in window.GetVisualDescendants().OfType<ComboBox>().Where(c => c.IsEffectivelyVisible && c.IsEffectivelyEnabled).ToList())
            {
                combo.IsDropDownOpen = true;
                Settle();
                items.AddRange(combo.GetRealizedContainers());
                combo.IsDropDownOpen = false;
            }

            var nameless = new List<string>();
            foreach (var item in items.Concat(window.GetVisualDescendants().OfType<TabStrip>().Where(strip => strip.IsEffectivelyVisible)))
            {
                var name = ControlAutomationPeer.CreatePeerForElement(item).GetName();
                var line = $"{item.GetType().Name} of {item.DataContext?.GetType().Name}: \"{name}\"";
                output.WriteLine(line);
                if (string.IsNullOrWhiteSpace(name) || name.Contains('\n') || (item.DataContext is { } data and not string && name.Contains(data.GetType().Name, StringComparison.Ordinal)))
                {
                    nameless.Add(line);
                }
            }

            nameless.Should().BeEmpty();

            // The rows each of these screens is here for, so an empty list can't pass.
            var rows = items.Select(item => item.DataContext).OfType<object>().Select(data => data.GetType()).ToHashSet();
            Type[] expected = screen switch
            {
                "main" => [typeof(DatabaseNodeViewModel), typeof(GroupNodeViewModel), typeof(CollectionNodeViewModel)],
                "browser-json" => [typeof(CollectionBrowserViewModel), typeof(JsonEntry)],
                "sql" => [typeof(SqlEditorViewModel), typeof(QueryHistoryItem), typeof(StatementResult), typeof(SqlCompletionData)],
                "open-database" => [typeof(RecentFileItem)],
                "open-file-storage-listed" => [typeof(FileStorageName)],
                _ => [],
            };
            expected.Should().BeSubsetOf(rows);
        }
        finally
        {
            window?.Close();
            foreach (var cleanup in Enumerable.Reverse(_cleanup))
            {
                await cleanup();
            }
        }
    }

    // A screen reader says what each input and each group of choices is for. The text box inside another input takes the
    // focus, so it needs the name as well.
    [AvaloniaTheory]
    [MemberData(nameof(ScreenNames))]
    public async Task Each_input_has_an_accessible_name(string screen)
    {
        Window? window = null;
        try
        {
            (window, _) = await ShowAsync(screen, ThemeVariant.Light);
            Settle();
            var nameless = new List<string>();
            foreach (var input in window.GetVisualDescendants().OfType<Control>().Where(c => c is TextBox or ComboBox or AutoCompleteBox or NumericUpDown or CheckBox or StackPanel && (c is not StackPanel || c.Classes.Contains("radios")) && c.IsEffectivelyVisible && c.IsEffectivelyEnabled))
            {
                var line = $"{Describe(input)}: \"{ControlAutomationPeer.CreatePeerForElement(input).GetName()}\"";
                output.WriteLine(line);
                if (line.EndsWith(": \"\"", StringComparison.Ordinal))
                {
                    nameless.Add(line);
                }
            }

            nameless.Should().BeEmpty();
        }
        finally
        {
            window?.Close();
            foreach (var cleanup in Enumerable.Reverse(_cleanup))
            {
                await cleanup();
            }
        }
    }

    [AvaloniaFact]
    public async Task The_storage_and_recent_file_rows_are_named_by_both_their_lines()
    {
        var windows = new List<Window>();
        try
        {
            var (storages, _) = await ShowAsync("open-file-storage-listed", ThemeVariant.Light);
            windows.Add(storages);
            var (recent, _) = await ShowAsync("open-database", ThemeVariant.Light);
            windows.Add(recent);
            Settle();

            Names(storages).Should().Equal("_files, _chunks", "photos_files, photos_chunks");
            Name(storages.GetVisualDescendants().OfType<ListBox>().Single()).Should().Be("File storages");
            Names(recent).Should().Equal($"shop.db, {Path.GetDirectoryName(Database())}");
        }
        finally
        {
            windows.ForEach(window => window.Close());
            foreach (var cleanup in Enumerable.Reverse(_cleanup))
            {
                await cleanup();
            }
        }

        static IEnumerable<string> Names(Window window) => Items([window]).Where(item => item is not TabStripItem).Select(Name);
        static string Name(Control control) => ControlAutomationPeer.CreatePeerForElement(control).GetName();
    }

    private static IEnumerable<Control> Items(IEnumerable<Control> roots) =>
        roots.SelectMany(root => root.GetVisualDescendants()).OfType<Control>()
            .Where(c => c is ListBoxItem or TreeViewItem or TabStripItem && c.IsEffectivelyVisible);

    // Text that clips to its own bounds, so the theme's ring round it never shows: the code
    // editor's text, where the caret marks the focus, and selectable text.
    private static bool ClipsItself(Control control) => control is AvaloniaEdit.Editing.TextArea or SelectableTextBlock;

    // The borders that draw a focused control's ring: in its adorner, or in the part of its
    // template that is the ring, as a field's or a splitter's grip's.
    private static IEnumerable<Border> FocusRings(Control control)
    {
        var adorners = AdornerLayer.GetAdornerLayer(control)?.Children.Where(a => AdornerLayer.GetAdornedElement(a) is { } adorned && (adorned == control || control.IsVisualAncestorOf(adorned))) ?? [];
        var parts = control.GetVisualDescendants().OfType<Control>().Where(c => c.Name == "Ring" && c.TemplatedParent == control);
        return adorners.Concat(parts)
            .SelectMany(c => c.GetSelfAndVisualDescendants()).OfType<Border>()
            .Where(b => b.IsEffectivelyVisible && b.BorderBrush is not null && b.BorderThickness != default)
            .Distinct();
    }

    // What cuts the ring. An adorner is drawn in the adorner layer, but with the clip of the
    // control it adorns. The ring of a control that clips itself isn't checked further.
    private static IEnumerable<string> Cuts(Border ring, Window window, Control? clipsItself)
    {
        if (clipsItself is not null)
        {
            clipsItself.ClipToBounds.Should().BeTrue("a control that no longer clips itself is checked as the others are");
            yield break;
        }

        var clippers = ring.GetVisualAncestors().ToList();
        if (clippers.OfType<Control>().Prepend(ring).FirstOrDefault(c => AdornerLayer.GetAdornedElement(c) is not null) is { } adorner
            && AdornerLayer.GetIsClipEnabled(adorner))
        {
            clippers.AddRange(AdornerLayer.GetAdornedElement(adorner)!.GetSelfAndVisualAncestors());
        }

        var bounds = InWindow(ring);
        foreach (var clipper in clippers.Distinct().Where(c => c.ClipToBounds || c == window))
        {
            var clip = InWindow(clipper).Inflate(0.01);
            if (!clip.Contains(bounds))
            {
                yield return $"ring {bounds} is cut by {Describe(clipper)} at {InWindow(clipper)}";
            }
        }

        Rect InWindow(Visual visual) => new Rect(visual.Bounds.Size).TransformToAABB(visual.TransformToVisual(window)!.Value);
    }

    private static string Describe(Visual visual) =>
        $"{visual.GetType().Name}{(visual is Control { Name: { Length: > 0 } name } ? "#" + name : string.Empty)}{((visual as ContentControl)?.Content is string text ? $" \"{text}\"" : string.Empty)}";

    // The controls a pointer can rest on or press, as the gallery forces them: buttons, items,
    // column headers, menu bar items and splitters. Scroll bars are template parts of their
    // scrollers, so they take the state with them.
    private static List<Control> Pointable(Window window) =>
        window.GetVisualDescendants().OfType<Control>()
            .Where(c => c.IsEffectivelyVisible
                && (c is ScrollBar or ListBoxItem or TreeViewItem or DataGridRow or DataGridColumnHeader
                    || (c.TemplatedParent is null && c is Button or GridSplitter or TextBox or ComboBox or AutoCompleteBox or MenuItem { Parent: Menu })))
            .ToList();

    private static T? Focusable<T>(Window window) where T : Control =>
        window.GetVisualDescendants().OfType<T>().FirstOrDefault(c => c.IsEffectivelyVisible && c.IsEffectivelyEnabled && c.TemplatedParent is null);

    private Task<(Window Window, IReadOnlyList<GalleryPopup> Popups)> ShowAsync(string screen, ThemeVariant variant) => screen switch
    {
        "main" => MainAsync(variant),
        "browser-grid" => BrowserAsync(variant, DocumentResultsMode.Grid, indexes: false),
        "browser-json" => BrowserAsync(variant, DocumentResultsMode.Json, indexes: false),
        "browser-indexes" => BrowserAsync(variant, DocumentResultsMode.Grid, indexes: true),
        "sql" => SqlAsync(variant),
        "files" => FilesAsync(variant),
        "properties" => PropertiesAsync(variant),
        "open-database" => OpenDatabaseAsync(variant, OpenDatabaseMode.OpenExisting),
        "create-database" => OpenDatabaseAsync(variant, OpenDatabaseMode.CreateNew),
        "rebuild" => RebuildAsync(variant),
        "import" => ImportAsync(variant),
        "export" => ExportAsync(variant),
        "sql-plan" => SqlPlanAsync(variant),
        "system-collection" => SystemCollectionAsync(variant),
        "files-image" => FilesAsync(variant, image: true),
        "browser-confirm" => DialogAsync(new Studio.Features.CollectionBrowser.ConfirmDialog(), new Studio.Features.CollectionBrowser.ConfirmRequest("Delete documents", "Delete 3 documents from customers? This can't be undone.", "Delete documents"), variant),
        "create-index" => DialogAsync(new CreateIndexDialog(), new CreateIndexViewModel("customers", (_, _, _) => Task.FromResult<string?>(null)), variant),
        "json-insert" => DialogAsync(new JsonEditorDialog(), new JsonEditorViewModel("Insert document into customers", "Insert document", string.Empty, _ => Task.FromResult<string?>(null)), variant),
        "json-edit" => DialogAsync(
            new JsonEditorDialog(),
            new JsonEditorViewModel("Edit document in customers", "Save document", "{\n  \"_id\": 2,\n  \"name\": \"Customer 2\",\n  \"city\": \"Prague\"\n}", _ => Task.FromResult<string?>(null)),
            variant),
        "name" => DialogAsync(new NameDialog(), new NameDialogViewModel("Rename collection customers", "Rename collection", "customers", _ => Task.FromResult<string?>(null)), variant),
        "file-confirm" => DialogAsync(
            new Studio.Features.FileStorage.ConfirmDialog(),
            new Studio.Features.FileStorage.ConfirmRequest("Delete files", "Delete notes.txt from _files? This can't be undone.", "Delete files", "Cancel"),
            variant),
        "metadata" => DialogAsync(new MetadataEditorDialog(), new MetadataEditorViewModel("notes.txt", new BsonDocument { ["author"] = "Ada", ["tags"] = new BsonArray { "shopping" } }, _ => Task.FromResult(true)), variant),
        "open-file-storage" => OpenFileStorageAsync(variant, Database()),
        "open-file-storage-listed" => OpenFileStorageAsync(variant, StorageDatabase()),
        "confirm-replace" => DialogAsync(
            new ConfirmReplaceDialog(),
            new Studio.Features.ImportExport.ConfirmRequest("Replace file", "customers.json already exists. Replace it?", "Replace", "Cancel"),
            variant),
        "confirm-close" => DialogAsync(new ConfirmCloseDialog("Query 1 · shop.db"), null, variant),
        "confirm-save" => DialogAsync(new ConfirmSaveDialog("Query 1"), null, variant),
        "main-error" => MainErrorAsync(variant),
        "properties-error" => PropertiesAsync(variant, error: true),
        "create-database-error" => CreateDatabaseErrorAsync(variant),
        "open-file-storage-error" => OpenFileStorageErrorAsync(variant),
        "create-index-error" => CreateIndexErrorAsync(variant),
        "rebuild-error" => RebuildAsync(variant, error: true),
        "import-error" => ImportAsync(variant, error: true),
        "export-error" => ExportErrorAsync(variant),
        "system-collection-error" => SystemCollectionErrorAsync(variant),
        "main-empty" => MainEmptyAsync(variant),
        "browser-empty" => BrowserEmptyAsync(variant),
        "files-empty" => FilesEmptyAsync(variant, loading: false),
        "files-loading" => FilesEmptyAsync(variant, loading: true),
        "sql-empty" => SqlEmptyAsync(variant),
        "sql-empty-small" => SmallAsync(SqlEmptyAsync(variant)),
        "files-empty-small" => SmallAsync(FilesEmptyAsync(variant, loading: false)),
        "indexes-empty-short" => IndexesEmptyShortAsync(variant),
        "import-empty" => ImportEmptyAsync(variant),
        "open-database-empty" => DialogAsync(new OpenDatabaseDialog(), new OpenDatabaseViewModel(new FakeOpener(), new RecentFilesStore(_folder.File("recent-files.json")), OpenDatabaseMode.OpenExisting), variant),
        "system-prompt" => SystemQueryAsync(variant, null, loading: false),
        "system-empty" => SystemQueryAsync(variant, "SELECT $ FROM customers WHERE _id = 0", loading: false),
        "system-loading" => SystemQueryAsync(variant, "SELECT $ FROM customers", loading: true),
        _ => throw new ArgumentOutOfRangeException(nameof(screen), screen, null),
    };

    // The main window as it starts: no database and no tab.
    private async Task<(Window, IReadOnlyList<GalleryPopup>)> MainEmptyAsync(ThemeVariant variant)
    {
        var shell = new MainWindowViewModel([new OpenDatabaseFeature(new RecentFilesStore(_folder.File("recent-files.json")), _ => Task.CompletedTask, context => context.Shell as IDatabaseOpener), new WorkspaceFeature()]);
        var window = new MainWindow { DataContext = shell, Width = MainWidth, Height = MainHeight, RequestedThemeVariant = variant };
        _cleanup.Add(shell.ShutdownAsync);
        window.Show();
        await Task.Yield();
        return (window, []);
    }

    // The collection browser when its filter finds nothing.
    private async Task<(Window, IReadOnlyList<GalleryPopup>)> BrowserEmptyAsync(ThemeVariant variant)
    {
        var (window, popups) = await BrowserAsync(variant, DocumentResultsMode.Grid, indexes: false);
        var browser = window.GetVisualDescendants().OfType<CollectionBrowserView>().Select(view => view.DataContext).OfType<CollectionBrowserViewModel>().Single();
        browser.FilterText = "$._id = 0";
        await browser.LoadAsync();
        browser.Results.ShowsEmpty.Should().BeTrue();
        return (window, popups);
    }

    private async Task<(Window, IReadOnlyList<GalleryPopup>)> FilesEmptyAsync(ThemeVariant variant, bool loading)
    {
        var (shell, window) = await MainWindowAsync(variant, new WorkspaceFeature(), new FileStorageFeature(new NoFileDialogs()));
        var database = shell.Workspace.Databases[0].Database;
        var tab = await FileStorageFeature.OpenAsync(shell, database, FileStorageName.Default, dialogs: new NoFileDialogs());
        if (loading)
        {
            Block(database);
            var load = tab!.LoadAsync();
            _cleanup.Insert(1, () => load);
            await Waits.SpinnerAsync(window, FileStorageViewModel.LoadingText);
        }

        return (window, []);
    }

    // The SQL editor before its first run, with an empty history.
    private async Task<(Window, IReadOnlyList<GalleryPopup>)> SqlEmptyAsync(ThemeVariant variant)
    {
        var history = new QueryHistoryStore(_folder.File("query-history.json"));
        var (shell, window) = await MainWindowAsync(variant, new WorkspaceFeature(), new SqlEditorFeature(null, history, confirmSave: SqlEditorPrompts.DontSave));
        var query = (SqlEditorViewModel)shell.OpenDocument(SqlEditorFeature.DocumentKind, shell.Workspace.Databases[0].Node);
        query.History.IsOpen = true;
        await UiWait.UntilAsync(() => query.History.IsEmpty);
        return (window, []);
    }

    // The screen in a small window, whose panes still hold their empty states.
    private static async Task<(Window, IReadOnlyList<GalleryPopup>)> SmallAsync(Task<(Window Window, IReadOnlyList<GalleryPopup> Popups)> screen)
    {
        var (window, popups) = await screen;
        (window.Width, window.Height) = (900, 560);
        Settle();
        return (window, popups);
    }

    // The indexes of a collection that is gone, in a pane with just enough room under the column heads.
    private async Task<(Window, IReadOnlyList<GalleryPopup>)> IndexesEmptyShortAsync(ThemeVariant variant)
    {
        var (window, popups) = await BrowserAsync(variant, DocumentResultsMode.Grid, indexes: true);
        var indexes = window.GetVisualDescendants().OfType<IndexListView>().Single();
        var viewModel = (IndexListViewModel)indexes.DataContext!;
        await UiWait.UntilAsync(() => viewModel is { IsLoaded: true, IsLoading: false });
        viewModel.Repoint("gone");
        await viewModel.LoadAsync();
        viewModel.ShowsEmpty.Should().BeTrue();
        Settle();
        window.Height += 180 - indexes.GetVisualDescendants().OfType<DataGrid>().Single().Bounds.Height;
        Settle();
        return (window, popups);
    }

    // The import dialog after the preview of a file without documents.
    private async Task<(Window, IReadOnlyList<GalleryPopup>)> ImportEmptyAsync(ThemeVariant variant)
    {
        var (window, popups) = await ImportAsync(variant);
        var viewModel = (ImportViewModel)window.DataContext!;
        viewModel.Filename = _folder.File("none.json");
        await File.WriteAllTextAsync(viewModel.Filename, "[]", TestContext.Current.CancellationToken);
        await viewModel.PreviewCommand.ExecuteAsync(null);
        viewModel.HasPreview.Should().BeTrue();
        return (window, popups);
    }

    // The $query tab: asking for its query, or once it ran one, or while it does.
    private async Task<(Window, IReadOnlyList<GalleryPopup>)> SystemQueryAsync(ThemeVariant variant, string? sql, bool loading)
    {
        var (shell, window) = await MainWindowAsync(variant, new WorkspaceFeature(), new SystemCollectionsFeature());
        var database = shell.Workspace.Databases[0].Database;
        await shell.GetSidebarDefault(new SidebarNode(SidebarNodeKind.SystemCollection, database, "$query"))!.ExecuteAsync(null);
        var tab = shell.ActiveDocument.Should().BeOfType<SystemCollectionViewModel>().Subject;
        if (sql is null)
        {
            return (window, []);
        }

        tab.ParameterText = sql;
        if (loading)
        {
            Block(database);
        }

        var load = tab.LoadCommand.ExecuteAsync(null);
        if (loading)
        {
            _cleanup.Insert(1, () => load);
            await Waits.SpinnerAsync(window, SystemCollectionViewModel.LoadingText);
        }
        else
        {
            await load;
        }

        return (window, []);
    }

    // Keeps the database's worker busy until the test cleans up.
    private void Block(DatabaseService database)
    {
        var gate = new ManualResetEventSlim();
        var blocker = database.Worker.RunAsync(() => gate.Wait());
        _cleanup.Add(async () =>
        {
            gate.Set();
            await blocker;
            gate.Dispose();
        });
    }

    // The error banner over an empty window, its message long enough to wrap.
    private async Task<(Window, IReadOnlyList<GalleryPopup>)> MainErrorAsync(ThemeVariant variant)
    {
        var (shell, window) = await MainWindowAsync(variant, new WorkspaceFeature());
        shell.ShowError("The collection customers could not be dropped. Another tab has an open transaction on this database: commit or roll it back there, then drop the collection again.");
        Settle();
        return (window, []);
    }

    private async Task<(Window, IReadOnlyList<GalleryPopup>)> CreateDatabaseErrorAsync(ThemeVariant variant)
    {
        var (window, popups) = await OpenDatabaseAsync(variant, OpenDatabaseMode.CreateNew);
        var viewModel = (OpenDatabaseViewModel)window.DataContext!;
        viewModel.Filename = _folder.File("new.db");
        viewModel.InitialSizeText = "lots";
        return (window, popups);
    }

    private async Task<(Window, IReadOnlyList<GalleryPopup>)> OpenFileStorageErrorAsync(ThemeVariant variant)
    {
        var (window, popups) = await OpenFileStorageAsync(variant, StorageDatabase());
        ((OpenFileStorageViewModel)window.DataContext!).Prefix = "1photos";
        return (window, popups);
    }

    private static async Task<(Window, IReadOnlyList<GalleryPopup>)> CreateIndexErrorAsync(ThemeVariant variant)
    {
        var viewModel = new CreateIndexViewModel("customers", (_, _, _) => Task.FromResult<string?>(null)) { Name = "by name" };
        await viewModel.SaveCommand.ExecuteAsync(null);
        return await DialogAsync(new CreateIndexDialog(), viewModel, variant);
    }

    private async Task<(Window, IReadOnlyList<GalleryPopup>)> ExportErrorAsync(ThemeVariant variant)
    {
        var viewModel = ExportViewModel.ForQuery(await ServiceAsync(), "DELETE customers", new ExportViewModelTests.FakePicker(), _ => Task.FromResult(false));
        viewModel.Format = TransferFormat.Csv;
        viewModel.Filename = _folder.File("query.csv");
        await viewModel.ExportCommand.ExecuteAsync(null);
        return await DialogAsync(new ExportDialog(), viewModel, variant);
    }

    private async Task<(Window, IReadOnlyList<GalleryPopup>)> SystemCollectionErrorAsync(ThemeVariant variant)
    {
        var (shell, window) = await MainWindowAsync(variant, new WorkspaceFeature(), new SystemCollectionsFeature());
        await shell.GetSidebarDefault(new SidebarNode(SidebarNodeKind.SystemCollection, shell.Workspace.Databases[0].Database, "$file"))!.ExecuteAsync(null);
        var tab = shell.ActiveDocument.Should().BeOfType<SystemCollectionViewModel>().Subject;
        tab.ParameterText = "orders.json";
        await tab.LoadCommand.ExecuteAsync(null);
        return (window, []);
    }

    // The main window with every feature's menus, a database open, its tree expanded and a
    // collection selected.
    private async Task<(Window, IReadOnlyList<GalleryPopup>)> MainAsync(ThemeVariant variant)
    {
        var (_, window) = await MainWindowAsync(
            variant,
            new OpenDatabaseFeature(new RecentFilesStore(_folder.File("recent-files.json")), _ => Task.CompletedTask, context => context.Shell as IDatabaseOpener),
            new WorkspaceFeature(),
            new CollectionBrowserFeature(),
            new FileStorageFeature(new NoFileDialogs()),
            new SqlEditorFeature(null, confirmSave: SqlEditorPrompts.DontSave),
            new DatabaseAdminFeature(new FakeAdminDialogs(_ => Task.CompletedTask), null),
            new SystemCollectionsFeature());
        ExpandTree(window);
        var tree = window.GetVisualDescendants().OfType<TreeView>().Single();
        tree.SelectedItem = window.GetVisualDescendants().OfType<TreeViewItem>()
            .Select(item => item.DataContext)
            .OfType<CollectionNodeViewModel>()
            .First(node => node.Name == "customers");
        Settle();
        return (window, []);
    }

    // The collection browser on a collection of documents, in grid or JSON mode with a row
    // selected, or on its indexes.
    private async Task<(Window, IReadOnlyList<GalleryPopup>)> BrowserAsync(ThemeVariant variant, DocumentResultsMode mode, bool indexes)
    {
        var (shell, window) = await MainWindowAsync(variant, new WorkspaceFeature(), new CollectionBrowserFeature());
        var node = new SidebarNode(SidebarNodeKind.Collection, shell.Workspace.Databases[0].Database, "customers");
        await shell.Sidebar.RunDefaultAsync(node);
        var browser = shell.Documents.OfType<CollectionBrowserViewModel>().Single();
        await UiWait.UntilAsync(() => browser.CurrentPage is not null);
        if (indexes)
        {
            browser.IsIndexesShown = true;
            await UiWait.UntilAsync(() => window.GetVisualDescendants().OfType<IndexListView>().Any(v => v.IsEffectivelyVisible));
        }
        else
        {
            browser.Results.Mode = mode;
            Settle();
            browser.Results.Select([1]);
        }

        ExpandTree(window);
        return (window, []);
    }

    // The SQL editor after a run of two statements, its results on show, the history panel open on
    // that run and one that failed, and the completion list open on a word.
    private async Task<(Window, IReadOnlyList<GalleryPopup>)> SqlAsync(ThemeVariant variant)
    {
        var history = new QueryHistoryStore(_folder.File("query-history.json"));
        history.Add(Database(), new QueryHistoryEntry("SELECT $ FORM customers;", DateTimeOffset.Now.AddMinutes(-5), Failed: true));
        var (shell, window) = await MainWindowAsync(variant, new WorkspaceFeature(), new SqlEditorFeature(null, history, confirmSave: SqlEditorPrompts.DontSave));
        var query = (SqlEditorViewModel)shell.OpenDocument(SqlEditorFeature.DocumentKind, shell.Workspace.Databases[0].Node);
        query.Text = "SELECT COUNT(*) FROM customers;\nSELECT $ FROM customers;\n";
        Settle();
        await query.RunAsync();
        await UiWait.UntilAsync(() => query.StatementResults.Count == 2);
        query.SelectedResult = query.StatementResults[^1];
        query.History.IsOpen = true;
        await UiWait.UntilAsync(() => query.History.Entries.Count == 2);
        Settle();

        var view = window.GetVisualDescendants().OfType<SqlEditorView>().Single();
        _openPopups = () =>
        {
            window.Activate();
            view.TextArea.Focus();
            view.Editor.CaretOffset = view.Editor.Document.TextLength;
            window.KeyTextInput("SEL");
            window.KeyPress(Key.Space, RawInputModifiers.Control, PhysicalKey.None, null);
            window.KeyRelease(Key.Space, RawInputModifiers.Control, PhysicalKey.None, null);
            Settle();
            view.Completion.Should().NotBeNull("Ctrl+Space opens the completion list");
        };
        return (window, [new GalleryPopup("Completion", () => view.Completion?.Child as Control)]);
    }

    // File storage with a few files stored and a text file's preview on show.
    private async Task<(Window, IReadOnlyList<GalleryPopup>)> FilesAsync(ThemeVariant variant, bool image = false)
    {
        var (shell, window) = await MainWindowAsync(variant, new WorkspaceFeature(), new FileStorageFeature(new NoFileDialogs()));
        var tab = await FileStorageFeature.OpenAsync(shell, shell.Workspace.Databases[0].Database, FileStorageName.Default, dialogs: new NoFileDialogs());
        tab.Should().NotBeNull();
        foreach (var (name, text) in new[] { ("notes.txt", "Remember the milk.\nAnd the bread."), ("orders.json", "{ \"orders\": 3 }"), ("readme.md", "# Studio") })
        {
            await tab!.Store.UploadAsync(name, name, new MemoryStream(System.Text.Encoding.UTF8.GetBytes(text)), stop: TestContext.Current.CancellationToken);
        }

        if (image)
        {
            await tab!.Store.UploadAsync("swatch.png", "swatch.png", new MemoryStream(Png(160, 96)), stop: TestContext.Current.CancellationToken);
        }

        await tab!.LoadAsync();
        var index = image ? tab.Files.ToList().FindIndex(f => f.Id.AsString == "swatch.png") : 0;
        tab.Results.Select([index]);
        await UiWait.UntilAsync(() => image ? tab.Preview.IsImage : tab.Preview.IsText);
        return (window, []);
    }

    // The database properties panel.
    private async Task<(Window, IReadOnlyList<GalleryPopup>)> PropertiesAsync(ThemeVariant variant, bool error = false)
    {
        var (shell, window) = await MainWindowAsync(variant, new WorkspaceFeature(), new DatabaseAdminFeature(new FakeAdminDialogs(_ => Task.CompletedTask), null));
        var node = shell.Workspace.Databases[0].Node;
        var command = (CommunityToolkit.Mvvm.Input.IAsyncRelayCommand)shell.GetSidebarContext(node)
            .Single(item => item.Header == DatabaseAdminFeature.PropertiesHeader).Command!;
        await command.ExecuteAsync(null);
        var properties = shell.ActiveDocument.Should().BeOfType<DatabasePropertiesViewModel>().Subject;
        await UiWait.UntilAsync(() => window.GetVisualDescendants().OfType<DatabasePropertiesView>().Any(v => v.IsEffectivelyVisible));
        if (error)
        {
            properties.LimitSizeText = "1";
            await properties.SaveCommand.ExecuteAsync(null);
        }

        return (window, []);
    }

    private async Task<(Window, IReadOnlyList<GalleryPopup>)> OpenDatabaseAsync(ThemeVariant variant, OpenDatabaseMode mode)
    {
        var recent = new RecentFilesStore(_folder.File("recent-files.json"));
        recent.Add(new ConnectionOptions(Database()));
        var viewModel = new OpenDatabaseViewModel(new FakeOpener(), recent, mode);
        var dialog = new OpenDatabaseDialog { DataContext = viewModel, RequestedThemeVariant = variant };
        dialog.Show();
        await Task.Yield();
        return (dialog, []);
    }

    private async Task<(Window, IReadOnlyList<GalleryPopup>)> RebuildAsync(ThemeVariant variant, bool error = false)
    {
        var database = await ServiceAsync();
        var viewModel = new RebuildViewModel(database, _ => Task.FromResult(new RebuildResult(RebuildOutcome.Rebuilt)));
        var dialog = new RebuildDialog { DataContext = viewModel, RequestedThemeVariant = variant };
        dialog.Show();
        await viewModel.LoadAsync();
        if (error)
        {
            viewModel.IsChangePassword = true;
            viewModel.NewPassword = viewModel.ConfirmPassword = "secret";
            viewModel.ChangeCollation = true;
            viewModel.CollationCulture = "nowhere";
            await viewModel.RebuildCommand.ExecuteAsync(null);
        }

        return (dialog, []);
    }

    private async Task<(Window, IReadOnlyList<GalleryPopup>)> ImportAsync(ThemeVariant variant, bool error = false)
    {
        var database = await ServiceAsync();
        var viewModel = new ImportViewModel(database, new ExportViewModelTests.FakePicker());
        var dialog = new ImportDialog { DataContext = viewModel, RequestedThemeVariant = variant };
        dialog.Show();
        await viewModel.LoadAsync();
        if (error)
        {
            viewModel.Filename = _folder.File("orders.csv");
            viewModel.FirstLineHasNames = false;
            await viewModel.ImportCommand.ExecuteAsync(null);
        }

        return (dialog, []);
    }

    private async Task<(Window, IReadOnlyList<GalleryPopup>)> ExportAsync(ThemeVariant variant)
    {
        var database = await ServiceAsync();
        var viewModel = new ExportViewModel(database, ExportSource.FromCollection("customers"), "customers", new ExportViewModelTests.FakePicker(), _ => Task.FromResult(false));
        var dialog = new ExportDialog { DataContext = viewModel, RequestedThemeVariant = variant };
        dialog.Show();
        await Task.Yield();
        return (dialog, []);
    }

    // A dialog of its own, at its natural size, on a view model built for it.
    private static async Task<(Window, IReadOnlyList<GalleryPopup>)> DialogAsync(Window dialog, object? viewModel, ThemeVariant variant)
    {
        if (viewModel is not null)
        {
            dialog.DataContext = viewModel;
        }

        dialog.RequestedThemeVariant = variant;
        dialog.Show();
        await Task.Yield();
        return (dialog, []);
    }

    private async Task<(Window, IReadOnlyList<GalleryPopup>)> OpenFileStorageAsync(ThemeVariant variant, string file)
    {
        var database = await ServiceAsync(file);
        var viewModel = new OpenFileStorageViewModel(database);
        await viewModel.LoadAsync();
        return await DialogAsync(new OpenFileStorageDialog(), viewModel, variant);
    }

    // The SQL editor showing a query plan.
    private async Task<(Window, IReadOnlyList<GalleryPopup>)> SqlPlanAsync(ThemeVariant variant)
    {
        var (shell, window) = await MainWindowAsync(variant, new WorkspaceFeature(), new SqlEditorFeature(null, confirmSave: SqlEditorPrompts.DontSave));
        var query = (SqlEditorViewModel)shell.OpenDocument(SqlEditorFeature.DocumentKind, shell.Workspace.Databases[0].Node);
        query.Text = "EXPLAIN SELECT $ FROM customers WHERE city = 'Prague';";
        Settle();
        await query.RunAsync();
        await UiWait.UntilAsync(() => window.GetVisualDescendants().OfType<ExplainPlanView>().Any(v => v.IsEffectivelyVisible));
        return (window, []);
    }

    // A system collection's tab, on $cols.
    private async Task<(Window, IReadOnlyList<GalleryPopup>)> SystemCollectionAsync(ThemeVariant variant)
    {
        var (shell, window) = await MainWindowAsync(variant, new WorkspaceFeature(), new SystemCollectionsFeature());
        var command = shell.GetSidebarDefault(new SidebarNode(SidebarNodeKind.SystemCollection, shell.Workspace.Databases[0].Database, "$cols"));
        await command!.ExecuteAsync(null);
        await UiWait.UntilAsync(() => window.GetVisualDescendants().OfType<SystemCollectionView>().Any(v => v.IsEffectivelyVisible)
            && window.GetVisualDescendants().OfType<DataGrid>().Any(g => g.IsEffectivelyVisible));
        return (window, []);
    }

    private async Task<(MainWindowViewModel Shell, MainWindow Window)> MainWindowAsync(ThemeVariant variant, params PlainBytes.LiteDB.Studio.Features.IStudioFeature[] features)
    {
        var shell = new MainWindowViewModel(features);
        var window = new MainWindow { DataContext = shell, Width = MainWidth, Height = MainHeight, RequestedThemeVariant = variant };
        _cleanup.Add(shell.ShutdownAsync);
        window.Show();
        await shell.OpenAsync(new ConnectionOptions(Database()));
        Settle();
        return (shell, window);
    }

    private async Task<DatabaseService> ServiceAsync(string? file = null)
    {
        var database = new DatabaseService(new ConnectionOptions(file ?? Database()));
        await database.OpenAsync();
        _cleanup.Add(async () => await database.DisposeAsync());
        return database;
    }

    // A database of a few collections: customers with a page of documents, and two small ones.
    private string Database()
    {
        var file = _folder.File("shop.db");
        if (File.Exists(file))
        {
            return file;
        }

        using var database = new LiteDatabase(file);
        var customers = database.GetCollection("customers");
        customers.Insert(Enumerable.Range(1, 40).Select(i => new BsonDocument
        {
            ["_id"] = i,
            ["name"] = $"Customer {i}",
            ["city"] = i % 3 == 0 ? "Budapest" : i % 3 == 1 ? "Vienna" : "Prague",
            ["orders"] = i * 2,
            ["active"] = i % 4 != 0,
        }));
        customers.EnsureIndex("city");
        database.GetCollection("orders").Insert(new BsonDocument { ["customer"] = 1, ["total"] = 12.5 });
        database.GetCollection("products").Insert(new BsonDocument { ["name"] = "Tea", ["price"] = 3.2 });
        return file;
    }

    // A database with files in the default storage and in one with a prefix.
    private string StorageDatabase()
    {
        var file = _folder.File("files.db");
        using var database = new LiteDatabase(file);
        foreach (var prefix in new[] { string.Empty, "photos" })
        {
            database.GetStorage<string>(prefix + FileStorageName.FilesSuffix, prefix + FileStorageName.ChunksSuffix)
                .Upload("notes.txt", "notes.txt", new MemoryStream("Remember the milk."u8.ToArray()));
        }

        return file;
    }

    // A PNG of a few accent-free colour bands, for the image preview.
    private static byte[] Png(int width, int height)
    {
        using var bitmap = new WriteableBitmap(new PixelSize(width, height), new Vector(96, 96), Avalonia.Platform.PixelFormat.Bgra8888, Avalonia.Platform.AlphaFormat.Premul);
        using (var buffer = bitmap.Lock())
        {
            var pixels = new int[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    pixels[(y * width) + x] = (x * 3 / width) switch { 0 => unchecked((int)0xFFE0C080), 1 => unchecked((int)0xFF80B060), _ => unchecked((int)0xFF607090) };
                }
            }

            System.Runtime.InteropServices.Marshal.Copy(pixels, 0, buffer.Address, pixels.Length);
        }

        using var stream = new MemoryStream();
        bitmap.Save(stream, new PngBitmapEncoderOptions());
        return stream.ToArray();
    }

    private static void ExpandTree(Window window)
    {
        for (int pass = 0; pass < 3; pass++)
        {
            foreach (var item in window.GetVisualDescendants().OfType<TreeViewItem>().ToList())
            {
                item.IsExpanded = true;
            }

            Settle();
        }
    }

    // Keeps the frame as a PNG when STUDIO_GALLERY_DIR names a folder.
    private static void Save(Bitmap? frame, string screen, string theme, string? stage)
    {
        if (Environment.GetEnvironmentVariable("STUDIO_GALLERY_DIR") is not { Length: > 0 } folder || frame is null)
        {
            return;
        }

        Directory.CreateDirectory(folder);
        var name = $"screen-{screen}-{theme.ToLowerInvariant()}{(stage is null ? string.Empty : "-" + stage)}.png";
        frame.Save(Path.Combine(folder, name), new PngBitmapEncoderOptions());
    }

    private static void Settle(int frames = 5)
    {
        for (int i = 0; i < frames; i++)
        {
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        }

        Dispatcher.UIThread.RunJobs();
    }

    private sealed class NoFileDialogs : IFileStorageDialogs
    {
        public Task ShowOpenAsync(OpenFileStorageViewModel viewModel) => Task.CompletedTask;

        public Task<bool> ConfirmAsync(PlainBytes.LiteDB.Studio.Features.FileStorage.ConfirmRequest request) => Task.FromResult(false);

        public Task ShowMetadataEditorAsync(MetadataEditorViewModel viewModel) => Task.CompletedTask;
    }
}
