using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AvaloniaEdit;
using AwesomeAssertions;
using CommunityToolkit.Mvvm.Input;
using PlainBytes.LiteDB.Studio.Features;
using PlainBytes.LiteDB.Studio.Features.CloseTab;
using PlainBytes.LiteDB.Studio.Features.SqlEditor;
using PlainBytes.LiteDB.Studio.Features.Workspace;
using PlainBytes.LiteDB.Studio.Services;
using PlainBytes.LiteDB.Studio.Shell;
using PlainBytes.LiteDB.Studio.Tests.Services;
using PlainBytes.LiteDB.Studio.Tests.Shell;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Features.CloseTab;

/// <summary>
/// File &gt; Close tab and its shortcut close the active tab as its close button does: the
/// document's guard is asked, a refusal keeps the tab, and what the guard throws shows in the banner.
/// </summary>
public sealed class CloseTabTests : IDisposable
{
    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void Close_tab_is_registered_with_a_shortcut_of_its_own()
    {
        FeatureRegistrations.All.Should().ContainSingle(feature => feature is CloseTabFeature);

        var gestures = new StudioRegistry(FeatureRegistrations.All).Menus.Select(menu => menu.Gesture).OfType<KeyGesture>().ToList();
        gestures.Should().ContainSingle(gesture => gesture == CloseTabFeature.Gesture);
        gestures.Should().OnlyHaveUniqueItems();
        CloseTabFeature.Gesture.Should().Be(new KeyGesture(Key.W, OperatingSystem.IsMacOS() ? KeyModifiers.Meta : KeyModifiers.Control));
    }

    [AvaloniaFact]
    public void The_shortcut_closes_the_active_tab_only()
    {
        var (shell, window) = Show();
        try
        {
            var first = new FocusDocumentViewModel("first");
            var second = new FocusDocumentViewModel("second");
            shell.OpenDocument(first);
            shell.OpenDocument(second);
            shell.OpenDocument(first);
            Dispatcher.UIThread.RunJobs();

            PressShortcut(window);
            shell.Documents.Should().Equal(second);
            shell.ActiveDocument.Should().BeSameAs(second);

            PressShortcut(window);
            shell.Documents.Should().BeEmpty();

            PressShortcut(window);
            shell.ErrorBanner.IsVisible.Should().BeFalse("there is no tab to close");
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void The_menu_item_shows_the_shortcut_and_needs_an_open_tab()
    {
        var (shell, window) = Show();
        try
        {
            var item = Item(shell);
            item.Gesture.Should().Be(CloseTabFeature.Gesture);
            item.Command!.CanExecute(null).Should().BeFalse();

            var document = new TestDocumentViewModel(null);
            shell.OpenDocument(document);
            item.Command.CanExecute(null).Should().BeTrue();
            item.Command.Execute(null);

            document.IsDisposed.Should().BeTrue();
            item.Command.CanExecute(null).Should().BeFalse();
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void A_guard_that_refuses_keeps_the_tab()
    {
        var (shell, window) = Show();
        var document = new GuardedDocumentViewModel();
        try
        {
            shell.OpenDocument(document);
            Dispatcher.UIThread.RunJobs();

            PressShortcut(window);
            document.Asked.Should().Be(1);
            shell.Documents.Should().Equal(document);

            document.AllowClose = true;
            PressShortcut(window);
            document.Asked.Should().Be(2);
            shell.Documents.Should().BeEmpty();
            document.IsDisposed.Should().BeTrue();
        }
        finally
        {
            document.AllowClose = true;
            window.Close();
        }
    }

    [AvaloniaFact]
    public void A_throwing_guard_shows_the_banner_and_keeps_the_tab()
    {
        var (shell, window) = Show();
        var answer = new TaskCompletionSource<bool>();
        answer.SetException(new InvalidOperationException("The guard failed."));
        var document = new GuardedDocumentViewModel { Answer = answer };
        try
        {
            shell.OpenDocument(document);
            Dispatcher.UIThread.RunJobs();

            PressShortcut(window);

            shell.ErrorBanner.Message.Should().Be("The guard failed.");
            shell.Documents.Should().Equal(document);
        }
        finally
        {
            document.Answer = null;
            document.AllowClose = true;
            window.Close();
        }
    }

    // In the SQL editor, with the caret in the code: the shortcut reaches the window, asks about
    // the unsaved changes and then the open transaction, once each, and "no" keeps the tab.
    [AvaloniaFact]
    public async Task In_the_sql_editor_the_shortcut_asks_about_changes_and_the_open_transaction()
    {
        int saveAsks = 0;
        int transactionAsks = 0;
        var save = UnsavedChoice.Cancel;
        bool rollBack = false;
        var file = _folder.CreateDatabase("orders.db", null, "orders");
        var shell = new MainWindowViewModel(
        [
            new WorkspaceFeature(),
            new SqlEditorFeature(
                _ => { transactionAsks++; return Task.FromResult(rollBack); },
                confirmSave: _ => { saveAsks++; return Task.FromResult(save); }),
            new CloseTabFeature(),
        ]);
        var window = new MainWindow { DataContext = shell };
        window.Show();
        try
        {
            await shell.OpenAsync(new ConnectionOptions(file));
            var query = (SqlEditorViewModel)shell.OpenDocument(SqlEditorFeature.DocumentKind, shell.Workspace.Databases[0].Node);
            query.Text = "BEGIN;";
            await query.RunAsync();
            Dispatcher.UIThread.RunJobs();
            window.GetVisualDescendants().OfType<TextEditor>().Single(editor => editor.Name == "SqlText").TextArea.Focus();

            PressShortcut(window);
            await Closing(shell);
            (saveAsks, transactionAsks).Should().Be((1, 0));
            shell.Documents.Should().Equal(query);

            save = UnsavedChoice.DontSave;
            PressShortcut(window);
            await Closing(shell);
            transactionAsks.Should().Be(1);
            shell.Documents.Should().Equal(query);
            query.Text.Should().Be("BEGIN;", "the shortcut is not the editor's");

            rollBack = true;
            PressShortcut(window);
            await Closing(shell);
            shell.Documents.Should().BeEmpty();
        }
        finally
        {
            (save, rollBack) = (UnsavedChoice.DontSave, true);
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    // The button beside the shortcut: it closes its own tab, active or not, says which, and
    // doesn't take the focus.
    [AvaloniaFact]
    public void The_close_button_names_its_tab_and_takes_no_focus()
    {
        var (shell, window) = Show();
        try
        {
            var first = new FocusDocumentViewModel("first");
            var second = new FocusDocumentViewModel("second");
            shell.OpenDocument(first);
            shell.OpenDocument(second);
            Settle();
            var buttons = window.GetVisualDescendants().OfType<TabStripItem>().Select(tab => tab.GetVisualDescendants().OfType<Button>().Single()).ToList();
            buttons.Select(AutomationProperties.GetName).Should().Equal("Close first", "Close second");
            buttons.Should().OnlyContain(button => !button.Focusable);

            var at = buttons[0].TranslatePoint(new Point(8, 8), window)!.Value;
            window.MouseDown(at, MouseButton.Left);
            window.MouseUp(at, MouseButton.Left);
            Settle();

            shell.Documents.Should().Equal(second);
        }
        finally
        {
            window.Close();
        }
    }

    private static (MainWindowViewModel Shell, MainWindow Window) Show()
    {
        var shell = new MainWindowViewModel([new CloseTabFeature()]);
        var window = new MainWindow { DataContext = shell };
        window.Show();
        return (shell, window);
    }

    private static MenuItemViewModel Item(MainWindowViewModel shell) =>
        shell.Menus.Single(menu => menu.Header == "File").Items.Single(item => item.Header == CloseTabFeature.Header);

    /// <summary>Waits for the close the shortcut started.</summary>
    private static async Task Closing(MainWindowViewModel shell)
    {
        await (((IAsyncRelayCommand)Item(shell).Command!).ExecutionTask ?? Task.CompletedTask);
        Dispatcher.UIThread.RunJobs();
    }

    private static void PressShortcut(Window window)
    {
        var modifier = CloseTabFeature.Gesture.KeyModifiers == KeyModifiers.Meta ? RawInputModifiers.Meta : RawInputModifiers.Control;
        window.KeyPress(Key.W, modifier, PhysicalKey.W, "w");
        window.KeyRelease(Key.W, modifier, PhysicalKey.W, "w");
        Dispatcher.UIThread.RunJobs();
    }

    // Lays the window out and renders it, as hit testing reads the rendered scene.
    private static void Settle()
    {
        for (int i = 0; i < 3; i++)
        {
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        }
    }
}
