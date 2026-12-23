using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Styling;
using AwesomeAssertions;
using PlainBytes.LiteDB.Studio.Controls;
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

    // Drop-downs, tooltips and flyouts take their padding from the Space tokens: floating lists
    // inset their rows by Space1 on every side, as a menu does, with nothing added inside.
    [AvaloniaFact]
    public void Popup_panels_take_their_padding_from_the_space_tokens()
    {
        var space1 = (double)Resource("Space1")!;
        var space2 = (double)Resource("Space2")!;
        var space3 = (double)Resource("Space3")!;
        var tip = new ToolTip { Content = "Close tab" };
        var flyout = new FlyoutPresenter { Content = "customers" };
        var combo = new ComboBox { ItemsSource = new[] { "Shared", "Direct" } };
        var box = new AutoCompleteBox { ItemsSource = new[] { "en-US", "en-GB" }, MinimumPrefixLength = 0 };
        var window = Show(new StackPanel { Children = { tip, flyout, combo, box } });
        try
        {
            window.UpdateLayout();
            tip.Padding.Should().Be(new Thickness(space2, space1));
            flyout.Padding.Should().Be(new Thickness(space3));

            combo.IsDropDownOpen = true;
            Settle();
            RowInset(combo, "PopupBorder").Should().Be(new Point(space1, space1));
            combo.IsDropDownOpen = false;

            box.Focus();
            box.Text = "en";
            box.IsDropDownOpen = true;
            Settle();
            RowInset(box, "PART_SuggestionsContainer").Should().Be(new Point(space1, space1));
        }
        finally
        {
            window.Close();
        }

        // Where the first row starts inside the panel's edge.
        Point RowInset(Control owner, string name)
        {
            var panel = window.GetVisualDescendants().OfType<Border>().Single(b => b.Name == name && b.TemplatedParent == owner);
            var row = panel.GetVisualDescendants().OfType<ListBoxItem>().First();
            return row.TranslatePoint(default, panel)!.Value - new Point(panel.BorderThickness.Left, panel.BorderThickness.Top);
        }
    }

    // A menu insets its rows by Space1 on every side.
    [AvaloniaFact]
    public void Menus_inset_their_rows_by_space1()
    {
        var flyout = new MenuFlyoutPresenter();
        var context = new ContextMenu();
        var window = Show(new StackPanel { Children = { flyout, context } });
        try
        {
            window.UpdateLayout();
            StylePending.Check("rule menu padding", RuleGroup.Overlays, () =>
            {
                flyout.Padding.Should().Be(new Thickness((double)Resource("Space1")!));
                context.Padding.Should().Be(new Thickness((double)Resource("Space1")!));
            });
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void Controls_show_a_2px_accent_focus_ring()
    {
        var button = new Button { Content = "Open database" };
        var window = Show(new Panel { Children = { button } });
        try
        {
            button.Focus(NavigationMethod.Tab);
            Settle();
            var adorner = AdornerLayer.GetAdornerLayer(button)!.Children.Should().ContainSingle(a => AdornerLayer.GetAdornedElement(a) == button).Subject;
            var ring = adorner.GetSelfAndVisualDescendants().OfType<Border>().Should().ContainSingle().Subject;

            ring.BorderThickness.Should().Be(new Thickness((double)Resource("FocusWidth")!));
            window.TryFindResource("IndigoBrush", window.ActualThemeVariant, out var accent).Should().BeTrue();
            ring.BorderBrush.Should().BeAssignableTo<ISolidColorBrush>()
                .Which.Color.Should().Be(((ISolidColorBrush)accent!).Color, "the ring is the accent")
                .And.Be((Color)Resource("Indigo")!, "the accent is Indigo");

            // The ring stands FocusOffset out from the button and keeps that distance round its
            // RadiusM corners.
            double reach = (double)Resource("FocusOffset")! + (double)Resource("FocusWidth")!;
            StylePending.Check("rule focus ring corners", RuleGroup.Controls, () =>
                ring.CornerRadius.Should().Be(new CornerRadius(((CornerRadius)Resource("RadiusM")!).TopLeft + reach)));
            ring.TranslatePoint(default, button).Should().Be(new Point(-reach, -reach));
            ring.Bounds.Size.Should().Be(button.Bounds.Size.Inflate(new Thickness(reach)));
        }
        finally
        {
            window.Close();
        }
    }

    // The app type scale: app-heading for panels and dialogs (whose
    // titles are subheadings), app-body, app-label, app-caption for meta, and app-mono for code,
    // data values and versions.
    [AvaloniaTheory]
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

    // An empty state (EmptyState) keeps the theme's look: a title in app-heading type over a sentence
    // in muted app-body, centred.
    [AvaloniaFact]
    public void An_empty_state_is_a_heading_over_a_muted_sentence_in_the_centre()
    {
        var title = new TextBlock { Text = "No files", Classes = { "title" } };
        var sentence = new TextBlock { Text = "Upload a file to store it here." };
        var empty = new StackPanel { Classes = { "empty" }, Children = { new PathIcon(), title, sentence } };
        var window = Show(empty);
        try
        {
            title.FontSize.Should().Be((double)Resource("TypeAppHeadingSize")!);
            title.FontWeight.Should().Be((FontWeight)Resource("TypeAppHeadingWeight")!);
            title.LineHeight.Should().Be((double)Resource("TypeAppHeadingLineHeight")!);
            ((ISolidColorBrush)title.Foreground!).Color.Should().Be((Color)Resource("Ink")!);
            sentence.FontSize.Should().Be((double)Resource("TypeAppBodySize")!);
            ((ISolidColorBrush)sentence.Foreground!).Color.Should().Be((Color)Resource("InkMuted")!);
            title.HorizontalAlignment.Should().Be(Avalonia.Layout.HorizontalAlignment.Center);
            empty.VerticalAlignment.Should().Be(Avalonia.Layout.VerticalAlignment.Center);
        }
        finally
        {
            window.Close();
        }
    }

    // A pane header (PaneHeader) is ControlL tall with a Line hairline below it, and its title is
    // app-label type in ink, in line with what the Studio puts under it.
    [AvaloniaFact]
    public void Pane_headers_are_a_label_over_a_hairline()
    {
        var header = new HeaderedContentControl { Classes = { "pane-header" }, Header = "Databases", VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top };
        var window = Show(header);
        try
        {
            window.UpdateLayout();
            header.Bounds.Height.Should().Be((double)Resource("ControlL")!);
            header.CornerRadius.Should().Be(Resource("Radius0"));
            var line = header.GetVisualDescendants().OfType<Border>().Should().ContainSingle(b => b.Background != null).Subject;
            ((ISolidColorBrush)line.Background!).Color.Should().Be((Color)Resource("Line")!);
            new Rect(line.TranslatePoint(default, header)!.Value, line.Bounds.Size).Should().Be(new Rect(0, header.Bounds.Height - 1, header.Bounds.Width, 1));

            var title = header.GetVisualDescendants().OfType<TextBlock>().Single();
            title.FontSize.Should().Be((double)Resource("TypeAppLabelSize")!);
            title.FontWeight.Should().Be((FontWeight)Resource("TypeAppLabelWeight")!);
            ((ISolidColorBrush)title.Foreground!).Color.Should().Be((Color)Resource("Ink")!);
            title.TranslatePoint(default, header)!.Value.X.Should().Be(((Thickness)Resource("PanePadding")!).Left);
        }
        finally
        {
            window.Close();
        }
    }

    // The ring's corners are the target's grown by how far out the ring reaches, as an outline's
    // are: an input's ring hugs its RadiusS edge (Field: offset 0), so RadiusM round its own 2px; a
    // choice's stands 2px out from its box, so 4px more than the box's corners, RadiusM round a
    // check box's RadiusXs and RadiusL round a radio button's RadiusS; and square grid and tree
    // rows, which clip to their bounds, get a square one inside them.
    [AvaloniaTheory]
    [InlineData("TextBox", "RadiusM", 1)]
    [InlineData("ComboBox", "RadiusM", 1)]
    [InlineData("CheckBox", "RadiusM", 2)]
    [InlineData("RadioButton", "RadiusL", 2)]
    [InlineData("TreeViewItem", "Radius0", 0)]
    [InlineData("DataGridRow", "Radius0", 0)]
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
            Border ring;
            double outset;
            if (target is TextBox or ComboBox or CheckBox or RadioButton)
            {
                target.FocusAdorner.Should().BeNull("the template draws the ring, so a second one would lie over it");
                ring = target.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "Ring");
                ring.IsVisible.Should().BeFalse();
                target.Focus(NavigationMethod.Tab);
                ring.IsVisible.Should().BeTrue();
                outset = ring.Margin.Left;
                // A choice's ring is a Border in one that stands off by the offset.
                if (ring.Child is Border inner)
                {
                    ring = inner;
                    outset += inner.Margin.Left;
                }
            }
            else
            {
                target.FocusAdorner.Should().NotBeNull();
                ring = target.FocusAdorner!.Build().Should().BeOfType<Border>().Subject;
                panel.Children.Add(ring);
                outset = ring.Margin.Left;
            }

            window.UpdateLayout();

            double width = (double)Resource("FocusWidth")!;
            ring.CornerRadius.Should().Be((CornerRadius)Resource(corners)!);
            ring.BorderBrush.Should().BeAssignableTo<ISolidColorBrush>().Which.Color.Should().Be((Color)Resource("Indigo")!);
            ring.BorderThickness.Should().Be(new Thickness(width));
            outset.Should().Be(-widthsOut * width, "the ring's outer edge is its offset and its own width out, or the target's own edge");
        }
        finally
        {
            window.Close();
        }
    }

    // The text box inside an auto-complete box takes the focus and draws the ring, outside its
    // edge, so nothing may cut it off: the frame shows it whole, FocusWidth thick on every side.
    [AvaloniaTheory]
    [InlineData("Light")]
    [InlineData("Dark")]
    public void A_focused_auto_complete_box_shows_its_whole_ring(string theme)
    {
        var variant = theme == "Dark" ? ThemeVariant.Dark : ThemeVariant.Light;
        var box = new AutoCompleteBox { Width = 160, Margin = new Thickness(20) };
        var window = Show(new Panel { Children = { box } }, variant);
        try
        {
            box.Focus(NavigationMethod.Tab);
            Settle();

            box.FocusAdorner.Should().BeNull("the text box inside draws the ring");
            var inner = box.GetVisualDescendants().OfType<TextBox>().Single();
            inner.Padding.Should().Be((Thickness)Resource("FieldTextPadding")!, "its text lines up with a text box's");
            using var frame = window.CaptureRenderedFrame()!;
            Application.Current!.TryGetResource("Indigo", variant, out var indigo).Should().BeTrue();
            var at = new Rect(box.TranslatePoint(default, window)!.Value, box.Bounds.Size);
            for (int step = 1; step <= (int)(double)Resource("FocusWidth")!; step++)
            {
                Pixel(frame, at.Center.X, at.Top - step).Should().Be((Color)indigo!, $"the ring shows {step}px above the box");
                Pixel(frame, at.Center.X, at.Bottom + step - 1).Should().Be((Color)indigo!, $"the ring shows {step}px below the box");
                Pixel(frame, at.Left - step, at.Center.Y).Should().Be((Color)indigo!, $"the ring shows {step}px left of the box");
                Pixel(frame, at.Right + step - 1, at.Center.Y).Should().Be((Color)indigo!, $"the ring shows {step}px right of the box");
            }
        }
        finally
        {
            window.Close();
        }
    }

    // The suggestions' panel doesn't clip, as that would hide its shadow, so its square scroll
    // bar has to stay within the rounded corners by itself.
    [AvaloniaFact]
    public void A_long_suggestion_list_keeps_its_scroll_bar_within_the_rounded_corners()
    {
        var box = new AutoCompleteBox
        {
            ItemsSource = Enumerable.Range(1, 40).Select(i => $"item {i}").ToArray(),
            MinimumPrefixLength = 0,
            MaxDropDownHeight = 160,
            Width = 160,
        };
        var window = Show(new Panel { Children = { box } });
        try
        {
            box.Focus();
            box.Text = "item";
            box.IsDropDownOpen = true;
            Settle();

            var panel = window.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "PART_SuggestionsContainer");
            var bar = panel.GetVisualDescendants().OfType<ScrollBar>().Single(b => b.Orientation == Avalonia.Layout.Orientation.Vertical && b.IsEffectivelyVisible);
            var at = new Rect(bar.TranslatePoint(default, panel)!.Value, bar.Bounds.Size);
            double radius = panel.CornerRadius.TopRight;
            double inner = radius - panel.BorderThickness.Right;
            foreach (var (corner, y) in new[] { (at.TopRight, radius), (at.BottomRight, panel.Bounds.Height - radius) })
            {
                double dx = Math.Max(0, corner.X - (panel.Bounds.Width - radius));
                double dy = y == radius ? Math.Max(0, y - corner.Y) : Math.Max(0, corner.Y - y);
                Math.Sqrt((dx * dx) + (dy * dy)).Should().BeLessThanOrEqualTo(inner, "the thumb stays inside the panel's edge");
            }
        }
        finally
        {
            window.Close();
        }
    }

    // Focused from the keyboard, a splitter's grip takes the ring (SplitView's
    // .pb-split__grip:focus-visible): FocusWidth of the accent with RadiusM corners, 2px out from
    // the 5 by 24px grip, and the divider itself none.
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
            Border Ring() => splitter.GetVisualDescendants().OfType<Border>().Single(b => b.GetVisualParent() is Panel { Name: "Ring" });
            Ring().IsEffectivelyVisible.Should().BeFalse();

            splitter.Focus(NavigationMethod.Tab);
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            var ring = Ring();
            ring.IsEffectivelyVisible.Should().BeTrue();
            ring.Bounds.Size.Should().Be(new Size(width, height));
            ring.BorderThickness.Should().Be(new Thickness((double)Resource("FocusWidth")!));
            ring.CornerRadius.Should().Be((CornerRadius)Resource("RadiusM")!);
            window.TryFindResource("IndigoBrush", window.ActualThemeVariant, out var accent).Should().BeTrue();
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

    // The track of a segmented switch keeps 2px round its shown options, even when the last one is
    // hidden, as Plan is beside Text.
    [AvaloniaFact]
    public void The_track_closes_round_the_shown_segments()
    {
        var text = new TabStripItem { Content = "Text" };
        var plan = new TabStripItem { Content = "Plan", IsVisible = false };
        var strip = new SegmentedSwitch { Items = { text, plan } };
        var window = Show(new Panel { Children = { strip } });
        try
        {
            Settle();
            strip.Bounds.Width.Should().BeApproximately(text.Bounds.Width + 4, 0.01, "Plan is hidden, so Text is first and last");

            plan.IsVisible = true;
            Settle();
            strip.Bounds.Width.Should().BeApproximately(text.Bounds.Width + 2 + plan.Bounds.Width + 4, 0.01);

            plan.IsVisible = false;
            Settle();
            strip.Bounds.Width.Should().BeApproximately(text.Bounds.Width + 4, 0.01);
        }
        finally
        {
            window.Close();
        }
    }

    // Focused from the keyboard, a segment's ring stands FocusOffset out from it, as a button's does.
    [AvaloniaFact]
    public void A_focused_segment_shows_the_ring()
    {
        var option = new TabStripItem { Content = "Grid" };
        var window = Show(new Panel { Children = { new SegmentedSwitch { Items = { option } } } });
        try
        {
            option.Focus(NavigationMethod.Tab);
            Settle();
            var adorner = AdornerLayer.GetAdornerLayer(option)!.Children.Should().ContainSingle(a => AdornerLayer.GetAdornedElement(a) == option).Subject;
            var ring = adorner.GetSelfAndVisualDescendants().OfType<Border>().Should().ContainSingle().Subject;
            ring.BorderThickness.Should().Be(new Thickness((double)Resource("FocusWidth")!));
            ((ISolidColorBrush)ring.BorderBrush!).Color.Should().Be((Color)Resource("Indigo")!);
            double reach = (double)Resource("FocusOffset")! + (double)Resource("FocusWidth")!;
            ring.TranslatePoint(default, option).Should().Be(new Point(-reach, -reach));
        }
        finally
        {
            window.Close();
        }
    }

    private static Window Show(Control content, ThemeVariant? theme = null)
    {
        var window = new Window { RequestedThemeVariant = theme ?? ThemeVariant.Light, Content = content };
        window.Show();
        return window;
    }

    private static void Settle()
    {
        for (int i = 0; i < 5; i++)
        {
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        }
    }

    private static Color Pixel(WriteableBitmap frame, double x, double y)
    {
        using var buffer = frame.Lock();
        buffer.Format.BitsPerPixel.Should().Be(32);
        int value = Marshal.ReadInt32(buffer.Address, ((int)y * buffer.RowBytes) + ((int)x * 4));
        var (low, high) = ((byte)value, (byte)(value >> 16));
        return buffer.Format == PixelFormat.Bgra8888
            ? Color.FromRgb(high, (byte)(value >> 8), low)
            : Color.FromRgb(low, (byte)(value >> 8), high);
    }

    private static object? Resource(string key)
    {
        Application.Current!.TryGetResource(key, Application.Current.ActualThemeVariant, out var value).Should().BeTrue();
        return value;
    }
}
