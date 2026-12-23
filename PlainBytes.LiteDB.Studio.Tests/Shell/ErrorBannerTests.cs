using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AwesomeAssertions;
using CommunityToolkit.Mvvm.Input;
using PlainBytes.LiteDB.Studio.Features;
using PlainBytes.LiteDB.Studio.Services;
using PlainBytes.LiteDB.Studio.Shell;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Shell;

public class ErrorBannerTests
{
    [AvaloniaFact]
    public async Task A_throwing_menu_item_shows_the_banner_instead_of_crashing()
    {
        var shell = new MainWindowViewModel([new ThrowingFeature()]);
        var command = (IAsyncRelayCommand)shell.Menus.Single().Items.Single().Command!;

        await command.ExecuteAsync(null);

        shell.ErrorBanner.Message.Should().Be("The item failed.");
        shell.ErrorBanner.IsVisible.Should().BeTrue();
        shell.ErrorBanner.DismissCommand.Execute(null);
        shell.ErrorBanner.Message.Should().BeNull();
        shell.ErrorBanner.IsVisible.Should().BeFalse();
    }

    [AvaloniaFact]
    public async Task A_throwing_sidebar_context_item_shows_the_banner()
    {
        var shell = new MainWindowViewModel([new ThrowingFeature()]);
        await using var database = new DatabaseService(new ConnectionOptions(Path.Combine(Path.GetTempPath(), "unopened.db")));
        var command = (IAsyncRelayCommand)shell.GetSidebarContext(new SidebarNode(SidebarNodeKind.Database, database)).Single().Command!;

        await command.ExecuteAsync(null);

        shell.ErrorBanner.Message.Should().Be("The context item failed.");
    }

    [AvaloniaFact]
    public void A_throwing_shortcut_shows_the_banner()
    {
        var shell = new MainWindowViewModel([new ThrowingFeature()]);
        var window = new MainWindow { DataContext = shell };
        window.Show();
        try
        {
            window.KeyBindings.Single().Command!.Execute(null);
            Dispatcher.UIThread.RunJobs();

            shell.ErrorBanner.Message.Should().Be("The item failed.");
            window.IsVisible.Should().BeTrue();
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task A_throwing_close_guard_on_a_tab_shows_the_banner()
    {
        var shell = new MainWindowViewModel([]);
        var answer = new TaskCompletionSource<bool>();
        answer.SetException(new InvalidOperationException("The guard failed."));
        var document = new GuardedDocumentViewModel { Answer = answer };
        shell.OpenDocument(document);

        await shell.DocumentHost.CloseCommand.ExecuteAsync(document);

        shell.ErrorBanner.Message.Should().Be("The guard failed.");
        shell.Documents.Should().Equal(document);
    }

    [AvaloniaFact]
    public async Task A_throwing_close_guard_while_the_window_closes_shows_the_banner()
    {
        var shell = new MainWindowViewModel([]);
        var answer = new TaskCompletionSource<bool>();
        var document = new GuardedDocumentViewModel { Answer = answer };
        shell.OpenDocument(document);
        var window = new MainWindow { DataContext = shell };
        window.Show();
        try
        {
            window.Close();
            answer.SetException(new InvalidOperationException("The guard failed."));
            Dispatcher.UIThread.RunJobs();

            window.IsVisible.Should().BeTrue();
            shell.ErrorBanner.Message.Should().Contain("The guard failed.");
        }
        finally
        {
            document.Answer = null;
            document.AllowClose = true;
            window.Close();
            await UiWait.UntilAsync(() => !window.IsVisible);
        }
    }

    [AvaloniaFact]
    public void A_feature_that_fails_to_register_is_reported_and_the_rest_start()
    {
        var shell = new MainWindowViewModel([new FailingRegistrationFeature(), new TestFeature()]);

        shell.ErrorBanner.Message.Should().Be("The FailingRegistrationFeature feature could not be loaded. Registration failed.");
        shell.Menus.Select(menu => menu.Header).Should().Equal("Tools");
        shell.Registry.Documents.Keys.Should().Equal(TestFeature.Kind);
    }

    [AvaloniaFact]
    public void A_shell_feature_can_report_an_error()
    {
        IStudioShell shell = new MainWindowViewModel([]);

        shell.ShowError("The export failed.");

        ((MainWindowViewModel)shell).ErrorBanner.Message.Should().Be("The export failed.");
    }

    [AvaloniaFact]
    public void The_banner_shows_the_error_in_words_and_dismisses()
    {
        var shell = new MainWindowViewModel([]);
        var window = new MainWindow { DataContext = shell };
        window.Show();
        try
        {
            var host = window.FindControl<ContentControl>("ErrorBanner")!;
            host.IsVisible.Should().BeFalse();

            shell.ShowError("The export failed.");
            Dispatcher.UIThread.RunJobs();

            host.IsVisible.Should().BeTrue();
            var view = window.GetVisualDescendants().OfType<ErrorBannerView>().Single();
            var bar = view.FindControl<HeaderedContentControl>("Bar")!;
            bar.Classes.Should().Contain(["message", "fail"]);
            var word = bar.GetVisualDescendants().OfType<TextBlock>().Single(text => text.Text == "Error");
            word.Foreground.Should().BeAssignableTo<ISolidColorBrush>()
                .Which.Color.Should().Be(SignalFail(window));
            view.FindControl<TextBlock>("MessageText")!.Text.Should().Be("The export failed.");

            // What a screen reader says at once, when the bar appears and when its message changes.
            AutomationProperties.GetLiveSetting(bar).Should().Be(AutomationLiveSetting.Assertive);
            var peer = ControlAutomationPeer.CreatePeerForElement(bar);
            peer.GetName().Should().Be("Error: The export failed.");
            var said = new List<object?>();
            peer.PropertyChanged += (_, e) => said.Add(e.NewValue);
            shell.ShowError("The import failed.");
            Dispatcher.UIThread.RunJobs();
            said.Should().Contain("Error: The import failed.");
        }
        finally
        {
            window.Close();
        }
    }

    // Dismiss works from the pointer and from the keyboard, and the next error shows again.
    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void Dismiss_hides_the_banner_until_the_next_error(bool byKey)
    {
        var shell = new MainWindowViewModel([]);
        var window = new MainWindow { DataContext = shell };
        window.Show();
        try
        {
            var host = window.FindControl<ContentControl>("ErrorBanner")!;
            shell.ShowError("The export failed.");
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            var dismiss = window.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "DismissButton");
            dismiss.Content.Should().Be("Dismiss");

            if (byKey)
            {
                dismiss.Focus(NavigationMethod.Tab);
                window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
                window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            }
            else
            {
                var at = dismiss.TranslatePoint(new Point(dismiss.Bounds.Width / 2, dismiss.Bounds.Height / 2), window)!.Value;
                window.MouseDown(at, MouseButton.Left);
                window.MouseUp(at, MouseButton.Left);
            }

            Dispatcher.UIThread.RunJobs();
            shell.ErrorBanner.Message.Should().BeNull();
            host.IsVisible.Should().BeFalse();

            shell.ShowError("The export failed.");
            Dispatcher.UIThread.RunJobs();
            host.IsEffectivelyVisible.Should().BeTrue();
        }
        finally
        {
            window.Close();
        }
    }

    private static Color SignalFail(Window window)
    {
        Application.Current!.TryGetResource("SignalFailBrush", window.ActualThemeVariant, out var brush).Should().BeTrue();
        return ((ISolidColorBrush)brush!).Color;
    }

    private sealed class ThrowingFeature : IStudioFeature
    {
        public void Register(IStudioRegistrar registrar)
        {
            registrar.AddMenu("Tools", "Fail", _ => throw new InvalidOperationException("The item failed."),
                new Avalonia.Input.KeyGesture(Avalonia.Input.Key.F, Avalonia.Input.KeyModifiers.Control));
            registrar.AddSidebarContext(_ => true, "Fail", async _ =>
            {
                await Task.Yield();
                throw new InvalidOperationException("The context item failed.");
            });
        }
    }

    private sealed class FailingRegistrationFeature : IStudioFeature
    {
        public void Register(IStudioRegistrar registrar)
        {
            registrar.AddMenu("File", "Half registered", _ => Task.CompletedTask);
            registrar.AddDocument("half", _ => new TestDocumentViewModel(null));
            throw new InvalidOperationException("Registration failed.");
        }
    }
}
