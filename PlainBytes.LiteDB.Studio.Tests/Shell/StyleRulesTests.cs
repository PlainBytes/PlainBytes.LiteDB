using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Styling;
using AwesomeAssertions;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Shell;

public class StyleRulesTests
{
    [AvaloniaFact]
    public void Controls_have_square_corners()
    {
        var button = new Button { Content = "Open database" };
        var primary = new Button { Content = "Open", Classes = { "primary" } };
        var textBox = new TextBox();
        var window = Show(new StackPanel { Children = { button, primary, textBox } });
        try
        {
            button.CornerRadius.Should().Be(new CornerRadius(0));
            primary.CornerRadius.Should().Be(new CornerRadius(0));
            textBox.CornerRadius.Should().Be(new CornerRadius(0));
            Resource("ControlCornerRadius").Should().Be(new CornerRadius(0));
            Resource("OverlayCornerRadius").Should().Be(new CornerRadius(0));
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void Popups_ask_for_no_shadow()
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

    // Menus, drop-downs, tooltips and flyouts take Fluent's padding keys from the Space tokens.
    [AvaloniaFact]
    public void Popup_panels_take_their_padding_from_the_space_tokens()
    {
        var space1 = (double)Resource("Space1")!;
        var space2 = (double)Resource("Space2")!;
        var space3 = (double)Resource("Space3")!;

        Resource("MenuFlyoutPresenterThemePadding").Should().Be(new Thickness(0, space1));
        Resource("ComboBoxDropdownBorderPadding").Should().Be(new Thickness(0, space1));
        Resource("AutoCompleteListPadding").Should().Be(new Thickness(0, space1));
        Resource("ToolTipBorderThemePadding").Should().Be(new Thickness(space2, space1));
        Resource("FlyoutContentThemePadding").Should().Be(new Thickness(space3));
    }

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

            ring.BorderThickness.Should().Be(new Thickness(2));
            ring.CornerRadius.Should().Be(new CornerRadius(0));
            window.TryFindResource("AccentBrush", window.ActualThemeVariant, out var accent).Should().BeTrue();
            ring.BorderBrush.Should().BeAssignableTo<ISolidColorBrush>()
                .Which.Color.Should().Be(((ISolidColorBrush)accent!).Color, "the ring is the system accent")
                .And.NotBe(Color.Parse("#5039F2"), "Indigo is the logo's alone");
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaTheory]
    [InlineData("heading", "TypeHeadingSize", "TypeHeadingWeight")]
    [InlineData("subheading", "TypeSubheadingSize", "TypeSubheadingWeight")]
    [InlineData("label", "TypeLabelSize", "TypeLabelWeight")]
    [InlineData("code", "TypeCodeSize", "TypeCodeWeight")]
    public void Text_styles_take_their_type_from_the_tokens(string style, string size, string weight)
    {
        var text = new TextBlock { Text = "Collections", Classes = { style } };
        var window = Show(text);
        try
        {
            text.FontSize.Should().Be((double)Resource(size)!);
            text.FontWeight.Should().Be((FontWeight)Resource(weight)!);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void The_window_sets_body_small_type()
    {
        var window = Show(new TextBlock { Text = "Collections" });
        try
        {
            window.FontSize.Should().Be((double)Resource("TypeBodySmallSize")!);
        }
        finally
        {
            window.Close();
        }
    }

    // Neighbours share their 1px edge, and the last shown segment keeps its own, even when the
    // last one is hidden, as Plan is beside Text.
    [AvaloniaFact]
    public void Only_the_last_shown_segment_keeps_its_right_edge()
    {
        var text = new RadioButton { Content = "Text", Classes = { "segment" } };
        var plan = new RadioButton { Content = "Plan", Classes = { "segment" }, IsVisible = false };
        var window = Show(new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, Children = { text, plan } });
        try
        {
            text.Margin.Should().Be(default(Thickness), "Plan is hidden, so Text is last");

            plan.IsVisible = true;
            text.Margin.Should().Be(new Thickness(0, 0, -1, 0));
            plan.Margin.Should().Be(default(Thickness));

            plan.IsVisible = false;
            text.Margin.Should().Be(default(Thickness));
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
