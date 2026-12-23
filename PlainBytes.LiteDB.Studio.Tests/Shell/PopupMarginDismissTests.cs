using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AwesomeAssertions;
using PlainBytes.LiteDB.Studio.Styles;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Shell;

/// <summary>
/// A floating panel stands in a transparent margin for its shadow. A press in
/// that margin closes the popup, as a press outside it does: in the window's overlay layer the
/// margin doesn't take the pointer, so Fluent's light dismiss sees the press; on the desktop the
/// margin is part of the popup's window, so PopupMarginDismiss closes it.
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

    // On the desktop the press lands in the popup's own window, outside its panel: the dismissal
    // closes what a press outside would.
    [AvaloniaFact]
    public void Dismissing_closes_drop_downs_context_menus_and_whole_menus()
    {
        var combo = new ComboBox { ItemsSource = new[] { "Shared", "Direct" }, Width = 160 };
        var target = new Border { Width = 120, Height = 40 };
        var contextMenu = new ContextMenu { Items = { new MenuItem { Header = "Rename" } } };
        var recent = new MenuItem { Header = "Recent", ItemsSource = new[] { new MenuItem { Header = "orders.db" } } };
        var file = new MenuItem { Header = "File", ItemsSource = new object[] { new MenuItem { Header = "Open" }, recent } };
        var bar = new Menu { ItemsSource = new[] { file } };
        var window = Show(new StackPanel { Children = { combo, target, bar } });
        try
        {
            combo.IsDropDownOpen = true;
            Settle();
            PopupMarginDismiss.Dismiss(PopupOf(combo));
            combo.IsDropDownOpen.Should().BeFalse();

            contextMenu.Open(target);
            Settle();
            PopupMarginDismiss.Dismiss((Popup)contextMenu.Parent!);
            contextMenu.IsOpen.Should().BeFalse();

            file.Open();
            Settle();
            recent.Open();
            Settle();
            PopupMarginDismiss.Dismiss(PopupOf(recent));
            Settle();
            recent.IsSubMenuOpen.Should().BeFalse();
            file.IsSubMenuOpen.Should().BeFalse("a press in a submenu's margin closes the whole menu");
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void Only_points_outside_the_panel_are_in_its_margin()
    {
        var panel = new Border
        {
            Width = 100,
            Height = 50,
            Margin = new Thickness(20, 0, 20, 28),
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left,
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top,
        };
        var host = new Panel { Children = { panel } };
        var window = Show(host);
        try
        {
            PopupMarginDismiss.IsInMargin(panel, host, new Point(10, 10)).Should().BeTrue();
            PopupMarginDismiss.IsInMargin(panel, host, new Point(30, 10)).Should().BeFalse();
            PopupMarginDismiss.IsInMargin(panel, host, new Point(30, 60)).Should().BeTrue();
        }
        finally
        {
            window.Close();
        }
    }

    private static Popup PopupOf(TemplatedControl control) =>
        control.GetVisualDescendants().OfType<Popup>().Single(p => p.Name == "PART_Popup");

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
