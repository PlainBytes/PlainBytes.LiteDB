using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AwesomeAssertions;
using CommunityToolkit.Mvvm.Input;
using PlainBytes.LiteDB.Studio.Controls.DocumentResults;
using PlainBytes.LiteDB.Studio.Features;
using PlainBytes.LiteDB.Studio.Features.CollectionBrowser;
using PlainBytes.LiteDB.Studio.Features.DatabaseAdmin;
using PlainBytes.LiteDB.Studio.Features.FileStorage;
using PlainBytes.LiteDB.Studio.Features.ImportExport;
using PlainBytes.LiteDB.Studio.Features.SqlEditor;
using PlainBytes.LiteDB.Studio.Services;
using PlainBytes.LiteDB.Studio.Shell;
using PlainBytes.LiteDB.Studio.Shell.Sidebar;
using PlainBytes.LiteDB.Studio.Tests.Features.ImportExport;
using PlainBytes.LiteDB.Studio.Tests.Features.SqlEditor;
using PlainBytes.LiteDB.Studio.Tests.Services;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Docs;

/// <summary>
/// Draws the Studio over the sample database for the docs: five areas, each in the light and the
/// dark theme, as PNG files. The pictures go to a temporary folder, and to the folder in
/// <see cref="TargetVariable"/> when it is set.
/// </summary>
public sealed class StudioScreenshotTests : IDisposable
{
    /// <summary>The folder the pictures are copied to, when set, such as <c>docs/img/studio</c>.</summary>
    public const string TargetVariable = "STUDIO_SCREENSHOTS";

    private const int Width = 1100;
    private const int Height = 720;

    private const string Script =
        """
        -- Active customers, by name
        SELECT _id, name, city, country, tier
          FROM customers
         WHERE active = true
         ORDER BY name;
        """;

    private readonly TempFolder _folder = new();
    private readonly TempFolder _shots = new();

    public void Dispose()
    {
        _shots.Dispose();
        _folder.Dispose();
    }

    [AvaloniaTheory]
    [InlineData("Light")]
    [InlineData("Dark")]
    public async Task The_docs_screenshots_show_each_area(string variant)
    {
        var theme = variant == "Dark" ? ThemeVariant.Dark : ThemeVariant.Light;
        var suffix = variant.ToLowerInvariant();
        var file = SampleDatabase.Create(_folder);
        var csv = SampleDatabase.CreateCsv(_folder);

        var shell = new MainWindowViewModel(Features());
        var window = new MainWindow { DataContext = shell, RequestedThemeVariant = theme, Width = Width, Height = Height };
        ImportDialog? dialog = null;
        window.Show();
        try
        {
            window.RenderScaling.Should().Be(1);
            await shell.OpenAsync(new ConnectionOptions(file));
            Dispatcher.UIThread.RunJobs();
            var database = shell.Workspace.Databases.Should().ContainSingle().Subject;
            var customers = CollectionNode(database, "customers");

            // The SQL editor, with the results of a SELECT in the grid.
            shell.SelectedNode = database.Node;
            var query = (SqlEditorViewModel)shell.OpenDocument(SqlEditorFeature.DocumentKind, database.Node);
            query.Text = Script;
            await query.RunAsync();
            await UiWait.UntilAsync(() => !query.IsRunning && query.StatementResults.Count == 1);
            query.HasRunError.Should().BeFalse();
            query.StatementResults.Single().IsError.Should().BeFalse();
            query.Results.Count.Should().BeGreaterThan(10);
            var editor = Shown<SqlEditorView>(window, query);
            FitEditor(editor);
            Capture(window, shell, $"sql-editor-{suffix}", Width, Height);

            // The collection browser on customers.
            shell.SelectedNode = customers;
            await shell.GetSidebarDefault(customers)!.ExecuteAsync(null);
            var browser = shell.ActiveDocument.Should().BeOfType<CollectionBrowserViewModel>().Subject;
            await UiWait.UntilAsync(() => browser.CurrentPage is not null && !browser.IsLoading);
            browser.HasError.Should().BeFalse();
            Shown<CollectionBrowserView>(window, browser);
            Capture(window, shell, $"collection-browser-{suffix}", Width, Height);

            // The file storage, with the text file selected and previewed.
            var filesNode = CollectionNode(database, "_files");
            shell.SelectedNode = filesNode;
            await Item(shell, filesNode, FileStorageFeature.OpenHeader).ExecuteAsync(null);
            var storage = shell.ActiveDocument.Should().BeOfType<FileStorageViewModel>().Subject;
            await UiWait.UntilAsync(() => storage.IsLoaded);
            var row = storage.Files.Select((info, index) => (info, index)).Single(pair => pair.info.Id == SampleDatabase.TextFileId).index;
            Dispatcher.UIThread.RunJobs();
            var storageView = Shown<FileStorageView>(window, storage);
            storageView.GetVisualDescendants().OfType<DataGrid>().First().SelectedIndex = row;
            await UiWait.UntilAsync(() => storage.Preview.IsText);
            FitFileList(storageView);
            storage.HasError.Should().BeFalse();
            storage.Preview.IsError.Should().BeFalse();
            Capture(window, shell, $"file-storage-{suffix}", Width, Height);

            // The database properties.
            shell.SelectedNode = database.Node;
            await Item(shell, database.Node, DatabaseAdminFeature.PropertiesHeader).ExecuteAsync(null);
            var properties = shell.ActiveDocument.Should().BeOfType<DatabasePropertiesViewModel>().Subject;
            await UiWait.UntilAsync(() => properties.Loaded is not null && !properties.IsBusy);
            properties.Error.Should().BeNull();
            Shown<DatabasePropertiesView>(window, properties);
            Capture(window, shell, $"properties-{suffix}", Width, Height);

            // The import dialog, with a CSV preview, as its own window.
            var import = new ImportViewModel(database.Database, new ExportViewModelTests.FakePicker())
            {
                Format = TransferFormat.Csv,
                Filename = csv,
                NewCollectionName = "suppliers",
            };
            dialog = new ImportDialog { DataContext = import, RequestedThemeVariant = theme };
            dialog.Show();
            await import.LoadAsync();
            await import.PreviewCommand.ExecuteAsync(null);
            await UiWait.UntilAsync(() => import.HasPreview && !import.IsBusy);
            import.Error.Should().BeNull();
            dialog.RenderScaling.Should().Be(1);
            Dispatcher.UIThread.RunJobs();
            var content = dialog.Content.Should().BeAssignableTo<Control>().Subject;
            content.IsEffectivelyVisible.Should().BeTrue();
            content.Bounds.Width.Should().BeGreaterThan(0);
            content.Bounds.Height.Should().BeGreaterThan(0);
            CaptureDialog(dialog, shell, $"import-{suffix}");
        }
        finally
        {
            dialog?.Close();
            window.Close();
            await shell.ShutdownAsync();
        }

        if (Environment.GetEnvironmentVariable(TargetVariable) is { Length: > 0 } variable)
        {
            var target = Path.GetFullPath(variable);
            Directory.CreateDirectory(target);
            foreach (var shot in Directory.GetFiles(_shots.File(string.Empty), $"*-{suffix}.png"))
            {
                File.Copy(shot, Path.Combine(target, Path.GetFileName(shot)), overwrite: true);
            }
        }
    }

    /// <summary>
    /// Every registered feature, with a SQL editor that keeps its query history in the temporary
    /// folder and closes unsaved tabs without asking, so the run writes nothing to the user's
    /// profile. Opening through
    /// <see cref="MainWindowViewModel.OpenAsync"/> records no recent file: only the open dialog does.
    /// </summary>
    private List<IStudioFeature> Features() =>
        FeatureRegistrations.All
            .Select(feature => feature is SqlEditorFeature ? new SqlEditorFeature(null, new QueryHistoryStore(_folder.File("query-history.json")), confirmSave: SqlEditorPrompts.DontSave) : feature)
            .ToList();

    /// <summary>Draws the window, checks the frame and saves it as PNG to the temporary folder.</summary>
    private void Capture(TopLevel topLevel, MainWindowViewModel shell, string name, int width, int height)
    {
        Dispatcher.UIThread.RunJobs();
        shell.ErrorBanner.IsVisible.Should().BeFalse(shell.ErrorBanner.Message);

        using var frame = topLevel.CaptureRenderedFrame();
        frame.Should().NotBeNull();
        frame!.PixelSize.Should().Be(new PixelSize(width, height), name);
        DistinctColours(frame).Should().BeGreaterThan(1, $"{name} is not blank");

        frame.Save(_shots.File($"{name}.png"), PngBitmapEncoderOptions.Default);
    }

    /// <summary>
    /// Draws the dialog with its shadow on nothing, as its window is transparent round the panel, and
    /// saves it as PNG to the temporary folder, so it shows on whatever colour the reader's page has.
    /// A frame of the window has no transparency, and would show black there.
    /// </summary>
    private void CaptureDialog(Window dialog, MainWindowViewModel shell, string name)
    {
        Dispatcher.UIThread.RunJobs();
        shell.ErrorBanner.IsVisible.Should().BeFalse(shell.ErrorBanner.Message);

        var size = PixelSize.FromSize(dialog.ClientSize, 1);
        using (var picture = new RenderTargetBitmap(size))
        {
            picture.Render(dialog);
            picture.Save(_shots.File($"{name}.png"), PngBitmapEncoderOptions.Default);
        }

        using var file = File.OpenRead(_shots.File($"{name}.png"));
        using var saved = WriteableBitmap.Decode(file);
        saved.PixelSize.Should().Be(size, name);
        DistinctColours(saved).Should().BeGreaterThan(1, $"{name} is not blank");
        foreach (var corner in new[] { new PixelPoint(0, 0), new PixelPoint(size.Width - 1, 0), new PixelPoint(0, size.Height - 1), new PixelPoint(size.Width - 1, size.Height - 1) })
        {
            Alpha(saved, corner).Should().Be(0, $"{name} is transparent round the panel at {corner}");
        }

        Alpha(saved, new PixelPoint(size.Width / 2, size.Height / 2)).Should().Be(255, $"the panel of {name} is opaque");
    }

    /// <summary>
    /// The view drawn for the document, which must be in the window, shown and laid out, so a
    /// frame of the right size can't pass for the area with nothing in it.
    /// </summary>
    private static T Shown<T>(TopLevel topLevel, object document) where T : Control
    {
        Dispatcher.UIThread.RunJobs();
        var view = topLevel.GetVisualDescendants().OfType<T>().Should().ContainSingle(view => view.DataContext == document).Subject;
        view.IsEffectivelyVisible.Should().BeTrue(typeof(T).Name);
        view.Bounds.Width.Should().BeGreaterThan(0, typeof(T).Name);
        view.Bounds.Height.Should().BeGreaterThan(0, typeof(T).Name);
        return view;
    }

    /// <summary>
    /// Drags the splitter between the editor and the results up, as a user could, until the editor
    /// keeps its script and room to spare, so it shows no scroll bar, and the results grid ends on a
    /// whole row, then moves the focus to the statement list, so no caret shows in the editor.
    /// </summary>
    private static void FitEditor(SqlEditorView view)
    {
        Dispatcher.UIThread.RunJobs();
        var rows = view.Content.Should().BeOfType<Grid>().Subject.RowDefinitions;
        var textView = view.TextArea.TextView;
        var spare = view.Editor.Bounds.Height - textView.DocumentHeight - (2 * textView.DefaultLineHeight);
        if (spare > 0)
        {
            Resize(rows, -spare);
        }

        var scroller = view.Editor.GetVisualDescendants().OfType<ScrollViewer>().First();
        if (scroller.Extent.Height > scroller.Viewport.Height)
        {
            Resize(rows, Math.Ceiling(scroller.Extent.Height - scroller.Viewport.Height));
        }

        var list = view.GetVisualDescendants().OfType<DataGrid>().Single(grid => grid.IsEffectivelyVisible);
        var presenter = list.GetVisualDescendants().OfType<DataGridRowsPresenter>().Single();
        var height = list.GetVisualDescendants().OfType<DataGridRow>().First().Bounds.Height;
        var cut = presenter.Bounds.Height % height;
        if (cut > 0.5)
        {
            Resize(rows, cut);
        }

        var statements = view.GetVisualDescendants().OfType<ListBox>().Single(box => box.Name == "StatementList");
        statements.ContainerFromIndex(0)!.Focus().Should().BeTrue();
        Dispatcher.UIThread.RunJobs();
        view.TextArea.IsFocused.Should().BeFalse("the caret would show in the editor");
        scroller.Extent.Height.Should().BeLessThanOrEqualTo(scroller.Viewport.Height, "the editor shows no scroll bar");
        (presenter.Bounds.Height % height).Should().BeLessThan(0.5, "the results grid ends on a whole row");
    }

    /// <summary>Gives the editor row the change in height and the results row the rest, in pixels.</summary>
    private static void Resize(RowDefinitions rows, double change)
    {
        var editor = rows[0].ActualHeight + change;
        var results = rows[2].ActualHeight - change;
        rows[0].Height = new GridLength(editor, GridUnitType.Star);
        rows[2].Height = new GridLength(results, GridUnitType.Star);
        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>
    /// Widens the preview, as dragging its splitter would, until the file list ends on a column
    /// edge, so no column shows cut in half: the rest stays a scroll away.
    /// </summary>
    private static void FitFileList(FileStorageView view)
    {
        Dispatcher.UIThread.RunJobs();
        var pane = view.GetVisualDescendants().OfType<Grid>().Single(grid => grid.Name == "FilesPane");
        var list = view.GetVisualDescendants().OfType<DataGrid>().First();
        var shown = 0d;
        foreach (var column in list.Columns.Where(column => column.IsVisible))
        {
            if (shown + column.ActualWidth > list.Bounds.Width)
            {
                break;
            }

            shown += column.ActualWidth;
        }

        // The list's column keeps what it has around the grid, such as borders; the preview takes the rest.
        var spare = list.Bounds.Width - shown;
        pane.ColumnDefinitions[2].Width = new GridLength(Math.Ceiling(pane.ColumnDefinitions[2].ActualWidth + spare));
        Dispatcher.UIThread.RunJobs();
    }

    private static byte Alpha(WriteableBitmap bitmap, PixelPoint at)
    {
        using var buffer = bitmap.Lock();
        // The fourth byte in both of the formats a PNG decodes to, BGRA and RGBA.
        return System.Runtime.InteropServices.Marshal.ReadByte(buffer.Address, (at.Y * buffer.RowBytes) + (at.X * 4) + 3);
    }

    private static int DistinctColours(WriteableBitmap bitmap)
    {
        using var buffer = bitmap.Lock();
        var pixels = new int[buffer.Size.Width];
        var colours = new HashSet<int>();
        for (var y = 0; y < buffer.Size.Height; y++)
        {
            System.Runtime.InteropServices.Marshal.Copy(buffer.Address + y * buffer.RowBytes, pixels, 0, pixels.Length);
            colours.UnionWith(pixels);
            if (colours.Count > 1)
            {
                return colours.Count;
            }
        }

        return colours.Count;
    }

    private static SidebarNode CollectionNode(DatabaseNodeViewModel database, string name) =>
        database.Collections.Items.Single(item => item.Name == name).Node!;

    private static IAsyncRelayCommand Item(MainWindowViewModel shell, SidebarNode node, string header) =>
        (IAsyncRelayCommand)shell.GetSidebarContext(node).Single(item => item.Header == header).Command!;
}
