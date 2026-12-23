using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AvaloniaEdit;
using AvaloniaEdit.CodeCompletion;
using AwesomeAssertions;
using PlainBytes.LiteDB.Studio.Features.SqlEditor;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Shell;

/// <summary>
/// A floating panel stands in a transparent margin for its shadow. A press in that margin closes
/// the popup, as a press outside it does. In the window's overlay layer the margin doesn't take
/// the pointer, so the light dismiss sees the press. On the desktop the margin is part of the
/// popup's window: PlainBytesTheme closes its own panels, and PopupMarginDismiss the completion
/// list and the suggestions of an auto-complete box.
/// </summary>
public class PopupMarginDismissTests
{
    [AvaloniaFact]
    public void A_press_in_the_margin_closes_an_open_drop_down()
    {
        var combo = new ComboBox { ItemsSource = new[] { "Shared", "Direct" }, Width = 160, SelectedIndex = 0 };
        var window = Show(combo);
        try
        {
            combo.IsDropDownOpen = true;
            Settle();
            var point = InMargin(OpenPanel(window, "PopupBorder").FindAncestorOfType<Panel>()!, window);

            window.MouseDown(point, MouseButton.Left);
            window.MouseUp(point, MouseButton.Left);
            Settle();

            combo.IsDropDownOpen.Should().BeFalse();
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void A_press_in_the_margin_closes_an_open_context_menu()
    {
        var target = new Border { Width = 120, Height = 40 };
        var menu = new ContextMenu { Placement = PlacementMode.Bottom, Items = { new MenuItem { Header = "Rename" } } };
        var window = Show(target);
        try
        {
            menu.Open(target);
            Settle();
            var point = InMargin(menu, window);

            window.MouseDown(point, MouseButton.Left);
            window.MouseUp(point, MouseButton.Left);
            Settle();

            menu.IsOpen.Should().BeFalse();
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaTheory]
    [InlineData("drop-down")]
    [InlineData("context menu")]
    [InlineData("submenu")]
    [InlineData("suggestions")]
    [InlineData("completion list")]
    public void A_press_in_the_margin_of_a_popup_window_closes_it(string kind)
    {
        using var popups = new PopupWindows();
        var popup = OpenedPopup.Open(kind);
        try
        {
            Settle();
            popup.IsOpen().Should().BeTrue();
            var root = TopLevel.GetTopLevel(popup.Panel()).Should().BeOfType<PopupRoot>().Subject;

            var panel = popup.Panel();
            var below = panel.TranslatePoint(new Point(panel.Bounds.Width / 2, panel.Bounds.Height + 5), root)!.Value;

            root.MouseDown(below, MouseButton.Left);

            popup.IsOpen().Should().BeFalse();
        }
        finally
        {
            popup.Window.Close();
        }
    }

    [AvaloniaTheory]
    [InlineData("suggestions")]
    [InlineData("completion list")]
    public void A_press_on_the_panel_of_a_popup_window_reaches_it(string kind)
    {
        using var popups = new PopupWindows();
        var popup = OpenedPopup.Open(kind);
        try
        {
            Settle();
            var root = TopLevel.GetTopLevel(popup.Panel()).Should().BeOfType<PopupRoot>().Subject;
            var row = popup.Panel().GetVisualDescendants().OfType<ListBoxItem>().First();
            bool? handled = null;
            row.AddHandler(InputElement.PointerPressedEvent, (_, e) => handled = e.Handled, RoutingStrategies.Tunnel, handledEventsToo: true);

            root.MouseDown(row.TranslatePoint(new Point(5, 5), root)!.Value, MouseButton.Left);

            handled.Should().BeFalse();
        }
        finally
        {
            popup.Window.Close();
        }
    }

    // A popup with nothing round its panel to press on, such as one of an app's own, stays.
    [AvaloniaFact]
    public void A_press_beside_the_panel_of_another_popup_is_left_alone()
    {
        using var popups = new PopupWindows();
        var target = new Border { Width = 120, Height = 40 };
        var panel = new Border { Width = 100, Height = 40, Margin = new Thickness(20), Background = Brushes.White };
        var popup = new Popup { PlacementTarget = target, Child = panel };
        var window = Show(new Panel { Children = { target, popup } });
        try
        {
            popup.IsOpen = true;
            Settle();
            var root = TopLevel.GetTopLevel(panel).Should().BeOfType<PopupRoot>().Subject;

            root.MouseDown(new Point(5, 5), MouseButton.Left);
            Settle();

            popup.IsOpen.Should().BeTrue();
        }
        finally
        {
            window.Close();
        }
    }

    // The lists would also close as focus moves to their window, which hides whether the press
    // closes them, so neither depends on the focus here.
    private sealed record OpenedPopup(Window Window, Func<Control> Panel, Func<bool> IsOpen)
    {
        public static OpenedPopup Open(string kind)
        {
            switch (kind)
            {
                case "drop-down":
                    var combo = new ComboBox { ItemsSource = new[] { "Shared", "Direct" }, Width = 160 };
                    var window = Show(combo);
                    combo.IsDropDownOpen = true;
                    return new OpenedPopup(window, () => ChildOf(combo), () => combo.IsDropDownOpen);

                case "context menu":
                    var target = new Border { Width = 120, Height = 40 };
                    var context = new ContextMenu { Placement = PlacementMode.Bottom, Items = { new MenuItem { Header = "Rename" } } };
                    window = Show(target);
                    context.Open(target);
                    return new OpenedPopup(window, () => context, () => context.IsOpen);

                case "submenu":
                    var recent = new MenuItem { Header = "Recent", ItemsSource = new[] { new MenuItem { Header = "orders.db" } } };
                    var file = new MenuItem { Header = "File", ItemsSource = new object[] { new MenuItem { Header = "Open" }, recent } };
                    window = Show(new Menu { ItemsSource = new[] { file } });
                    file.Open();
                    Settle();
                    recent.Open();
                    // The whole menu closes.
                    return new OpenedPopup(window, () => ChildOf(recent), () => recent.IsSubMenuOpen || file.IsSubMenuOpen);

                case "suggestions":
                    var box = new AutoCompleteBox { ItemsSource = new[] { "en-US", "en-GB" }, Width = 160, MinimumPopulateDelay = TimeSpan.Zero };
                    window = Show(box);
                    box.Text = "en";
                    Settle();
                    box.IsDropDownOpen = true;
                    return new OpenedPopup(window, () => ChildOf(box), () => box.IsDropDownOpen);

                default:
                    var editor = new TextEditor { Width = 200, Height = 100 };
                    editor.Styles.Add(AvaloniaEditTheme());
                    window = Show(editor);
                    editor.TextArea.Focus();
                    var completion = new CompletionWindow(editor.TextArea) { CloseAutomatically = false };
                    completion.CompletionList.CompletionData.Add(new SqlCompletionData("SELECT", SqlCompletionKind.Keyword));
                    completion.Styles.Add(AvaloniaEditTheme());
                    completion.Show();
                    return new OpenedPopup(window, () => completion.CompletionList, () => completion.IsOpen);
            }
        }
    }

    private static Control ChildOf(Control owner) => owner.GetVisualDescendants().OfType<Popup>().First().Child!;

    private static StyleInclude AvaloniaEditTheme() => new(new Uri("avares://PlainBytes.LiteDB.Studio/"))
    {
        Source = new Uri("avares://AvaloniaEdit/Themes/Fluent/AvaloniaEdit.xaml"),
    };

    /// <summary>
    /// Gives each popup a window of its own, as the desktop does. Headless windows host popups in
    /// their overlay layer, by an option with no public way to change it once the app runs.
    /// </summary>
    private sealed class PopupWindows : IDisposable
    {
        private readonly AvaloniaHeadlessPlatformOptions _options;

        public PopupWindows()
        {
            var window = new Window();
            var platform = window.PlatformImpl!;
            _options = (AvaloniaHeadlessPlatformOptions)platform.GetType()
                .GetField("_options", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(platform)!;
            window.Close();
            _options.OverlayPopups = false;
        }

        public void Dispose() => _options.OverlayPopups = true;
    }

    private static Border OpenPanel(Window window, string name) =>
        window.GetVisualDescendants().OfType<Border>().Single(b => b.Name == name && b.IsEffectivelyVisible);

    // A point in the room on the panel's left, half way down it: inside the popup, outside the panel.
    private static Point InMargin(Control panel, Window window)
    {
        panel.Margin.Left.Should().BeGreaterThan(2, "the panel stands in room for its shadow");
        var origin = panel.TranslatePoint(default, window)!.Value;
        return new Point(origin.X - (panel.Margin.Left / 2), origin.Y + (panel.Bounds.Height / 2));
    }

    private static Window Show(Control content)
    {
        var window = new Window { Width = 600, Height = 400, Content = new Panel { Margin = new Thickness(100), Children = { content } } };
        window.Show();
        Settle();
        return window;
    }

    private static void Settle()
    {
        for (int i = 0; i < 5; i++)
        {
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        }
    }
}
