using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AwesomeAssertions;
using PlainBytes.LiteDB.Studio.Features;
using PlainBytes.LiteDB.Studio.Services;
using PlainBytes.LiteDB.Studio.Shell;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Shell;

public class FeatureRegistrationTests
{
    [AvaloniaFact]
    public void A_registered_feature_appears_in_the_menu_and_opens_a_document_tab()
    {
        var shell = new MainWindowViewModel([new TestFeature()]);
        var window = new MainWindow { DataContext = shell };

        window.Show();
        try
        {
            var tools = window.GetVisualDescendants().OfType<MenuItem>().Single();
            tools.Header.Should().Be("Tools");

            tools.Open();
            Dispatcher.UIThread.RunJobs();
            var item = tools.ContainerFromIndex(0).Should().BeOfType<MenuItem>().Subject;
            item.Header.Should().Be("Open test document");
            item.InputGesture.Should().Be(new KeyGesture(Key.T, KeyModifiers.Control));

            item.Command!.Execute(item.CommandParameter);
            tools.Close();
            Dispatcher.UIThread.RunJobs();

            shell.Documents.Should().ContainSingle().Which.Should().BeOfType<TestDocumentViewModel>();
            shell.ActiveDocument.Should().BeSameAs(shell.Documents[0]);
            var tabs = window.GetVisualDescendants().OfType<TabStrip>().Single();
            tabs.SelectedItem.Should().BeSameAs(shell.Documents[0]);
            window.GetVisualDescendants().OfType<TestDocumentView>().Should().ContainSingle();
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void A_menu_shortcut_runs_the_item()
    {
        var shell = new MainWindowViewModel([new TestFeature()]);
        var window = new MainWindow { DataContext = shell };

        window.Show();
        try
        {
            window.KeyBindings.Should().ContainSingle()
                .Which.Gesture.Should().Be(new KeyGesture(Key.T, KeyModifiers.Control));

            window.KeyBindings[0].Command!.Execute(null);

            shell.Documents.Should().ContainSingle();
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Closing_a_tab_disposes_the_document_and_activates_a_neighbour()
    {
        var shell = new MainWindowViewModel([new TestFeature()]);
        var first = shell.OpenDocument(TestFeature.Kind);
        var second = shell.OpenDocument(TestFeature.Kind);

        (await shell.CloseDocumentAsync(second)).Should().BeTrue();

        shell.Documents.Should().Equal(first);
        shell.ActiveDocument.Should().BeSameAs(first);
        ((TestDocumentViewModel)second).IsDisposed.Should().BeTrue();
    }

    [AvaloniaFact]
    public void Opening_an_open_document_activates_its_tab()
    {
        var shell = new MainWindowViewModel([new TestFeature()]);
        var first = shell.OpenDocument(TestFeature.Kind);
        shell.OpenDocument(TestFeature.Kind);

        shell.OpenDocument(first);

        shell.Documents.Should().HaveCount(2);
        shell.ActiveDocument.Should().BeSameAs(first);
    }

    [AvaloniaFact]
    public async Task Menu_items_get_the_selected_node()
    {
        var shell = new MainWindowViewModel([new TestFeature()]);
        await using var database = UnopenedDatabase();
        var node = new SidebarNode(SidebarNodeKind.Collection, database, "orders");
        shell.SelectedNode = node;

        shell.Menus[0].Items[0].Command!.Execute(null);

        shell.Documents.Should().ContainSingle().Which.Should().BeOfType<TestDocumentViewModel>()
            .Which.Node.Should().Be(node);
    }

    [AvaloniaFact]
    public async Task Sidebar_context_items_apply_to_their_nodes_and_get_the_node()
    {
        var feature = new TestFeature();
        var shell = new MainWindowViewModel([feature]);
        await using var database = UnopenedDatabase();
        var collection = new SidebarNode(SidebarNodeKind.Collection, database, "orders");

        shell.GetSidebarContext(new SidebarNode(SidebarNodeKind.Database, database)).Should().BeEmpty();
        shell.GetSidebarContext(new SidebarNode(SidebarNodeKind.SystemCollection, database, "$cols")).Should().BeEmpty();
        var items = shell.GetSidebarContext(collection);

        items.Should().ContainSingle().Which.Header.Should().Be("Inspect collection");
        items[0].Command!.Execute(null);
        feature.ContextCalls.Should().ContainSingle().Which.Should().Be(new StudioContext(shell, collection));
    }

    [AvaloniaFact]
    public void Opening_an_unregistered_document_kind_throws()
    {
        var shell = new MainWindowViewModel([]);

        var open = () => shell.OpenDocument("missing");

        open.Should().Throw<KeyNotFoundException>();
    }

    [AvaloniaFact]
    public void A_document_kind_registers_once()
    {
        var register = () => new StudioRegistry([new TestFeature(), new TestFeature()]);

        register.Should().Throw<InvalidOperationException>();
    }

    [AvaloniaFact]
    public void The_sidebar_has_a_pane_header()
    {
        var window = new MainWindow { DataContext = new MainWindowViewModel([]) };

        window.Show();
        try
        {
            var header = window.GetVisualDescendants().OfType<HeaderedContentControl>().Single(h => h.Classes.Contains("pane-header"));
            header.GetVisualDescendants().OfType<TextBlock>().Single().Text.Should().Be("Databases");
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task A_document_that_refuses_stays_open_and_is_not_disposed()
    {
        var shell = new MainWindowViewModel([]);
        var document = new GuardedDocumentViewModel();
        shell.OpenDocument(document);

        (await shell.CloseDocumentAsync(document)).Should().BeFalse();

        document.Asked.Should().Be(1);
        shell.Documents.Should().Equal(document);
        shell.ActiveDocument.Should().BeSameAs(document);
        document.IsDisposed.Should().BeFalse();

        document.AllowClose = true;
        (await shell.CloseDocumentAsync(document)).Should().BeTrue();
        document.IsDisposed.Should().BeTrue();
    }

    [AvaloniaFact]
    public void The_main_window_stays_open_while_a_document_refuses()
    {
        var shell = new MainWindowViewModel([]);
        var document = new GuardedDocumentViewModel();
        shell.OpenDocument(document);
        var window = new MainWindow { DataContext = shell };
        window.Show();
        try
        {
            window.Close();
            Dispatcher.UIThread.RunJobs();

            window.IsVisible.Should().BeTrue();
            document.Asked.Should().Be(1);

            document.AllowClose = true;
            window.Close();
            Dispatcher.UIThread.RunJobs();

            window.IsVisible.Should().BeFalse();
        }
        finally
        {
            document.AllowClose = true;
            window.Close();
        }
    }

    [AvaloniaFact]
    public void Switching_tabs_keeps_each_document_view()
    {
        var shell = new MainWindowViewModel([new TestFeature()]);
        var window = new MainWindow { DataContext = shell };
        window.Show();
        try
        {
            var first = shell.OpenDocument(TestFeature.Kind);
            Dispatcher.UIThread.RunJobs();
            var firstView = ViewOf(window, first);

            var second = shell.OpenDocument(TestFeature.Kind);
            Dispatcher.UIThread.RunJobs();
            firstView.IsEffectivelyVisible.Should().BeFalse();
            ViewOf(window, second).IsEffectivelyVisible.Should().BeTrue();

            shell.OpenDocument(first);
            Dispatcher.UIThread.RunJobs();

            ViewOf(window, first).Should().BeSameAs(firstView);
            firstView.IsEffectivelyVisible.Should().BeTrue();
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Closing_a_tab_releases_its_view()
    {
        var shell = new MainWindowViewModel([new TestFeature()]);
        var window = new MainWindow { DataContext = shell };
        window.Show();
        try
        {
            var document = shell.OpenDocument(TestFeature.Kind);
            Dispatcher.UIThread.RunJobs();
            var host = window.GetVisualDescendants().OfType<DocumentHostView>().Single();
            host.GetPage(document).Should().NotBeNull();

            await shell.CloseDocumentAsync(document);
            Dispatcher.UIThread.RunJobs();

            host.GetPage(document).Should().BeNull();
            window.GetVisualDescendants().OfType<TestDocumentView>().Should().BeEmpty();
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Items_that_need_a_writable_database_are_disabled_on_a_read_only_node()
    {
        var shell = new MainWindowViewModel([new WritingFeature()]);
        await using var writable = UnopenedDatabase();
        await using var readOnly = new DatabaseService(new ConnectionOptions(Path.Combine(Path.GetTempPath(), "read-only.db")) { ReadOnly = true });
        var menuItem = shell.Menus.Single().Items.Single().Command!;
        var changes = 0;
        menuItem.CanExecuteChanged += (_, _) => changes++;

        menuItem.CanExecute(null).Should().BeFalse();
        shell.SelectedNode = new SidebarNode(SidebarNodeKind.Collection, writable, "orders");
        menuItem.CanExecute(null).Should().BeTrue();
        shell.SelectedNode = new SidebarNode(SidebarNodeKind.Collection, readOnly, "orders");
        menuItem.CanExecute(null).Should().BeFalse();
        changes.Should().Be(2);

        shell.GetSidebarContext(new SidebarNode(SidebarNodeKind.Collection, readOnly, "orders"))
            .Single().Command!.CanExecute(null).Should().BeFalse();
        shell.GetSidebarContext(new SidebarNode(SidebarNodeKind.Collection, writable, "orders"))
            .Single().Command!.CanExecute(null).Should().BeTrue();
    }

    [AvaloniaFact]
    public void A_disabled_item_shows_disabled_in_the_menu()
    {
        var shell = new MainWindowViewModel([new WritingFeature()]);
        var window = new MainWindow { DataContext = shell };
        window.Show();
        try
        {
            var edit = window.GetVisualDescendants().OfType<MenuItem>().Single();
            edit.Open();
            Dispatcher.UIThread.RunJobs();

            edit.ContainerFromIndex(0).Should().BeOfType<MenuItem>().Which.IsEffectivelyEnabled.Should().BeFalse();
            edit.Close();
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void Menus_follow_the_fixed_order_then_registration_order()
    {
        var shell = new MainWindowViewModel([
            new MenuFeature(("Database", "Rebuild", null), ("Help", "Read the docs", null), ("Tools", "Open shell", null)),
            new MenuFeature(("File", "Open database", null), ("Plugins", "List plugins", null), ("Edit", "Copy", null)),
        ]);

        shell.Menus.Select(m => m.Header).Should().Equal("File", "Edit", "Tools", "Help", "Database", "Plugins");
    }

    [AvaloniaFact]
    public void Groups_within_a_menu_are_separated()
    {
        var shell = new MainWindowViewModel([
            new MenuFeature(("File", "Open database", "open"), ("File", "Exit", "exit")),
            new MenuFeature(("File", "Create database", "open"), ("File", "Close database", null)),
        ]);

        shell.Menus.Single().Items.Select(i => i.Header).Should().Equal(
            "Open database", "Create database", "-", "Exit", "-", "Close database");
    }

    [AvaloniaFact]
    public void A_separator_draws_as_a_separator()
    {
        var shell = new MainWindowViewModel([new MenuFeature(("File", "Open database", "open"), ("File", "Exit", "exit"))]);
        var window = new MainWindow { DataContext = shell };
        window.Show();
        try
        {
            var file = window.GetVisualDescendants().OfType<MenuItem>().Single();
            file.Open();
            Dispatcher.UIThread.RunJobs();

            file.ContainerFromIndex(1).Should().BeOfType<MenuItem>().Which.Classes.Should().Contain(":separator");
            file.Close();
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void A_key_gesture_registers_once()
    {
        var register = () => new StudioRegistry([new TestFeature(), new GestureFeature()]);

        register.Should().Throw<InvalidOperationException>().WithMessage("*Ctrl+T*");
    }

    [AvaloniaFact]
    public void Closing_again_while_a_guard_answers_asks_once()
    {
        var shell = new MainWindowViewModel([]);
        var document = new GuardedDocumentViewModel { Answer = new TaskCompletionSource<bool>() };
        shell.OpenDocument(document);
        var window = new MainWindow { DataContext = shell };
        window.Show();
        try
        {
            window.Close();
            window.Close();
            Dispatcher.UIThread.RunJobs();

            document.Asked.Should().Be(1);
            window.IsVisible.Should().BeTrue();

            document.Answer.SetResult(true);
            Dispatcher.UIThread.RunJobs();

            window.IsVisible.Should().BeFalse();
            document.Asked.Should().Be(2, "after a guard waited, one more pass checks nothing changed meanwhile, and it answers at once");
        }
        finally
        {
            document.Answer = null;
            document.AllowClose = true;
            window.Close();
        }
    }

    [AvaloniaFact]
    public void Menu_items_are_checked_again_when_the_active_document_changes_or_a_feature_asks()
    {
        var feature = new DocumentCommandFeature();
        var shell = new MainWindowViewModel([feature]);
        var command = shell.Menus.Single().Items.Single().Command!;
        var changes = 0;
        command.CanExecuteChanged += (_, _) => changes++;

        command.CanExecute(null).Should().BeFalse();
        shell.OpenDocument(new TestDocumentViewModel(null));
        changes.Should().Be(1);
        command.CanExecute(null).Should().BeTrue();

        feature.Paused = true;
        shell.InvalidateCommands();
        changes.Should().Be(2);
        command.CanExecute(null).Should().BeFalse();
    }

    [AvaloniaFact]
    public void Switching_tabs_restores_the_focus_inside_each_page()
    {
        var shell = new MainWindowViewModel([]);
        var window = new MainWindow { DataContext = shell };
        window.Show();
        try
        {
            var first = new FocusDocumentViewModel("first");
            var second = new FocusDocumentViewModel("second");
            shell.OpenDocument(first);
            Dispatcher.UIThread.RunJobs();
            var firstView = FocusViewOf(window, first);
            firstView.First.IsFocused.Should().BeTrue("a new page gets focus on its first focusable element");
            firstView.Second.Focus();

            shell.OpenDocument(second);
            Dispatcher.UIThread.RunJobs();
            FocusViewOf(window, second).First.IsFocused.Should().BeTrue();

            shell.OpenDocument(first);
            Dispatcher.UIThread.RunJobs();

            firstView.Second.IsFocused.Should().BeTrue();
        }
        finally
        {
            window.Close();
        }
    }

    private static FocusDocumentView FocusViewOf(Window window, IDocument document) =>
        window.GetVisualDescendants().OfType<FocusDocumentView>().Single(view => view.DataContext == document);

    private sealed class GestureFeature : IStudioFeature
    {
        public void Register(IStudioRegistrar registrar) =>
            registrar.AddMenu("File", "New tab", _ => Task.CompletedTask, new KeyGesture(Key.T, KeyModifiers.Control));
    }

    private static Control ViewOf(Window window, IDocument document) =>
        window.GetVisualDescendants().OfType<TestDocumentView>().Single(view => view.DataContext == document);

    private static DatabaseService UnopenedDatabase() =>
        new(new ConnectionOptions(Path.Combine(Path.GetTempPath(), "unopened.db")));
}
