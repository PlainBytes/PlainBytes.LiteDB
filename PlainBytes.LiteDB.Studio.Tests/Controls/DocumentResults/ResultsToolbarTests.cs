using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AwesomeAssertions;
using PlainBytes.LiteDB.Studio.Controls.DocumentResults;
using PlainBytes.LiteDB.Studio.Features;
using PlainBytes.LiteDB.Studio.Features.CollectionBrowser;
using PlainBytes.LiteDB.Studio.Features.FileStorage;
using PlainBytes.LiteDB.Studio.Features.Workspace;
using PlainBytes.LiteDB.Studio.Services;
using PlainBytes.LiteDB.Studio.Shell;
using PlainBytes.LiteDB.Studio.Tests.Features.CollectionBrowser;
using PlainBytes.LiteDB.Studio.Tests.Services;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Controls.DocumentResults;

public sealed class ResultsToolbarTests : IDisposable
{
    private const double WindowWidth = 1100;

    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [AvaloniaFact]
    public async Task File_storage_buttons_take_a_row_of_their_own_beside_the_preview()
    {
        var shell = new MainWindowViewModel([new WorkspaceFeature(), new FileStorageFeature(new NoDialogs())]);
        var window = new MainWindow { DataContext = shell, Width = WindowWidth, Height = 720 };
        window.Show();
        try
        {
            var file = _folder.File("files.db");
            await Task.Run(() =>
            {
                using var database = new LiteDatabase(file);
                database.FileStorage.Upload("notes.txt", "notes.txt", new MemoryStream("hello"u8.ToArray()));
            }, TestContext.Current.CancellationToken);
            await shell.OpenAsync(new ConnectionOptions(file));
            var tab = await FileStorageFeature.OpenAsync(shell, shell.Workspace.Databases.Single().Database, FileStorageName.Default, dialogs: new NoDialogs());
            tab.Should().NotBeNull();
            await tab!.LoadAsync();
            tab.Results.Select([0]);
            await UiWait.UntilAsync(() => tab.Preview.IsText);
            Layout(window);

            var preview = window.GetVisualDescendants().OfType<FilePreviewView>().Single();
            preview.IsEffectivelyVisible.Should().BeTrue();
            var results = window.GetVisualDescendants().OfType<DocumentResultsView>().Single();
            Panel(results).IsWrapped.Should().BeTrue("the results beside the preview are too narrow for one row");

            string[] names = ["UploadButton", "DownloadButton", "EditMetadataButton", "DeleteButton"];
            var buttons = names.Select(name => results.GetVisualDescendants().OfType<Button>().Single(button => button.Name == name)).ToList();
            ShouldShowWhole(results, buttons);
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task The_collection_pager_shows_whole_beside_a_long_caption()
    {
        var shell = new MainWindowViewModel([new WorkspaceFeature(), new CollectionBrowserFeature()]);
        var window = new MainWindow { DataContext = shell, Width = WindowWidth, Height = 720 };
        window.Show();
        try
        {
            var file = _folder.File("people.db");
            await Task.Run(() =>
            {
                using var database = new LiteDatabase(file);
                database.GetCollection("people").Insert(BrowserQueryTests.People(250));
            }, TestContext.Current.CancellationToken);
            await shell.OpenAsync(new ConnectionOptions(file));
            var node = new SidebarNode(SidebarNodeKind.Collection, shell.Workspace.Databases[0].Database, "people");
            (await shell.Sidebar.RunDefaultAsync(node)).Should().BeTrue();
            var browser = shell.Documents.OfType<CollectionBrowserViewModel>().Single();
            await UiWait.UntilAsync(() => browser.CurrentPage is not null && !browser.IsLoading);

            browser.Results.Caption = "Documents 1,001–2,000 of 10,000";
            Layout(window);

            var results = window.GetVisualDescendants().OfType<DocumentResultsView>().Single();
            results.GetVisualDescendants().OfType<TextBlock>().Should().Contain(text => text.Text == "Documents 1,001–2,000 of 10,000");
            var host = results.GetVisualDescendants().OfType<ContentControl>().Single(control => control.Name == "ToolbarHost");
            var controls = host.GetVisualDescendants().OfType<Button>().Cast<Control>()
                .Concat(host.GetVisualDescendants().OfType<ComboBox>())
                .Where(control => control.IsEffectivelyVisible)
                .ToList();
            controls.Should().HaveCountGreaterThanOrEqualTo(7, "insert, edit, delete, previous, next, page size and refresh");
            ShouldShowWhole(results, controls);

            // The caption shows whole, and keeps the spacing from the owner's controls on its row
            // and clear of the switch. The old layout cut it and set it against Insert.
            var count = results.GetVisualDescendants().OfType<TextBlock>().Single(text => text.Name == "CountText");
            count.Text.Should().Be("Documents 1,001–2,000 of 10,000");
            count.TextLayout.TextLines.Should().OnlyContain(line => !line.HasCollapsed, "the caption isn't cut");
            var arranged = count.Bounds.Width;
            count.Measure(Size.Infinity);
            arranged.Should().BeGreaterThanOrEqualTo(count.DesiredSize.Width - 0.5, "the caption has its full width");
            count.InvalidateMeasure();
            Layout(window);

            var toolbar = results.GetVisualDescendants().OfType<Border>().Single(border => border.Name == "Toolbar");
            var panel = Panel(results);
            var caption = BoundsIn(count, toolbar);
            caption.Intersects(BoundsIn(ModeSwitch(results), toolbar)).Should().BeFalse("the caption stays clear of the switch");
            foreach (var control in controls)
            {
                var bounds = BoundsIn(control, toolbar);
                if (bounds.Top < caption.Bottom && caption.Top < bounds.Bottom)
                {
                    bounds.X.Should().BeGreaterThanOrEqualTo(caption.Right + panel.Spacing - 0.5, $"{control.Name} keeps the spacing from the caption");
                }
            }
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public void A_toolbar_that_fits_stays_on_one_row()
    {
        var results = new DocumentResultsViewModel();
        results.Show([new BsonDocument { ["_id"] = 1 }]);
        results.ToolbarContent = new Button { Content = "Refresh" };
        var window = new Window { Content = new DocumentResultsView { DataContext = results }, Width = 900, Height = 400 };
        window.Show();
        try
        {
            Layout(window);
            var view = window.GetVisualDescendants().OfType<DocumentResultsView>().Single();
            var panel = Panel(view);
            panel.IsWrapped.Should().BeFalse();

            var count = view.GetVisualDescendants().OfType<TextBlock>().Single(text => text.Name == "CountText");
            var refresh = view.GetVisualDescendants().OfType<Button>().Single(button => Equals(button.Content, "Refresh"));
            var modes = view.GetVisualDescendants().OfType<StackPanel>().Single(stack => stack.Name == "ModeSwitch");
            var rows = new Control[] { count, refresh, modes }.Select(control => BoundsIn(control, panel)).ToList();

            // The old DockPanel laid these out the same way, so these hold on it too: they guard
            // that the panel keeps the one-row layout when there is room.
            panel.Bounds.Height.Should().BeApproximately(rows.Max(bounds => bounds.Height), 0.5, "one row is as tall as its tallest item");
            rows.Select(bounds => bounds.Center.Y).Should().AllSatisfy(y => y.Should().BeApproximately(panel.Bounds.Height / 2, 1), "all three are centred on the one row");
            rows[1].X.Should().BeApproximately(rows[0].Right + panel.Spacing, 0.5, "the count takes the room left of the content, less the spacing");
            rows[2].X.Should().BeApproximately(rows[1].Right + panel.Spacing, 0.5, "the switch follows the content after the spacing");
            rows[2].Right.Should().BeApproximately(panel.Bounds.Width, 0.5, "the switch sits on the right");
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void Content_on_its_own_row_wraps_further_when_it_has_to()
    {
        var results = new DocumentResultsViewModel();
        results.Show([new BsonDocument { ["_id"] = 1 }]);
        var wrap = new WrapPanel();
        foreach (var name in new[] { "Upload files", "Download file", "Edit metadata", "Delete files" })
        {
            wrap.Children.Add(new Button { Content = name });
        }

        results.ToolbarContent = wrap;
        var window = new Window { Content = new DocumentResultsView { DataContext = results }, Width = 260, Height = 400 };
        window.Show();
        try
        {
            Layout(window);
            var view = window.GetVisualDescendants().OfType<DocumentResultsView>().Single();
            var panel = Panel(view);
            panel.IsWrapped.Should().BeTrue();

            // Row 1 is the count and the switch; the buttons start below it, at the left, across the full width.
            var firstRow = BoundsIn(ModeSwitch(view), panel);
            var buttons = wrap.Children.ToList();
            var bounds = buttons.Select(button => BoundsIn(button, panel)).ToList();
            bounds.Should().AllSatisfy(button => button.Y.Should().BeGreaterThanOrEqualTo(firstRow.Bottom + panel.RowSpacing - 0.5));
            bounds[0].X.Should().BeApproximately(0, 0.5);
            BoundsIn(wrap, panel).Width.Should().BeApproximately(panel.Bounds.Width, 0.5, "the content takes the full width");

            // At 260 px the four buttons need more than one line of the wrap panel; each line's
            // buttons fit across the width.
            var lines = bounds.GroupBy(button => Math.Round(button.Y)).ToList();
            lines.Should().HaveCountGreaterThan(1, "the buttons wrap onto more lines");
            lines.Should().AllSatisfy(line => line.Max(button => button.Right).Should().BeLessThanOrEqualTo(panel.Bounds.Width + 0.5));
            ShouldShowWhole(view, buttons);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void Hidden_items_take_no_room_and_no_spacing()
    {
        Border Item(double width) => new() { Width = width, Height = 20 };
        var count = Item(100);
        var content = Item(50);
        var modes = Item(40);
        var panel = new ResultsToolbarPanel { Spacing = 12, Children = { count, content, modes } };

        panel.Measure(new Size(500, 100));
        panel.DesiredSize.Width.Should().Be(100 + 12 + 50 + 12 + 40);

        modes.IsVisible = false;
        panel.Measure(new Size(500, 100));
        panel.DesiredSize.Width.Should().Be(100 + 12 + 50);
        panel.Arrange(new Rect(0, 0, 500, 20));
        content.Bounds.Right.Should().Be(500, "with the switch hidden the content sits on the right, with no spacing after it");

        modes.IsVisible = true;
        count.IsVisible = false;
        panel.Measure(new Size(500, 100));
        panel.DesiredSize.Width.Should().Be(50 + 12 + 40);

        // Fits in 102 with the count hidden, so it doesn't wrap.
        panel.Measure(new Size(102, 100));
        panel.IsWrapped.Should().BeFalse();
    }

    [AvaloniaFact]
    public void A_wrapped_row_gap_follows_a_shown_first_row()
    {
        Border Item(double width, double height) => new() { Width = width, Height = height };
        var count = Item(100, 20);
        var content = Item(300, 30);
        var modes = Item(40, 24);
        var panel = new ResultsToolbarPanel { Spacing = 12, RowSpacing = 8, Children = { count, content, modes } };

        // The count hidden: the switch still makes a first row, and the gap stays.
        count.IsVisible = false;
        panel.Measure(new Size(200, 100));
        panel.IsWrapped.Should().BeTrue();
        panel.DesiredSize.Height.Should().Be(24 + 8 + 30);
        panel.Arrange(new Rect(0, 0, 200, 62));
        content.Bounds.Y.Should().Be(24 + 8);
        modes.Bounds.Right.Should().Be(200);

        // The count and the switch hidden: there is no first row, so no gap either.
        modes.IsVisible = false;
        panel.Measure(new Size(200, 100));
        panel.IsWrapped.Should().BeTrue();
        panel.DesiredSize.Height.Should().Be(30);
        panel.Arrange(new Rect(0, 0, 200, 30));
        content.Bounds.Y.Should().Be(0);
    }

    private static void Layout(Window window)
    {
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
    }

    private static ResultsToolbarPanel Panel(DocumentResultsView view) =>
        view.GetVisualDescendants().OfType<ResultsToolbarPanel>().Single();

    private static StackPanel ModeSwitch(DocumentResultsView view) =>
        view.GetVisualDescendants().OfType<StackPanel>().Single(stack => stack.Name == "ModeSwitch");

    private static Rect BoundsIn(Visual control, Visual relativeTo) =>
        new(control.TranslatePoint(default, relativeTo)!.Value, control.Bounds.Size);

    /// <summary>Each control has its full width, lies inside the toolbar's border and stays clear of the Grid/JSON switch.</summary>
    private static void ShouldShowWhole(DocumentResultsView view, IEnumerable<Control> controls)
    {
        var toolbar = view.GetVisualDescendants().OfType<Border>().Single(border => border.Name == "Toolbar");
        var modes = BoundsIn(ModeSwitch(view), toolbar);
        var inside = new Rect(toolbar.Bounds.Size);
        foreach (var control in controls)
        {
            var name = control.Name ?? (control as ContentControl)?.Content?.ToString();
            control.Bounds.Width.Should().BeGreaterThanOrEqualTo(control.DesiredSize.Width - control.Margin.Left - control.Margin.Right - 0.5, $"{name} has its full width");
            var bounds = BoundsIn(control, toolbar);
            inside.Inflate(0.5).Contains(bounds).Should().BeTrue($"{name} at {bounds} lies inside the toolbar, {inside}");
            bounds.Intersects(modes).Should().BeFalse($"{name} at {bounds} stays clear of the switch at {modes}");
        }
    }

    private sealed class NoDialogs : IFileStorageDialogs
    {
        public Task ShowOpenAsync(OpenFileStorageViewModel viewModel) => Task.CompletedTask;

        public Task<bool> ConfirmAsync(Studio.Features.FileStorage.ConfirmRequest request) => Task.FromResult(false);

        public Task ShowMetadataEditorAsync(MetadataEditorViewModel viewModel) => Task.CompletedTask;
    }
}
