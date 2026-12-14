using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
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

    // Drop-downs, tooltips and flyouts take Fluent's padding keys from the Space tokens: floating
    // lists inset their rows by Space1 on every side, as a menu does, with nothing added inside.
    [AvaloniaFact]
    public void Popup_panels_take_their_padding_from_the_space_tokens()
    {
        var space1 = (double)Resource("Space1")!;
        var space2 = (double)Resource("Space2")!;
        var space3 = (double)Resource("Space3")!;

        Resource("ComboBoxDropdownBorderPadding").Should().Be(new Thickness(space1));
        Resource("ComboBoxDropdownContentMargin").Should().Be(default(Thickness));
        Resource("AutoCompleteListPadding").Should().Be(new Thickness(space1));
        Resource("AutoCompleteListMargin").Should().Be(default(Thickness));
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
    // titles are subheadings), app-body, app-label, app-caption for meta, and app-mono for code,
    // data values and versions.
    [AvaloniaTheory]
    [InlineData("title", "TypeAppTitle")]
    [InlineData("heading", "TypeAppHeading")]
    [InlineData("subheading", "TypeAppHeading")]
    [InlineData("body", "TypeAppBody")]
    [InlineData("label", "TypeAppLabel")]
    [InlineData("caption", "TypeAppCaption")]
    [InlineData("code", "TypeAppMono")]
    [InlineData("mono", "TypeAppMono")]
    [InlineData("version", "TypeAppMono")]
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

    // A pane header's title (PaneHeader's pb-panehead__title) is app-label type.
    [AvaloniaFact]
    public void Pane_header_titles_take_app_label_type()
    {
        var title = new TextBlock { Text = "Databases" };
        var window = Show(new Border { Classes = { "panel-header" }, Child = title });
        try
        {
            title.FontSize.Should().Be((double)Resource("TypeAppLabelSize")!);
            title.FontWeight.Should().Be((FontWeight)Resource("TypeAppLabelWeight")!);
        }
        finally
        {
            window.Close();
        }
    }

    // The ring's corners are the target's grown by the ring's offset, as an outline's are: an
    // input's ring hugs its RadiusS edge (Field: offset 0), a choice's RadiusXs box gets a
    // RadiusS ring 2px out, and square grid and tree rows a square one, never RadiusL.
    [AvaloniaTheory]
    [InlineData("TextBox", "RadiusS", 1)]
    [InlineData("ComboBox", "RadiusS", 1)]
    [InlineData("CheckBox", "RadiusS", 2)]
    [InlineData("RadioButton", "RadiusS", 2)]
    [InlineData("TreeViewItem", "Radius0", 2)]
    [InlineData("DataGridRow", "Radius0", 2)]
    public void Focus_rings_follow_their_targets_corners(string kind, string corners, int widthsOut)
    {
        Control target = kind switch
        {
            "TextBox" => new TextBox(),
            "ComboBox" => new ComboBox(),
            "CheckBox" => new CheckBox { Content = "Read only" },
            "RadioButton" => new RadioButton { Content = "Shared" },
            "TreeViewItem" => new TreeViewItem { Header = "customers" },
            _ => new DataGridRow(),
        };
        var panel = new Panel { Children = { target } };
        var window = Show(panel);
        try
        {
            target.FocusAdorner.Should().NotBeNull();
            var ring = target.FocusAdorner!.Build().Should().BeOfType<Border>().Subject;
            panel.Children.Add(ring);
            window.UpdateLayout();

            double width = (double)Resource("FocusWidth")!;
            ring.CornerRadius.Should().Be((CornerRadius)Resource(corners)!);
            ring.BorderThickness.Should().Be(new Thickness(width));
            ring.Margin.Should().Be(new Thickness(-widthsOut * width), "the ring's outer edge is its offset and its own width out");
        }
        finally
        {
            window.Close();
        }
    }

    // Focused from the keyboard, a splitter's grip takes the ring (SplitView's
    // .pb-split__grip:focus-visible): FocusWidth of the accent, 2px out from the 5 by 24px grip,
    // and the divider itself none.
    [AvaloniaTheory]
    [InlineData(GridResizeDirection.Columns, 13, 32)]
    [InlineData(GridResizeDirection.Rows, 32, 13)]
    public void A_focused_splitter_rings_its_grip(GridResizeDirection direction, double width, double height)
    {
        var splitter = new GridSplitter { ResizeDirection = direction };
        var grid = new Grid { Width = 200, Height = 200, Children = { splitter } };
        var window = Show(grid);
        try
        {
            splitter.FocusAdorner.Should().BeNull("the ring is on the grip");
            Border Ring() => splitter.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "PART_GripFocus");
            Ring().IsVisible.Should().BeFalse();

            splitter.Focus(NavigationMethod.Tab);
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            var ring = Ring();
            ring.IsVisible.Should().BeTrue();
            ring.Bounds.Size.Should().Be(new Size(width, height));
            ring.BorderThickness.Should().Be(new Thickness((double)Resource("FocusWidth")!));
            ring.CornerRadius.Should().Be((CornerRadius)Resource("RadiusXs")!);
            window.TryFindResource("AccentBrush", window.ActualThemeVariant, out var accent).Should().BeTrue();
            ring.BorderBrush.Should().BeAssignableTo<ISolidColorBrush>().Which.Color.Should().Be(((ISolidColorBrush)accent!).Color);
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
