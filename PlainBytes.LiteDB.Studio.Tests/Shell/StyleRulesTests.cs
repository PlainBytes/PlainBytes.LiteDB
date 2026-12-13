using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Styling;
using AwesomeAssertions;
using PlainBytes.LiteDB.Studio.Tests.Shell.Gallery;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Shell;

public class StyleRulesTests
{
    // Corners come from the radius scale by role: RadiusM for buttons, RadiusS for inputs.
    [AvaloniaFact]
    public void Controls_take_their_corners_by_role()
    {
        var button = new Button { Content = "Open database" };
        var primary = new Button { Content = "Open", Classes = { "primary" } };
        var textBox = new TextBox();
        var window = Show(new StackPanel { Children = { button, primary, textBox } });
        try
        {
            StylePending.Check("rule control corners", RuleGroup.Controls, () =>
            {
                button.CornerRadius.Should().Be(Resource("RadiusM"));
                primary.CornerRadius.Should().Be(Resource("RadiusM"));
                textBox.CornerRadius.Should().Be(Resource("RadiusS"));
            });
        }
        finally
        {
            window.Close();
        }
    }

    // Menus, popovers and drop-downs take RadiusL corners.
    [AvaloniaFact]
    public void Overlays_take_the_large_radius() =>
        StylePending.Check("rule overlay corners", RuleGroup.Overlays, () => Resource("OverlayCornerRadius").Should().Be(Resource("RadiusL")));

    // A popup's one shadow is the ShadowOverlay its panel draws: it asks the window manager for none.
    [AvaloniaFact]
    public void Popups_ask_the_window_manager_for_no_shadow()
    {
        var popup = new Popup();
        var window = Show(new Panel { Children = { popup } });
        try
        {
            popup.WindowManagerAddShadowHint.Should().BeFalse();
        }
        finally
        {
            window.Close();
        }
    }

    // Drop-downs, tooltips and flyouts take Fluent's padding keys from the Space tokens.
    [AvaloniaFact]
    public void Popup_panels_take_their_padding_from_the_space_tokens()
    {
        var space1 = (double)Resource("Space1")!;
        var space2 = (double)Resource("Space2")!;
        var space3 = (double)Resource("Space3")!;

        Resource("ComboBoxDropdownBorderPadding").Should().Be(new Thickness(0, space1));
        Resource("AutoCompleteListPadding").Should().Be(new Thickness(0, space1));
        Resource("ToolTipBorderThemePadding").Should().Be(new Thickness(space2, space1));
        Resource("FlyoutContentThemePadding").Should().Be(new Thickness(space3));
    }

    // A menu insets its rows by Space1 on every side.
    [AvaloniaFact]
    public void Menus_inset_their_rows_by_space1() =>
        StylePending.Check("rule menu padding", RuleGroup.Overlays, () =>
            Resource("MenuFlyoutPresenterThemePadding").Should().Be(new Thickness((double)Resource("Space1")!)));

    [AvaloniaFact]
    public void Controls_show_a_2px_accent_focus_ring()
    {
        var button = new Button { Content = "Open database" };
        var panel = new Panel { Children = { button } };
        var window = Show(panel);
        try
        {
            button.FocusAdorner.Should().NotBeNull();
            var ring = button.FocusAdorner!.Build().Should().BeOfType<Border>().Subject;
            panel.Children.Add(ring);
            window.UpdateLayout();

            ring.BorderThickness.Should().Be(new Thickness((double)Resource("FocusWidth")!));
            window.TryFindResource("AccentBrush", window.ActualThemeVariant, out var accent).Should().BeTrue();
            ring.BorderBrush.Should().BeAssignableTo<ISolidColorBrush>()
                .Which.Color.Should().Be(((ISolidColorBrush)accent!).Color, "the ring is the system accent")
                .And.NotBe((Color)Resource("Indigo")!, "Indigo is the logo's and the SQL syntax's alone");

            // The ring follows the button's RadiusM corner, hugging it or 2px out from it.
            StylePending.Check("rule focus ring corners", RuleGroup.Controls, () =>
                ring.CornerRadius.Should().BeOneOf((CornerRadius)Resource("RadiusM")!, (CornerRadius)Resource("RadiusL")!));
        }
        finally
        {
            window.Close();
        }
    }

    // The app type scale: app-title once per view, app-heading for panels and dialogs (whose
    // titles are subheadings), app-body, app-label, and app-mono for code.
    [AvaloniaTheory]
    [InlineData("title", "TypeAppTitle")]
    [InlineData("heading", "TypeAppHeading")]
    [InlineData("subheading", "TypeAppHeading")]
    [InlineData("body", "TypeAppBody")]
    [InlineData("label", "TypeAppLabel")]
    [InlineData("code", "TypeAppMono")]
    public void Text_styles_take_their_type_from_the_app_scale(string style, string type)
    {
        var text = new TextBlock { Text = "Collections", Classes = { style } };
        var window = Show(text);
        try
        {
            StylePending.Check($"rule type {style}", RuleGroup.Controls, () =>
            {
                text.FontSize.Should().Be((double)Resource(type + "Size")!);
                text.FontWeight.Should().Be((FontWeight)Resource(type + "Weight")!);
            });
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void The_window_sets_app_body_type()
    {
        var window = Show(new TextBlock { Text = "Collections" });
        try
        {
            window.FontSize.Should().Be((double)Resource("TypeAppBodySize")!);
        }
        finally
        {
            window.Close();
        }
    }

    // The first and last shown segments close the switch's track, even when the last one is
    // hidden, as Plan is beside Text.
    [AvaloniaFact]
    public void The_first_and_last_shown_segments_close_the_track()
    {
        var text = new RadioButton { Content = "Text", Classes = { "segment" } };
        var plan = new RadioButton { Content = "Plan", Classes = { "segment" }, IsVisible = false };
        var window = Show(new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, Children = { text, plan } });
        try
        {
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            text.Classes.Should().Contain(["segment-first", "segment-last"], "Plan is hidden, so Text is first and last");

            plan.IsVisible = true;
            text.Classes.Should().Contain("segment-first").And.NotContain("segment-last");
            plan.Classes.Should().Contain("segment-last").And.NotContain("segment-first");

            plan.IsVisible = false;
            text.Classes.Should().Contain(["segment-first", "segment-last"]);
        }
        finally
        {
            window.Close();
        }
    }

    private static Window Show(Control content)
    {
        var window = new Window { RequestedThemeVariant = ThemeVariant.Light, Content = content };
        window.Show();
        return window;
    }

    private static object? Resource(string key)
    {
        Application.Current!.TryGetResource(key, Application.Current.ActualThemeVariant, out var value).Should().BeTrue();
        return value;
    }
}
