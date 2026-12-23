using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AwesomeAssertions;
using PlainBytes.LiteDB.Studio.Controls;
using PlainBytes.LiteDB.Studio.Features;
using PlainBytes.LiteDB.Studio.Features.CollectionBrowser;
using PlainBytes.LiteDB.Studio.Features.DatabaseAdmin;
using PlainBytes.LiteDB.Studio.Features.FileStorage;
using PlainBytes.LiteDB.Studio.Features.ImportExport;
using PlainBytes.LiteDB.Studio.Features.OpenDatabase;
using PlainBytes.LiteDB.Studio.Features.SqlEditor;
using PlainBytes.LiteDB.Studio.Services;
using PlainBytes.LiteDB.Studio.Tests.Features.ImportExport;
using PlainBytes.LiteDB.Studio.Tests.Features.OpenDatabase;
using PlainBytes.LiteDB.Studio.Tests.Services;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Features;

/// <summary>What every dialog has in common: its class and heading, its keys, its first focus, and its size on the screen.</summary>
public sealed class DialogTests : IAsyncLifetime
{
    private const string Browser = "PlainBytes.LiteDB.Studio.Features.CollectionBrowser.ConfirmDialog";
    private const string Files = "PlainBytes.LiteDB.Studio.Features.FileStorage.ConfirmDialog";
    private const string ExportQuery = "ExportDialog for a query";
    private const int ScreenWidth = 1280;
    private const int ScreenHeight = 720;

    private readonly TempFolder _folder = new();
    private DatabaseService _database = null!;

    public async ValueTask InitializeAsync()
    {
        _database = new DatabaseService(new ConnectionOptions(_folder.CreateDatabase("data.db", null, "people", "_files", "_chunks")));
        await _database.OpenAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await _database.DisposeAsync();
        _folder.Dispose();
    }

    /// <summary>Each dialog, the width of its panel, its default button and what has the focus first.</summary>
    public static TheoryData<string, int, string?, string> Dialogs() => new()
    {
        { Browser, 480, null, "CancelButton" },
        { Files, 480, null, "CancelButton" },
        { nameof(ConfirmReplaceDialog), 480, null, "CancelButton" },
        { nameof(ConfirmCloseDialog), 480, null, "CancelButton" },
        { nameof(ConfirmSaveDialog), 480, "SaveButton", "SaveButton" },
        { nameof(CreateIndexDialog), 480, "SaveButton", "NameBox" },
        { nameof(NameDialog), 480, "SaveButton", "NameBox" },
        { nameof(MetadataEditorDialog), 520, null, "MetadataBox" },
        { nameof(OpenFileStorageDialog), 480, "OpenButton", "PrefixBox" },
        { nameof(RebuildDialog), 560, "RebuildButton", "KeepPasswordRadio" },
        { nameof(ExportDialog), 560, "ExportButton", "JsonRadio" },
        { ExportQuery, 560, "ExportButton", "JsonRadio" },
        { nameof(ImportDialog), 760, "ImportButton", "JsonRadio" },
        { nameof(OpenDatabaseDialog), 760, "OpenButton", "FilenameBox" },
        { nameof(JsonEditorDialog), 0, null, "JsonBox" },
    };

    public static TheoryData<string> Names() => [.. Dialogs().Select(row => row.Data.Item1)];

    [AvaloniaFact]
    public async Task Every_dialog_is_checked_here()
    {
        var types = typeof(App).Assembly.GetTypes().Where(type => type.IsAssignableTo(typeof(Window)) && type != typeof(MainWindow)).ToList();
        var shown = new List<Type>();
        foreach (var name in Dialogs().Select(row => row.Data.Item1))
        {
            shown.Add((await CreateAsync(name)).GetType());
        }

        shown.Distinct().Should().BeEquivalentTo(types);
    }

    [AvaloniaTheory]
    [MemberData(nameof(Dialogs))]
    public async Task It_is_a_dialog_of_the_theme_with_its_title_as_heading(string name, int width, string? defaultButton, string firstFocus)
    {
        var dialog = await ShowAsync(name);
        try
        {
            dialog.Title.Should().NotBeNullOrEmpty();
            ControlAutomationPeer.CreatePeerForElement(dialog).GetName().Should().Be(dialog.Title);
            dialog.ShowInTaskbar.Should().BeFalse();
            dialog.WindowStartupLocation.Should().Be(WindowStartupLocation.CenterOwner);

            var heading = dialog.GetVisualDescendants().OfType<TextBlock>()
                .Where(text => text.Text == dialog.Title && text.FindAncestorOfType<Button>() is null).Should().ContainSingle().Subject;
            heading.FontSize.Should().Be((double)Resource("TypeAppHeadingSize"));
            var actions = Actions(dialog);
            Top(heading, dialog).Should().BeLessThan(Top(actions, dialog));

            if (dialog is JsonEditorDialog)
            {
                dialog.Classes.Should().NotContain("dialog", "people resize the editor");
                dialog.CanResize.Should().BeTrue();
                dialog.MinWidth.Should().BePositive();
                dialog.MinHeight.Should().BePositive();
                heading.TranslatePoint(default, dialog).Should().Be(new Point(24, 24), "it has the inset of the other dialogs");
                ControlAutomationPeer.CreatePeerForElement(heading).IsContentElement().Should().BeFalse("the window has the same name");
            }
            else
            {
                dialog.Classes.Should().Contain("dialog");
                dialog.CanResize.Should().BeFalse();
                DialogPanel.Of(dialog).Bounds.Width.Should().Be(width);
                actions.Classes.Should().Contain("actions");
            }

            dialog.GetVisualDescendants().OfType<Button>().Where(button => button.IsDefault).Select(button => button.Name)
                .Should().Equal(defaultButton is null ? [] : [defaultButton]);
            (dialog.FocusManager!.GetFocusedElement() as Control)?.Name.Should().Be(firstFocus);
        }
        finally
        {
            dialog.Close();
        }
    }

    [AvaloniaTheory]
    [MemberData(nameof(Names))]
    public async Task Escape_is_its_one_cancel_button(string name)
    {
        var dialog = await ShowAsync(name);
        try
        {
            var cancel = dialog.GetVisualDescendants().OfType<Button>().Where(button => button.IsCancel).Should().ContainSingle().Subject;
            Actions(dialog).Children[0].Should().BeSameAs(cancel, "the safe action comes first");
            var clicks = 0;
            cancel.Click += (_, _) => clicks++;

            dialog.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
            Dispatcher.UIThread.RunJobs();

            clicks.Should().Be(1);
            dialog.IsVisible.Should().BeFalse();
            await IsDeclinedAsync(dialog);
        }
        finally
        {
            dialog.Close();
        }

        var closed = await ShowAsync(name);
        closed.Close();
        closed.IsVisible.Should().BeFalse();
        await IsDeclinedAsync(closed);
    }

    // The answers that lose something have the red button, which only a click on it or its own focus activates.
    [AvaloniaTheory]
    [InlineData(Browser)]
    [InlineData(Files)]
    [InlineData(nameof(ConfirmReplaceDialog))]
    [InlineData(nameof(ConfirmCloseDialog))]
    public async Task A_destructive_answer_is_never_the_default(string name)
    {
        var dialog = await ShowAsync(name);
        try
        {
            var destructive = dialog.GetVisualDescendants().OfType<Button>().Where(button => button.Classes.Contains("danger-fill")).Should().ContainSingle().Subject;
            destructive.IsDefault.Should().BeFalse();
            destructive.IsFocused.Should().BeFalse();
            Actions(dialog).Children[^1].Should().BeSameAs(destructive);

            PressEnter(dialog);
            dialog.IsVisible.Should().BeFalse("Cancel has the focus");
            await IsDeclinedAsync(dialog);
        }
        finally
        {
            dialog.Close();
        }
    }

    // Also from a radio button, which takes Enter for itself in Avalonia.
    [AvaloniaTheory]
    [InlineData(nameof(ConfirmSaveDialog), "SaveButton")]
    [InlineData(nameof(CreateIndexDialog), "SaveButton")]
    [InlineData(nameof(NameDialog), "SaveButton")]
    [InlineData(nameof(OpenFileStorageDialog), "OpenButton")]
    [InlineData(nameof(RebuildDialog), "RebuildButton")]
    [InlineData(nameof(ExportDialog), "ExportButton")]
    [InlineData(ExportQuery, "ExportButton")]
    [InlineData(nameof(ImportDialog), "ImportButton")]
    public async Task Enter_activates_the_default_button_at_once(string name, string button)
    {
        var dialog = await ShowAsync(name);
        try
        {
            var clicks = 0;
            Named<Button>(dialog, button).Click += (_, _) => clicks++;
            var sql = (dialog.DataContext as ExportViewModel)?.Sql;
            PressEnter(dialog);
            clicks.Should().Be(1);
            (dialog.DataContext as ExportViewModel)?.Sql.Should().Be(sql);
        }
        finally
        {
            await UiWait.UntilAsync(() => dialog.DataContext is not RebuildViewModel { IsBusy: true });
            dialog.Close();
        }
    }

    [AvaloniaFact]
    public async Task Escape_and_closing_wait_while_it_saves()
    {
        var save = new TaskCompletionSource<string?>();
        var viewModel = new NameDialogViewModel("Create collection", "Create collection", "people", _ => save.Task);
        var dialog = new NameDialog { DataContext = viewModel };
        dialog.Show();
        try
        {
            var saving = viewModel.SaveCommand.ExecuteAsync(null);
            Dispatcher.UIThread.RunJobs();
            dialog.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
            dialog.Close();
            Dispatcher.UIThread.RunJobs();
            dialog.IsVisible.Should().BeTrue();

            save.SetResult(null);
            await saving;
            dialog.IsVisible.Should().BeFalse();
        }
        finally
        {
            save.TrySetResult(null);
            dialog.Close();
        }
    }

    // CSV, field names to type, a preview, errors and a result: taller than the screen by far.
    [AvaloniaFact]
    public async Task The_tallest_import_fits_a_small_screen_with_every_input_in_reach()
    {
        var (dialog, viewModel) = await ShowTallImportAsync();
        try
        {
            var body = dialog.GetVisualDescendants().OfType<DialogBody>().Single();
            body.Extent.Height.Should().BeGreaterThan(body.Viewport.Height, "it scrolls");
            FitsScreen(dialog);
            InView(Named<Border>(dialog, "PreviewPanel"), body, "the preview came into view");

            body.Offset = default;
            await viewModel.ImportCommand.ExecuteAsync(null);
            await SettleAsync();
            Named<TextBlock>(dialog, "NewCollectionErrorText").Text.Should().NotBeNullOrEmpty();
            InView(Named<TextBlock>(dialog, "NewCollectionErrorText"), body, "the error came into view");
            FitsScreen(dialog);

            // Tab from the first input to the last button and back round.
            var seen = new List<Control>();
            Named<Button>(dialog, "BrowseButton").Focus(NavigationMethod.Tab);
            while (dialog.FocusManager!.GetFocusedElement() is Control focused && !seen.Contains(focused))
            {
                seen.Add(focused);
                await SettleAsync();
                if (body.IsVisualAncestorOf(focused) && focused is TextBox or ComboBox or CheckBox or RadioButton or Button)
                {
                    // With room for the 2px ring, 2px away.
                    InView(focused, body, $"{focused.Name} has the focus", 4);
                }

                dialog.KeyPress(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null);
            }

            seen.Select(control => control.Name).Should().Contain(["BrowseButton", "CsvRadio", "EncodingBox", "DelimiterBox", "HeaderCheck", "FieldNamesBox", "NewCollectionRadio", "NewCollectionBox", "CancelButton", "PreviewButton", "ImportButton"]);
        }
        finally
        {
            dialog.Close();
        }
    }

    // A preview's cells are one line each, though the dialog wraps its own text.
    [AvaloniaFact]
    public async Task The_preview_does_not_wrap_its_cells()
    {
        var (dialog, _) = await ShowTallImportAsync();
        try
        {
            var cells = dialog.GetVisualDescendants().OfType<DataGridCell>().SelectMany(cell => cell.GetVisualDescendants().OfType<TextBlock>()).ToList();
            cells.Should().NotBeEmpty().And.OnlyContain(text => text.TextWrapping == TextWrapping.NoWrap);
        }
        finally
        {
            dialog.Close();
        }
    }

    [AvaloniaTheory]
    [InlineData(Browser)]
    [InlineData(Files)]
    [InlineData(nameof(ConfirmReplaceDialog))]
    [InlineData(nameof(ConfirmCloseDialog))]
    [InlineData(nameof(ConfirmSaveDialog))]
    public async Task A_very_long_message_scrolls(string name)
    {
        var dialog = await CreateAsync(name, string.Join(' ', Enumerable.Repeat("customers", 1000)));
        dialog.Show();
        dialog.MaxHeight = ScreenHeight;
        try
        {
            await SettleAsync();
            var body = dialog.GetVisualDescendants().OfType<DialogBody>().Single();
            body.Extent.Height.Should().BeGreaterThan(body.Viewport.Height);
            FitsScreen(dialog);
        }
        finally
        {
            dialog.Close();
        }
    }

    // The window grows downwards, so one near the bottom moves up, and only up.
    [AvaloniaFact]
    public async Task A_dialog_that_grows_moves_up_to_stay_on_the_screen()
    {
        var dialog = await ShowAsync(nameof(ImportDialog));
        try
        {
            var area = dialog.Screens.Primary!.WorkingArea;
            var before = dialog.ClientSize.Height;
            dialog.Position = new PixelPoint(area.X - 300, area.Bottom - (int)before);

            ((ImportViewModel)dialog.DataContext!).Format = TransferFormat.Csv;
            await SettleAsync();

            dialog.ClientSize.Height.Should().BeGreaterThan(before);
            dialog.Position.Should().Be(new PixelPoint(area.X - 300, area.Bottom - (int)Math.Ceiling(dialog.ClientSize.Height)), "it stays aside, where it was dragged");
        }
        finally
        {
            dialog.Close();
        }
    }

    [AvaloniaFact]
    public async Task A_dialog_dragged_off_the_screen_stays_there_when_it_shrinks_or_the_scaling_changes()
    {
        var dialog = await ShowAsync(nameof(ImportDialog));
        try
        {
            var viewModel = (ImportViewModel)dialog.DataContext!;
            viewModel.Format = TransferFormat.Csv;
            await SettleAsync();
            var tall = dialog.ClientSize.Height;
            var area = dialog.Screens.Primary!.WorkingArea;
            var aside = new PixelPoint(area.Right - 300, area.Bottom - 200);
            dialog.Position = aside;

            viewModel.Format = TransferFormat.Json;
            await SettleAsync();
            dialog.ClientSize.Height.Should().BeLessThan(tall);
            dialog.Position.Should().Be(aside);

            dialog.SetRenderScaling(1.5);
            await SettleAsync();
            dialog.DesktopScaling.Should().Be(1.5);
            dialog.Position.Should().Be(aside);
        }
        finally
        {
            dialog.Close();
        }
    }

    // The theme takes a screen reader's help text from the body, which suits a message but not a form's labels.
    [AvaloniaTheory]
    [InlineData(Browser, "Delete it?")]
    [InlineData(nameof(OpenDatabaseDialog), "")]
    [InlineData(nameof(OpenFileStorageDialog), "")]
    public async Task A_screen_reader_says_the_message_with_the_title(string name, string help)
    {
        var dialog = await ShowAsync(name);
        try
        {
            (AutomationProperties.GetHelpText(dialog) ?? string.Empty).Should().Be(help);
        }
        finally
        {
            dialog.Close();
        }
    }

    private async Task<Window> ShowAsync(string name)
    {
        var dialog = await CreateAsync(name);
        dialog.Show();
        Dispatcher.UIThread.RunJobs();
        return dialog;
    }

    private async Task<Window> CreateAsync(string name, string message = "Delete it?")
    {
        switch (name)
        {
            case Browser:
                return new Studio.Features.CollectionBrowser.ConfirmDialog { DataContext = new Studio.Features.CollectionBrowser.ConfirmRequest("Delete document", message, "Delete document") };
            case Files:
                return new Studio.Features.FileStorage.ConfirmDialog { DataContext = new Studio.Features.FileStorage.ConfirmRequest("Delete file", message, "Delete file", "Keep the file") };
            case nameof(ConfirmReplaceDialog):
                return new ConfirmReplaceDialog { DataContext = new Studio.Features.ImportExport.ConfirmRequest("Replace file", message, "Replace", "Keep the file") };
            case nameof(ConfirmCloseDialog):
                return new ConfirmCloseDialog(message);
            case nameof(ConfirmSaveDialog):
                return new ConfirmSaveDialog(message);
            case nameof(CreateIndexDialog):
                return new CreateIndexDialog { DataContext = new CreateIndexViewModel("people", (_, _, _) => Task.FromResult<string?>(null)) };
            case nameof(NameDialog):
                return new NameDialog { DataContext = new NameDialogViewModel("Rename collection people", "Rename collection", "people", _ => Task.FromResult<string?>(null)) };
            case nameof(MetadataEditorDialog):
                return new MetadataEditorDialog { DataContext = new MetadataEditorViewModel("a.txt", null, _ => Task.FromResult(true)) };
            case nameof(JsonEditorDialog):
                return new JsonEditorDialog { DataContext = new JsonEditorViewModel("Edit document in people", "Save document", "{}", _ => Task.FromResult<string?>(null)) };
            case nameof(OpenFileStorageDialog):
                var storages = new OpenFileStorageViewModel(_database);
                await storages.LoadAsync();
                return new OpenFileStorageDialog { DataContext = storages };
            case nameof(RebuildDialog):
                return new RebuildDialog { DataContext = new RebuildViewModel(_database, _ => Task.FromResult(new RebuildResult(RebuildOutcome.Rebuilt))) };
            case nameof(ExportDialog):
                return new ExportDialog { DataContext = new ExportViewModel(_database, ExportSource.FromCollection("people"), "people", new ExportViewModelTests.FakePicker(), _ => Task.FromResult(false)) };
            case ExportQuery:
                return new ExportDialog { DataContext = ExportViewModel.ForQuery(_database, "SELECT $ FROM people", new ExportViewModelTests.FakePicker(), _ => Task.FromResult(false)) };
            case nameof(ImportDialog):
                return new ImportDialog { DataContext = new ImportViewModel(_database, new ExportViewModelTests.FakePicker()) };
            case nameof(OpenDatabaseDialog):
                return new OpenDatabaseDialog { DataContext = new OpenDatabaseViewModel(new FakeOpener(), new RecentFilesStore(_folder.File("recent.json")), OpenDatabaseMode.CreateNew) };
            default:
                throw new ArgumentOutOfRangeException(nameof(name), name, null);
        }
    }

    private async Task<(ImportDialog Dialog, ImportViewModel ViewModel)> ShowTallImportAsync()
    {
        var csv = _folder.File("people.csv");
        await File.WriteAllTextAsync(csv, $"1,{new string('a', 60)} {new string('b', 60)}\n2,Bo\n", TestContext.Current.CancellationToken);
        var viewModel = new ImportViewModel(_database, new ExportViewModelTests.FakePicker())
        {
            Format = TransferFormat.Csv,
            FirstLineHasNames = false,
            FieldNames = "number, name",
            Filename = csv,
            NewCollectionName = "my people",
        };
        var dialog = new ImportDialog { DataContext = viewModel };
        dialog.Show();

        // The theme gives a dialog the screen's working area as its largest size.
        dialog.MaxHeight.Should().Be(dialog.Screens.Primary!.WorkingArea.Height);
        (dialog.MaxWidth, dialog.MaxHeight) = (ScreenWidth, ScreenHeight);
        await viewModel.LoadAsync();
        await viewModel.PreviewCommand.ExecuteAsync(null);
        await UiWait.UntilAsync(() => viewModel.HasPreview && !viewModel.IsBusy);
        await SettleAsync();
        return (dialog, viewModel);
    }

    private static async Task SettleAsync()
    {
        for (var i = 0; i < 3; i++)
        {
            Dispatcher.UIThread.RunJobs();
            await Task.Yield();
        }
    }

    // The panel is on the screen, with the heading and each action inside it.
    private static void FitsScreen(Window dialog)
    {
        dialog.ClientSize.Height.Should().BeLessThanOrEqualTo(ScreenHeight);
        dialog.ClientSize.Width.Should().BeLessThanOrEqualTo(ScreenWidth);
        var panel = Box(DialogPanel.Of(dialog), dialog);
        new Rect(dialog.ClientSize).Contains(panel).Should().BeTrue();
        var body = Box(dialog.GetVisualDescendants().OfType<DialogBody>().Single(), dialog);
        foreach (var button in Actions(dialog).Children.Where(button => button.IsVisible))
        {
            panel.Contains(Box(button, dialog)).Should().BeTrue($"{button.Name} is in view");
            Box(button, dialog).Top.Should().BeGreaterThanOrEqualTo(body.Bottom, $"{button.Name} is below the body");
        }

        var heading = dialog.GetVisualDescendants().OfType<TextBlock>().First(text => text.Text == dialog.Title);
        panel.Contains(Box(heading, dialog)).Should().BeTrue();
        body.Top.Should().BeGreaterThan(Box(heading, dialog).Bottom);
    }

    private static void InView(Control control, DialogBody body, string because, double room = 0)
    {
        var presenter = body.GetVisualDescendants().OfType<ScrollContentPresenter>().First();
        var box = Box(control, body).Inflate(room);
        Box(presenter, body).Inflate(0.01).Contains(box).Should().BeTrue($"{because}, at {box}");
    }

    // Confirms and saves nothing.
    private static async Task IsDeclinedAsync(Window dialog)
    {
        var accepted = dialog switch
        {
            Studio.Features.CollectionBrowser.ConfirmDialog confirm => confirm.Confirmed,
            Studio.Features.FileStorage.ConfirmDialog confirm => confirm.Confirmed,
            ConfirmReplaceDialog confirm => confirm.Confirmed,
            ConfirmCloseDialog confirm => await confirm.Result,
            ConfirmSaveDialog confirm => await confirm.Result != UnsavedChoice.Cancel,
            _ => dialog.DataContext switch
            {
                NameDialogViewModel name => name.IsSaved,
                CreateIndexViewModel index => index.IsSaved,
                JsonEditorViewModel json => json.IsSaved,
                MetadataEditorViewModel metadata => metadata.Saved is not null,
                OpenFileStorageViewModel storage => storage.Result is not null,
                _ => false,
            },
        };
        accepted.Should().BeFalse();
    }

    private static void PressEnter(Window dialog)
    {
        dialog.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        Dispatcher.UIThread.RunJobs();
    }

    private static StackPanel Actions(Window dialog) =>
        dialog.GetVisualDescendants().OfType<Button>().Single(button => button.IsCancel).Parent.Should().BeOfType<StackPanel>().Subject;

    private static Rect Box(Visual visual, Visual root) => new Rect(visual.Bounds.Size).TransformToAABB(visual.TransformToVisual(root)!.Value);

    private static double Top(Visual visual, Visual root) => Box(visual, root).Top;

    private static T Named<T>(Window window, string name)
        where T : Control =>
        window.GetVisualDescendants().OfType<T>().Single(control => control.Name == name);

    private static object Resource(string key) => Application.Current!.FindResource(key)!;
}
