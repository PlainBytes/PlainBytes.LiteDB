using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Animation;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace PlainBytes.LiteDB.Studio.Tests.Shell.Gallery;

/// <summary>
/// Checks a shown <see cref="ControlGallery"/> against the PlainBytes style rules, in its visual
/// tree (overlay popups included) and in its rendered frame, and lists every place that breaks one.
/// Each family is audited over its own subjects only, so it passes once its own rules are met.
/// </summary>
public sealed class StyleAudit
{
    /// <summary>Fluent's accent colours: the app leaves them to Fluent and the platform.</summary>
    public static readonly string[] AccentKeys =
    [
        "SystemAccentColor",
        "SystemAccentColorLight1",
        "SystemAccentColorLight2",
        "SystemAccentColorLight3",
        "SystemAccentColorDark1",
        "SystemAccentColorDark2",
        "SystemAccentColorDark3",
    ];

    /// <summary>The Studio's accent brushes, all from the system accent colour.</summary>
    public static readonly string[] AccentBrushes = ["AccentBrush", "OnAccentBrush", "AccentHoverBrush", "AccentSelectedBrush"];

    // The lists whose selection the gallery shows.
    private static readonly (string Name, Func<Control, bool> Is)[] ListKinds =
    [
        ("selected ListBox item", c => c is ListBoxItem and not ComboBoxItem && !IsCompletionItem(c)),
        ("selected ComboBox item", c => c is ComboBoxItem),
        ("selected TreeView item", c => c is TreeViewItem),
        ("selected DataGrid row", c => c is DataGridRow),
        ("selected completion item", IsCompletionItem),
    ];

    // The states of items the Lists gallery shows besides the selected ones.
    private static readonly string[] ListStates =
        ["hovered item", "hovered selected item", "hovered ComboBox item", "menu bar item", "hovered menu bar item", "open menu bar item", "hovered menu item", "selected tab",
            "hovered column header", "focused selected item", "disabled menu item", "sorted column header"];

    private readonly ControlGallery _gallery;
    private readonly Window _window;
    private readonly List<string> _violations = [];
    private readonly HashSet<string> _seen = [];
    private readonly HashSet<string> _shown = [];
    private GalleryStage _stage = new("none");
    private readonly Dictionary<string, IBrush> _brushes = [];

    /// <summary>Starts an audit of a gallery shown in a window.</summary>
    public StyleAudit(ControlGallery gallery, Window window)
    {
        _gallery = gallery;
        _window = window;
        // Before any stage opens a popup that the probe's window could close by taking focus.
        foreach (var key in AccentBrushes)
        {
            ThemeBrush(key);
        }
    }

    /// <summary>
    /// The generic rules over a whole tree, hidden visuals included: no corner radius, no
    /// rounded rectangle, no ellipse and no shadow anywhere. For screens where every family is
    /// restyled, such as the main window.
    /// </summary>
    public static IReadOnlyList<string> AuditGeneric(Visual root) =>
        GenericViolations(root.GetSelfAndVisualDescendants()).Distinct().ToList();

    /// <summary>Checks the window in one of the gallery's stages, with that stage's popups open.</summary>
    public void Check(GalleryStage stage)
    {
        _stage = stage;
        foreach (var violation in GenericViolations(_gallery.GenericScope(stage)))
        {
            Note(violation);
        }

        switch (_gallery.Family)
        {
            case GalleryFamily.Accent:
                CheckAccent();
                break;
            case GalleryFamily.Buttons:
                CheckButtons();
                break;
            case GalleryFamily.Choices:
                CheckChoices();
                break;
            case GalleryFamily.Lists:
                CheckLists();
                break;
            case GalleryFamily.Popups:
                CheckPopups();
                break;
            case GalleryFamily.ScrollBars:
                CheckScrollBars();
                break;
            case GalleryFamily.Splitters:
                CheckSplitters();
                break;
            case null:
                CheckButtons();
                CheckChoices();
                CheckLists();
                CheckPopups();
                CheckScrollBars();
                CheckSplitters();
                CheckNoIndigo(_window, nested: true);
                break;
        }
    }

    /// <summary>
    /// The violations every stage found, each once, with the path of the visual that breaks the
    /// rule, and the things the gallery should have shown but no stage did.
    /// </summary>
    public IReadOnlyList<string> Finish()
    {
        var expected = _gallery.Family switch
        {
            GalleryFamily.Lists => ListKinds.Select(kind => kind.Name).Concat(ListStates),
            GalleryFamily.Popups or null => _gallery.Popups.Select(popup => popup.Name),
            _ => [],
        };
        foreach (var name in expected.Where(name => !_shown.Contains(name)))
        {
            Note($"gallery: {name} never shown");
        }

        return _violations;
    }

    // No rounding, no ellipses and no shadows, hidden visuals included, so a part that shows
    // only on hover or press can't escape.
    private static IEnumerable<string> GenericViolations(IEnumerable<Visual> visuals)
    {
        foreach (var visual in visuals)
        {
            var (radius, shadow) = visual switch
            {
                Border border => (border.CornerRadius, border.BoxShadow),
                ContentPresenter presenter => (presenter.CornerRadius, presenter.BoxShadow),
                TemplatedControl control => (control.CornerRadius, default(BoxShadows)),
                _ => (default(CornerRadius), default(BoxShadows)),
            };
            if (IsRounded(radius))
            {
                yield return $"{PathOf(visual)}: CornerRadius {radius}";
            }

            if (shadow.Count > 0)
            {
                yield return $"{PathOf(visual)}: BoxShadow {shadow}";
            }

            if (visual is Rectangle rectangle && (rectangle.RadiusX > 0 || rectangle.RadiusY > 0))
            {
                yield return $"{PathOf(visual)}: Rectangle radius {rectangle.RadiusX},{rectangle.RadiusY}";
            }

            if (visual is Ellipse)
            {
                yield return $"{PathOf(visual)}: an Ellipse";
            }
        }
    }

    // The app sets none of Fluent's accent keys, so they resolve to Fluent's or the platform's
    // values; the Studio's accent brushes are the system accent's shades; and nothing the gallery
    // shows draws in the Indigo token, which is the logo's and the SQL syntax's alone.
    private void CheckAccent()
    {
        var variant = _window.ActualThemeVariant;
        var fluent = Application.Current!.Styles.OfType<Avalonia.Themes.Fluent.FluentTheme>().Single();
        Color Fluent(string key) =>
            fluent.TryGetResource(key, variant, out var value) && value is Color color
                ? color
                : throw new InvalidOperationException($"Fluent has no colour {key}.");

        foreach (var key in AccentKeys)
        {
            if (!_window.TryFindResource(key, variant, out var value) || value is not Color color)
            {
                Note($"resource {key}: not a Color");
            }
            else if (color != Fluent(key))
            {
                Note($"resource {key}: {color}, not Fluent's {Fluent(key)}: the app overrides it");
            }
        }

        bool dark = variant == ThemeVariant.Dark;
        var expected = new (string Key, Color Color, double Opacity)[]
        {
            ("AccentBrush", Fluent(dark ? "SystemAccentColorLight2" : "SystemAccentColorDark1"), 1),
            ("OnAccentBrush", dark ? Colors.Black : Colors.White, 1),
            ("AccentHoverBrush", Fluent("SystemAccentColor"), dark ? 0.10 : 0.06),
            ("AccentSelectedBrush", Fluent("SystemAccentColor"), dark ? 0.24 : 0.14),
        };
        foreach (var (key, color, opacity) in expected)
        {
            if (ThemeBrush(key) is not ISolidColorBrush brush || brush.Color != color || Math.Abs(brush.Opacity - opacity) > 0.001)
            {
                Note($"resource {key}: {Describe(ThemeBrush(key))}, not {color} at {opacity:0.##}");
            }
        }

        // Accent shows its controls for context rather than as subjects, so the whole window.
        CheckNoIndigo(_window, nested: true);
    }

    // Buttons: 40px, padding 18,0, Archivo 600 14px; secondary sunken with a strong edge and
    // accent text on hover, primary accent and ink on hover, checked toggles accent in every
    // state, disabled ones sunken with muted text whatever their kind. Segments take
    // the size and type, an accent edge on hover and an accent fill when checked; inputs the size.
    private void CheckButtons()
    {
        var sunken = ThemeColor("SurfaceSunken");
        var strong = ThemeColor("LineStrong");
        var accent = BrushColor("AccentBrush");
        var onAccent = BrushColor("OnAccentBrush");
        var ink = ThemeColor("Ink");
        var inkMuted = ThemeColor("InkMuted");
        var surface = ThemeColor("Surface");

        // ToggleButton, RadioButton and CheckBox are Buttons too. An unchecked ToggleButton is a
        // secondary button; check boxes are choices. Icon buttons and the editor search panel's
        // toggles are exempt from size and type, but not from the generic checks.
        foreach (var button in Placed<Button>().Where(c => c is not CheckBox && !IsChoiceRadio(c) && !IsExemptButton(c)))
        {
            CheckHeight(button);
            CheckType(button);
            CheckNoIndigo(button);
            if (button is RadioButton segment)
            {
                CheckSegment(segment, accent, onAccent);
                continue;
            }

            var chrome = Chrome(button);
            if (chrome is null)
            {
                Report(button, $"{StateLabel}no visual draws its fill");
                continue;
            }

            if (button.Padding != new Thickness(18, 0))
            {
                Report(button, $"padding {button.Padding}, not 18,0,18,0");
            }

            bool primary = button.Classes.Contains("primary");
            bool isChecked = button is ToggleButton { IsChecked: true };
            switch (_stage.State)
            {
                // Disabled, primary or not and in every state: the secondary fill and edge, with
                // muted text, and no grey Fluent fill.
                case var _ when !button.IsEffectivelyEnabled:
                    ExpectFill(chrome, sunken, "SurfaceSunken");
                    ExpectEdge(chrome, button, strong, "LineStrong");
                    ExpectText(button, inkMuted, "InkMuted");
                    break;

                // A checked toggle keeps its look under the pointer.
                case var _ when isChecked:
                case GalleryState.Rest when primary:
                    ExpectFill(chrome, accent, "AccentBrush");
                    ExpectText(button, onAccent, "OnAccentBrush");
                    break;
                case GalleryState.Rest:
                    ExpectFill(chrome, sunken, "SurfaceSunken");
                    ExpectEdge(chrome, button, strong, "LineStrong");
                    break;
                // Pressed looks the same as hover.
                case GalleryState.Hover or GalleryState.Pressed when primary:
                    ExpectFill(chrome, ink, "Ink");
                    ExpectText(button, surface, "Surface");
                    break;
                case GalleryState.Hover or GalleryState.Pressed:
                    ExpectFill(chrome, sunken, "SurfaceSunken");
                    ExpectText(button, accent, "AccentBrush");
                    break;
            }
        }

        foreach (var input in Placed<Control>().Where(c => c is TextBox or ComboBox or AutoCompleteBox))
        {
            // A one-line input is as tall as a button; a multi-line editor, such as a JSON box,
            // as tall as its dialog gives it.
            if (input is not TextBox { AcceptsReturn: true })
            {
                CheckHeight(input);
            }

            // An enabled input stands on the surface in every state, with no grey Fluent fill, and
            // shows a 1px line-strong edge at rest. A box inside another input is its part.
            if (!input.IsEffectivelyEnabled || input.FindAncestorOfType<AutoCompleteBox>() is not null || input.FindAncestorOfType<ComboBox>() is not null)
            {
                continue;
            }

            var chrome = Chrome(input);
            if (chrome is null)
            {
                Report(input, $"{StateLabel}no visual draws its fill");
                continue;
            }

            ExpectFill(chrome, surface, "Surface");

            // Focused, the 1px edge is the accent, the shade the focus ring around it takes.
            // A drop-down draws it on a highlight border over its fill, the same size.
            if (input.IsKeyboardFocusWithin)
            {
                bool edged = Visible(input).Any(v => EdgeOf(v) is { Brush: var brush, Thickness: var thickness }
                    && thickness == new Thickness(1) && IsColor(brush, accent)
                    && Math.Abs(v.Bounds.Width - chrome.Bounds.Width) < 0.5 && Math.Abs(v.Bounds.Height - chrome.Bounds.Height) < 0.5);
                if (!edged)
                {
                    Report(chrome, $"{StateLabel}focused, but no 1px AccentBrush edge");
                }
            }
            else if (_stage.State == GalleryState.Rest)
            {
                ExpectEdge(chrome, input, strong, "LineStrong");
            }

            // Text is ink in every state, placeholders muted ink at full strength.
            foreach (var text in Visible(input).OfType<TextBlock>())
            {
                bool placeholder = text.Name is "PART_Placeholder" or "PlaceholderTextBlock" or "PART_Watermark";
                var want = placeholder ? inkMuted : ink;
                if (!IsColor(text.Foreground, want) || OpacityOf(text, input) < 0.99)
                {
                    Report(text, $"{StateLabel}{(placeholder ? "placeholder" : "text")} {Describe(text.Foreground)} at {OpacityOf(text, input):0.##}, not {(placeholder ? "InkMuted" : "Ink")}");
                }
            }

            // Selected text: the accent selection tint with ink text, as in the SQL editor.
            if (input is TextBox box && (!SameBrush(box.SelectionBrush, ThemeBrush("AccentSelectedBrush")) || !IsColor(box.SelectionForegroundBrush, ink)))
            {
                Report(box, $"selection {Describe(box.SelectionBrush)} with {Describe(box.SelectionForegroundBrush)} text, not AccentSelectedBrush with Ink");
            }
        }

        // A disabled drop-down's text is muted, as disabled items' and buttons' is.
        foreach (var combo in Placed<ComboBox>().Where(c => !c.IsEffectivelyEnabled))
        {
            ExpectText(combo, inkMuted, "InkMuted");
        }
    }

    // A segment: checked fills with the accent and accent-paired text in every state; unchecked
    // shows an accent edge under the pointer.
    private void CheckSegment(RadioButton segment, Color accent, Color onAccent)
    {
        var chrome = Chrome(segment);
        if (segment.IsChecked == true)
        {
            if (chrome is null)
            {
                Report(segment, $"{StateLabel}no visual draws its fill");
            }
            else
            {
                ExpectFill(chrome, accent, "AccentBrush");
            }

            ExpectText(segment, onAccent, "OnAccentBrush");
        }
        else if (_stage.State != GalleryState.Rest)
        {
            var edged = Visible(segment).FirstOrDefault(v => EdgeOf(v).Width > 0) ?? segment;
            ExpectEdge(edged, segment, accent, "AccentBrush");
        }
    }

    private void ExpectText(TemplatedControl control, Color color, string name)
    {
        if (!IsColor(TextColorOf(control), color))
        {
            Report(control, $"{StateLabel}text {Describe(TextColorOf(control))}, not {name}");
        }
    }

    // Square boxes. Checked: an accent box with an on-accent glyph, or a 10px accent square mark.
    // Indeterminate: an accent box with an on-accent bar. Unchecked: no accent. On hover the box
    // edge is the accent. Disabled ones are muted in every state.
    private void CheckChoices()
    {
        var accent = BrushColor("AccentBrush");
        var onAccent = BrushColor("OnAccentBrush");
        foreach (var choice in Placed<ToggleButton>().Where(c => c is CheckBox || IsChoiceRadio(c)))
        {
            CheckNoIndigo(choice);

            var marks = Visible(choice).Where(v => v != choice && !IsInContent(v, choice)).ToList();
            var box = marks.Where(v => IsSquare(v.Bounds) && v.Bounds.Width is >= 12 and <= 24 && Draws(v))
                .OrderByDescending(v => v.Bounds.Width)
                .FirstOrDefault();
            if (box is null)
            {
                Report(choice, $"{StateLabel}no square box between 12 and 24px");
                continue;
            }

            if (box is Ellipse || IsRounded(RadiusOf(box)))
            {
                Report(box, "the box is not square");
            }

            if (!choice.IsEffectivelyEnabled)
            {
                CheckDisabledChoice(choice, box, marks);
                continue;
            }

            // Pressed looks the same as hover.
            if (_stage.State is GalleryState.Hover or GalleryState.Pressed)
            {
                if (!SameBounds(box, choice).Any(v => IsColor(EdgeOf(v).Brush, accent) && EdgeOf(v).Width > 0))
                {
                    Report(box, $"{StateLabel}edge {Describe(EdgeOf(box).Brush)}, not AccentBrush");
                }
            }

            if (_stage.State != GalleryState.Rest)
            {
                continue;
            }

            if (choice is CheckBox && choice.IsChecked is null)
            {
                if (!IsColor(FillOf(box), accent))
                {
                    Report(box, $"indeterminate fill {Describe(FillOf(box))}, not AccentBrush");
                }

                if (!marks.Any(v => v is Shape && IsColor(FillOf(v), onAccent) && v.Bounds.Width > v.Bounds.Height))
                {
                    Report(choice, "no OnAccentBrush indeterminate bar");
                }

                continue;
            }

            if (choice.IsChecked != true)
            {
                foreach (var mark in marks.Where(v => HasColor(FillOf(v), accent)))
                {
                    Report(mark, choice is CheckBox ? "unchecked, but filled with the accent" : "unchecked, but shows an accent mark");
                }

                continue;
            }

            if (choice is CheckBox)
            {
                if (!IsColor(FillOf(box), accent))
                {
                    Report(box, $"checked fill {Describe(FillOf(box))}, not AccentBrush");
                }

                bool glyph = marks.Any(v => v switch
                {
                    Shape shape => IsColor(shape.Fill, onAccent) || IsColor(shape.Stroke, onAccent),
                    PathIcon icon => IsColor(icon.Foreground, onAccent),
                    TextBlock text => IsColor(text.Foreground, onAccent),
                    _ => false,
                });
                if (!glyph)
                {
                    Report(choice, "no OnAccentBrush check glyph");
                }
            }
            else
            {
                var mark = marks.FirstOrDefault(v => v is Border or Rectangle
                    && Math.Abs(v.Bounds.Width - 10) < 0.5 && Math.Abs(v.Bounds.Height - 10) < 0.5
                    && IsColor(FillOf(v), accent) && !IsRounded(RadiusOf(v)));
                if (mark is null)
                {
                    Report(choice, "no filled 10px AccentBrush square mark");
                }
            }
        }
    }

    // A disabled choice, in every state: a sunken box with a line edge, or a line-strong box with
    // a surface glyph when checked; a line-strong radio mark; muted label text; and no accent.
    private void CheckDisabledChoice(ToggleButton choice, Visual box, List<Visual> marks)
    {
        var accent = BrushColor("AccentBrush");
        var strong = ThemeColor("LineStrong");
        bool filledCheck = choice is CheckBox && choice.IsChecked != false;
        ExpectFill(box, filledCheck ? strong : ThemeColor("SurfaceSunken"), filledCheck ? "disabled: LineStrong" : "disabled: SurfaceSunken");
        ExpectEdge(box, choice, filledCheck ? strong : ThemeColor("Line"), filledCheck ? "disabled: LineStrong" : "disabled: Line");
        ExpectText(choice, ThemeColor("InkMuted"), "disabled: InkMuted");
        foreach (var mark in marks.Where(v => HasColor(FillOf(v), accent) || HasColor(EdgeOf(v).Brush, accent)))
        {
            Report(mark, $"{StateLabel}disabled, but shows the accent");
        }

        if (choice is CheckBox && choice.IsChecked is null)
        {
            if (!marks.Any(v => v is Shape && IsColor(FillOf(v), ThemeColor("Surface")) && v.Bounds.Width > v.Bounds.Height))
            {
                Report(choice, $"{StateLabel}disabled: no Surface indeterminate bar");
            }

            return;
        }

        if (choice.IsChecked != true)
        {
            return;
        }

        if (choice is CheckBox)
        {
            var surface = ThemeColor("Surface");
            if (!marks.Any(v => v is Shape shape && (IsColor(shape.Fill, surface) || IsColor(shape.Stroke, surface))))
            {
                Report(choice, $"{StateLabel}disabled: no Surface check glyph");
            }
        }
        else if (!marks.Any(v => v is Border or Rectangle && Math.Abs(v.Bounds.Width - 10) < 0.5 && IsColor(FillOf(v), strong)))
        {
            Report(choice, $"{StateLabel}disabled: no 10px LineStrong mark");
        }
    }

    // Selected items fill with the accent selection tint in every state; other items show
    // nothing, or the accent hover tint while hovered or pressed. Menu bar and menu items use the
    // hover tint or nothing, open or not. The selected tab has ink text, an accent pipe and no
    // fill. Lists stand on the surface.
    private void CheckLists()
    {
        var subjects = _gallery.Subjects(_stage).ToList();
        var selected = ThemeBrush("AccentSelectedBrush");
        var hover = ThemeBrush("AccentHoverBrush");
        var ink = ThemeColor("Ink");
        var items = subjects.SelectMany(Visible).OfType<Control>()
            .Where(c => c is ListBoxItem and not TabStripItem or TreeViewItem or DataGridRow or MenuItem).Distinct().ToList();
        foreach (var item in items)
        {
            bool hovered = item.Classes.Contains(":pointerover") || item.Classes.Contains(":pressed");
            bool isSelected = item switch
            {
                MenuItem => false,
                ListBoxItem listItem => listItem.IsSelected,
                TreeViewItem treeItem => treeItem.IsSelected,
                DataGridRow row => row.IsSelected,
                _ => false,
            };
            foreach (var (name, isKind) in ListKinds.Where(kind => isSelected && kind.Is(item)))
            {
                _shown.Add(name);
            }

            // Selected while its list has focus: the focus is on the item, in it, or on its list.
            if (isSelected && (item.IsKeyboardFocusWithin || item.GetVisualAncestors().OfType<Avalonia.Input.InputElement>().Any(a => a.IsFocused)))
            {
                _shown.Add("focused selected item");
            }

            if (item is MenuItem menuItem)
            {
                _shown.Add(menuItem.Parent is Menu ? (menuItem.IsSubMenuOpen ? "open menu bar item" : hovered ? "hovered menu bar item" : "menu bar item")
                    : !menuItem.IsEffectivelyEnabled ? "disabled menu item" : hovered ? "hovered menu item" : "menu item");

                // Menu text is ink, or muted when disabled.
                var text = menuItem.IsEffectivelyEnabled ? ink : ThemeColor("InkMuted");
                if (!IsColor(TextColorOf(menuItem), text))
                {
                    Report(item, $"{StateLabel}menu text {Describe(TextColorOf(menuItem))}, not {(menuItem.IsEffectivelyEnabled ? "Ink" : "InkMuted")}");
                }

                // An open menu bar item shows the hover tint.
                if (menuItem is { Parent: Menu, IsSubMenuOpen: true } && !SelectionFills(item).Any(v => SameEffectiveColor(v, item, hover)))
                {
                    Report(item, $"{StateLabel}open, but no AccentHoverBrush fill");
                }
            }
            else if (hovered)
            {
                _shown.Add(item is ComboBoxItem ? "hovered ComboBox item" : isSelected ? "hovered selected item" : "hovered item");
            }

            // Items keep ink text in every state, so it doesn't shift on hover or selection. Menu
            // items keep Fluent's.
            if (item is TemplatedControl textual and not MenuItem && (isSelected || item is not DataGridRow))
            {
                if (!IsColor(ItemTextColor(textual), ink))
                {
                    Report(item, $"{StateLabel}{(isSelected ? "selected " : string.Empty)}text {Describe(ItemTextColor(textual))}, not Ink");
                }

                CheckItemText(item);
            }

            var fills = SelectionFills(item);
            if (isSelected)
            {
                if (fills.Count == 0)
                {
                    Report(item, $"{StateLabel}no selection fill");
                }

                foreach (var fill in fills.Where(v => !SameEffectiveColor(v, item, selected)))
                {
                    Report(fill, $"{StateLabel}selection fill {DescribeEffective(fill, item)}, not AccentSelectedBrush {Describe(selected)}");
                }
            }
            else
            {
                bool hoverAllowed = hovered || item is MenuItem;
                foreach (var fill in fills.Where(v => !(hoverAllowed && SameEffectiveColor(v, item, hover))))
                {
                    Report(fill, $"{StateLabel}fill {DescribeEffective(fill, item)}, not {(hoverAllowed ? $"Transparent or AccentHoverBrush {Describe(hover)}" : "Transparent")}");
                }
            }
        }

        CheckTabs(subjects);
        CheckColumnHeaders(subjects, hover);

        var surface = ThemeColor("Surface");
        foreach (var list in subjects.SelectMany(Visible).OfType<TemplatedControl>().Where(c => c is ListBox or TreeView or DataGrid).Distinct())
        {
            var background = IsTransparent(list.Background) ? NearestDrawnFill(list) : list.Background;
            if (!IsColor(background, surface))
            {
                Report(list, $"Background {Describe(list.Background)} on {Describe(background)}, not Surface");
            }
        }
    }

    // Column headers stand on the surface: no tint at rest, the accent hover tint or nothing
    // while hovered or pressed, and separators in Line or none.
    private void CheckColumnHeaders(IEnumerable<Control> subjects, IBrush hover)
    {
        var surface = ThemeColor("Surface");
        var line = ThemeColor("Line");
        foreach (var header in subjects.SelectMany(Visible).OfType<DataGridColumnHeader>().Distinct())
        {
            bool hovered = header.Classes.Contains(":pointerover") || header.Classes.Contains(":pressed");
            if (Visible(header).Any(v => v is StyledElement { Name: "SortIcon" }))
            {
                _shown.Add("sorted column header");
            }

            if (hovered)
            {
                _shown.Add("hovered column header");
            }

            // Glyphs, such as a sorted column's arrow, are not fills: only the header's panels and
            // its separator rules are.
            foreach (var visual in Visible(header).Where(v => v is Border or Panel or ContentPresenter or Rectangle && !IsTransparent(FillOf(v))))
            {
                if (Math.Min(visual.Bounds.Width, visual.Bounds.Height) <= 1.01)
                {
                    if (!IsColor(FillOf(visual), line))
                    {
                        Report(visual, $"{StateLabel}separator {Describe(FillOf(visual))}, not Line");
                    }
                }
                else if (!IsColor(FillOf(visual), surface) && !(hovered && SameEffectiveColor(visual, header, hover)))
                {
                    Report(visual, $"{StateLabel}header fill {DescribeEffective(visual, header)}, not {(hovered ? "Surface, Transparent or AccentHoverBrush" : "Surface or Transparent")}");
                }
            }
        }
    }

    // The selected tab: ink text, an accent pipe at most 4px thick, and no other fill.
    private void CheckTabs(IEnumerable<Control> subjects)
    {
        var ink = ThemeColor("Ink");
        var accent = BrushColor("AccentBrush");
        foreach (var tab in subjects.SelectMany(Visible).OfType<TabStripItem>().Where(t => t.IsSelected).Distinct())
        {
            _shown.Add("selected tab");
            if (!IsColor(TextColorOf(tab), ink))
            {
                Report(tab, $"{StateLabel}text {Describe(TextColorOf(tab))}, not Ink");
            }

            var fills = Visible(tab).Where(v => v != tab && !IsTransparent(FillOf(v))).ToList();
            bool IsPipe(Visual v) => IsColor(FillOf(v), accent) && Math.Min(v.Bounds.Width, v.Bounds.Height) <= 4;
            if (!fills.Any(IsPipe))
            {
                Report(tab, $"{StateLabel}no AccentBrush pipe");
            }

            foreach (var fill in fills.Where(v => !IsPipe(v)))
            {
                Report(fill, $"{StateLabel}fill {Describe(FillOf(fill))}, not none");
            }
        }

        // A tab that isn't selected draws nothing behind its text: no fill and no pipe.
        var unselected = subjects.SelectMany(Visible).OfType<TabStripItem>().Where(t => !t.IsSelected).Distinct().ToList();
        if (!_gallery.IsScreen && unselected.Count == 0 && subjects.SelectMany(Visible).OfType<TabStrip>().Any())
        {
            Note("TabStrip: no unselected tab shown");
        }

        foreach (var tab in unselected)
        {
            foreach (var fill in Visible(tab).Where(v => v != tab && !IsTransparent(FillOf(v))))
            {
                Report(fill, $"{StateLabel}unselected tab fill {Describe(FillOf(fill))}, not none");
            }
        }
    }

    // The fills an item draws behind itself: not its nested items', not hairline rules between
    // rows, and not glyphs such as a tree's chevron Path.
    private static List<Visual> SelectionFills(Control item) =>
        Visible(item)
            .Where(v => v is Border or ContentPresenter or Panel or Rectangle && !IsInNestedContainer(v, item)
                && !IsTransparent(FillOf(v)) && Math.Min(v.Bounds.Width, v.Bounds.Height) > 1.01)
            .ToList();

    // Every glyph and icon in a popup, such as a chevron or a toggle's icon, stands out from what
    // it is drawn on by at least 3:1.
    private void CheckGlyphContrast(string name, Control root)
    {
        foreach (var glyph in Visible(root).Where(v => v is Avalonia.Controls.Shapes.Path or PathIcon))
        {
            if (GlyphColor(glyph) is not { } ink)
            {
                continue;
            }

            var backdrop = Backdrop(glyph);
            var drawn = Blend(ink.Color, ink.Alpha * OpacityOf(glyph), backdrop);
            var contrast = Contrast(drawn, backdrop);
            if (contrast < 3)
            {
                Report(glyph, $"{StateLabel}{name}: glyph {ink.Color} on {backdrop}, contrast {contrast:0.0}:1, under 3:1");
            }
        }
    }

    // A glyph's colour: a shape's fill, or its stroke when it has no fill; an icon's foreground.
    private static (Color Color, double Alpha)? GlyphColor(Visual glyph)
    {
        var brush = glyph switch
        {
            Shape shape => IsTransparent(shape.Fill) ? shape.Stroke : shape.Fill,
            PathIcon icon => icon.Foreground,
            _ => null,
        };
        return brush is ISolidColorBrush solid && !IsTransparent(solid)
            ? (Color.FromRgb(solid.Color.R, solid.Color.G, solid.Color.B), solid.Color.A / 255.0 * solid.Opacity)
            : null;
    }

    // The colour behind a visual: its ancestors' fills, translucent ones over the first opaque one
    // or the window's background.
    private static Color Backdrop(Visual visual)
    {
        var layers = new List<(Color Color, double Alpha)>();
        var ground = Colors.White;
        foreach (var ancestor in visual.GetVisualAncestors())
        {
            var brush = ancestor is TopLevel top ? top.Background : FillOf(ancestor);
            if (brush is not ISolidColorBrush solid || IsTransparent(solid))
            {
                if (ancestor is TopLevel)
                {
                    break;
                }

                continue;
            }

            var color = Color.FromRgb(solid.Color.R, solid.Color.G, solid.Color.B);
            var alpha = solid.Color.A / 255.0 * solid.Opacity * ancestor.Opacity;
            if (alpha >= 0.999 || ancestor is TopLevel)
            {
                ground = color;
                break;
            }

            layers.Add((color, alpha));
        }

        return Enumerable.Reverse(layers).Aggregate(ground, (under, layer) => Blend(layer.Color, layer.Alpha, under));
    }

    private static Color Blend(Color over, double alpha, Color under)
    {
        byte Mix(byte o, byte u) => (byte)Math.Round((o * alpha) + (u * (1 - alpha)));
        return Color.FromRgb(Mix(over.R, under.R), Mix(over.G, under.G), Mix(over.B, under.B));
    }

    // The WCAG contrast ratio of two opaque colours.
    private static double Contrast(Color a, Color b)
    {
        static double Channel(byte c)
        {
            var v = c / 255.0;
            return v <= 0.03928 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
        }

        static double Luminance(Color c) => (0.2126 * Channel(c.R)) + (0.7152 * Channel(c.G)) + (0.0722 * Channel(c.B));
        var (light, dark) = (Math.Max(Luminance(a), Luminance(b)), Math.Min(Luminance(a), Luminance(b)));
        return (light + 0.05) / (dark + 0.05);
    }

    // Every popup stands on the surface with a 1px line edge, and asks for no shadow.
    private void CheckPopups()
    {
        var surface = ThemeColor("Surface");
        var line = ThemeColor("Line");
        foreach (var popup in _stage.Popups)
        {
            var root = popup.Root();
            if (root is null || TopLevel.GetTopLevel(root) != _window || !root.IsEffectivelyVisible)
            {
                Note($"{popup.Name}: not open in stage {_stage.Name}");
                continue;
            }

            _shown.Add(popup.Name);

            var chrome = Chrome(root);
            if (chrome is null)
            {
                Report(root, $"{popup.Name}: no visual draws its fill");
            }
            else
            {
                ExpectFill(chrome, surface, $"{popup.Name}: Surface");
                ExpectEdge(chrome, root, line, $"{popup.Name}: Line");
            }

            // A tooltip's text is ink on the surface.
            if (root is ToolTip tip)
            {
                ExpectText(tip, ThemeColor("Ink"), $"{popup.Name}: Ink");
            }

            CheckGlyphContrast(popup.Name, root);

            // The search panel's expander toggle shows the hover tint under the pointer or pressed.
            if (_stage.State != GalleryState.Rest
                && root.GetVisualDescendants().OfType<ToggleButton>().FirstOrDefault(t => t.Name == "Expander") is { IsEffectivelyVisible: true } expander
                && !Visible(expander).Any(v => SameEffectiveColor(v, expander, ThemeBrush("AccentHoverBrush"))))
            {
                Report(expander, $"{StateLabel}{popup.Name}: no AccentHoverBrush fill");
            }

            if (root.GetLogicalAncestors().OfType<Popup>().FirstOrDefault() is { WindowManagerAddShadowHint: true })
            {
                Report(root, $"{popup.Name}: the popup asks for a shadow");
            }
        }
    }

    // Each scroller shows its bars, always: 8px, no arrows, a transparent track, page areas
    // included, and a square line-strong thumb.
    private void CheckScrollBars()
    {
        var strong = ThemeColor("LineStrong");
        var surface = ThemeColor("Surface");
        foreach (var scroller in _gallery.Scrollers)
        {
            var bars = scroller.Scroller.GetVisualDescendants().OfType<ScrollBar>()
                .Where(bar => bar.FindAncestorOfType<ScrollBar>() is null && Owns(scroller.Scroller, bar))
                .ToList();
            foreach (var orientation in scroller.Bars)
            {
                if (!bars.Any(bar => bar.Orientation == orientation && bar.IsEffectivelyVisible))
                {
                    Report(scroller.Scroller, $"no visible {orientation.ToString().ToLowerInvariant()} scroll bar");
                }
            }

            foreach (var bar in bars.Where(bar => bar.IsEffectivelyVisible))
            {
                CheckScrollBar(bar, strong, surface);
            }

            // The content stops at the bars rather than running under them.
            var visibleBars = bars.Where(bar => bar.IsEffectivelyVisible).ToList();
            foreach (var content in scroller.Scroller.GetVisualDescendants()
                .Where(v => v is ScrollContentPresenter or DataGridRowsPresenter && v.IsEffectivelyVisible && v.FindAncestorOfType<ScrollBar>() is null
                    && Owns(scroller.Scroller, v)))
            {
                var area = BoundsIn(content, scroller.Scroller);
                foreach (var bar in visibleBars.Where(bar => area.Intersects(BoundsIn(bar, scroller.Scroller))))
                {
                    Report(content, $"{StateLabel}content runs under the {bar.Orientation.ToString().ToLowerInvariant()} scroll bar");
                }
            }

            if (scroller.Scroller is DataGrid grid)
            {
                CheckColumnsLineUp(grid);
            }

            // The corner where both bars meet stands on the surface or shows nothing.
            foreach (var corner in Visible(scroller.Scroller).Where(v => v is StyledElement { Name: "PART_ScrollBarsSeparator" or "PART_BottomRightCorner" }))
            {
                if (!IsTransparent(FillOf(corner)) && !IsColor(FillOf(corner), surface))
                {
                    Report(corner, $"{StateLabel}corner fill {Describe(FillOf(corner))}, not Surface or transparent");
                }
            }
        }
    }

    // Each column's header stands over its cells: the same left edge and width, within half a
    // pixel, in every row on show.
    private void CheckColumnsLineUp(DataGrid grid)
    {
        var headers = grid.GetVisualDescendants().OfType<DataGridColumnHeader>()
            .Where(h => h.IsEffectivelyVisible && h.TemplatedParent is null && h.Name != "PART_TopLeftCornerHeader")
            .ToList();
        var rows = grid.GetVisualDescendants().OfType<DataGridRow>().Where(r => r.IsEffectivelyVisible).ToList();
        foreach (var column in grid.Columns.Where(c => c.IsVisible))
        {
            if (headers.FirstOrDefault(h => Equals(h.Content, column.Header)) is not { } header)
            {
                Report(grid, $"{StateLabel}no header for column {column.Header}");
                continue;
            }

            var top = BoundsIn(header, grid);
            foreach (var row in rows)
            {
                if (column.GetCellContent(row)?.FindAncestorOfType<DataGridCell>() is not { IsEffectivelyVisible: true } cell)
                {
                    continue;
                }

                var under = BoundsIn(cell, grid);
                if (Math.Abs(under.X - top.X) > 0.5 || Math.Abs(under.Width - top.Width) > 0.5)
                {
                    Report(cell, $"{StateLabel}column {column.Header}: header at {top.X:0.#} {top.Width:0.#} wide, cells at {under.X:0.#} {under.Width:0.#} wide");
                    break;
                }
            }
        }
    }

    // A scroll bar or content area belongs to the scroller whose template it is in: the scroller
    // itself, or the scroll viewer its template holds, not a scroller nested in its content.
    private static bool Owns(Control scroller, Visual part)
    {
        var owner = part.GetVisualAncestors().FirstOrDefault(a => a is ScrollViewer or DataGrid);
        return owner == scroller || (owner is StyledElement { TemplatedParent: var parent } && parent == scroller);
    }

    private static Rect BoundsIn(Visual visual, Visual root) =>
        visual.TranslatePoint(default, root) is { } origin ? new Rect(origin, visual.Bounds.Size) : default;

    // A bar 8px across in every state, never hiding, with no arrows, hidden ones included; a
    // square thumb in LineStrong, the accent under the pointer or dragged; a track that draws
    // nothing or the surface; and no transitions.
    private void CheckScrollBar(ScrollBar bar, Color strong, Color surface)
    {
        double width = bar.Orientation == Orientation.Vertical ? bar.Bounds.Width : bar.Bounds.Height;
        if (Math.Abs(width - 8) > 0.01)
        {
            Report(bar, $"{StateLabel}{width}px across, not 8");
        }

        if (bar.AllowAutoHide)
        {
            Report(bar, "hides itself");
        }

        // The line buttons are arrows; the track's page buttons are the click-to-page areas.
        var arrows = bar.GetVisualDescendants().OfType<RepeatButton>()
            .Where(b => b.Name is "PART_LineUpButton" or "PART_LineDownButton" || b.FindAncestorOfType<Track>() is null)
            .ToList();
        foreach (var arrow in arrows)
        {
            Report(arrow, "an arrow");
        }

        foreach (var animated in bar.GetSelfAndVisualDescendants().OfType<Animatable>().Where(a => a.Transitions is { Count: > 0 }))
        {
            Report((Visual)animated, "has transitions");
        }

        var thumb = Visible(bar).OfType<Thumb>().FirstOrDefault();
        if (thumb is null)
        {
            Report(bar, "no visible thumb");
        }
        else
        {
            if (OpacityOf(thumb) < 0.999)
            {
                Report(thumb, $"opacity {OpacityOf(thumb):0.##}, not shown in full");
            }

            bool hot = _stage.State is GalleryState.Hover or GalleryState.Pressed;
            var expected = hot ? BrushColor("AccentBrush") : strong;
            if (Chrome(thumb) is not { } chrome || !IsColor(FillOf(chrome), expected))
            {
                Report(thumb, $"{StateLabel}fill {Describe(Chrome(thumb) is { } c ? FillOf(c) : null)}, not {(hot ? "AccentBrush" : "LineStrong")}");
            }

            // The thumb stands out from what it is drawn on by at least 1.5:1.
            if (Chrome(thumb) is { } drawn && FillOf(drawn) is ISolidColorBrush fill)
            {
                var contrast = Contrast(fill.Color, Backdrop(drawn));
                if (contrast < 1.5)
                {
                    Report(thumb, $"{StateLabel}thumb contrast {contrast:0.0}:1, under 1.5:1");
                }
            }

            double across = bar.Orientation == Orientation.Vertical ? thumb.Bounds.Width : thumb.Bounds.Height;
            if (Math.Abs(across - 8) > 0.01)
            {
                Report(thumb, $"{StateLabel}thumb {across}px across, not 8");
            }
        }

        var track = Visible(bar).Where(v => v is not Thumb && v.FindAncestorOfType<Thumb>() is null
            && !arrows.Any(a => a == v || v.GetVisualAncestors().Contains(a)));
        foreach (var part in track.Where(v => !IsTransparent(FillOf(v)) && !IsColor(FillOf(v), surface)))
        {
            Report(part, $"{StateLabel}track fill {Describe(FillOf(part))}, not transparent or Surface");
        }
    }

    // A 1px line rule along the splitter's whole length, in Line at rest and the accent under the
    // pointer and while dragged, centred on a transparent hit area 7px across that takes 1px of
    // the grid's layout, stands over the panes either side, and has no transitions.
    private void CheckSplitters()
    {
        bool hot = _stage.State != GalleryState.Rest;
        var expected = hot ? BrushColor("AccentBrush") : ThemeColor("Line");
        var name = hot ? "AccentBrush" : "Line";
        var splitters = Placed<GridSplitter>().ToList();
        foreach (var splitter in splitters)
        {
            bool columns = splitter.ResizeDirection == GridResizeDirection.Columns
                || (splitter.ResizeDirection == GridResizeDirection.Auto && splitter.Bounds.Width <= splitter.Bounds.Height);
            double Across(Visual v) => columns ? v.Bounds.Width : v.Bounds.Height;
            double Along(Visual v) => columns ? v.Bounds.Height : v.Bounds.Width;
            if (Math.Abs(Across(splitter) - 7) > 0.01)
            {
                Report(splitter, $"{StateLabel}hit area {Across(splitter)}px, not 7");
            }

            if (!IsTransparent(splitter.Background))
            {
                Report(splitter, $"hit area fill {Describe(splitter.Background)}, not transparent");
            }

            bool IsRule(Visual v) => IsColor(FillOf(v), expected) && Math.Abs(Across(v) - 1) < 0.01 && Math.Abs(Along(v) - Along(splitter)) < 0.5;
            var fills = Visible(splitter).Where(v => !IsTransparent(FillOf(v))).ToList();
            if (fills.FirstOrDefault(IsRule) is not { } rule)
            {
                Report(splitter, $"{StateLabel}no 1px {name} rule along its length");
            }
            else if (Math.Abs(BoundsIn(rule, splitter).Center.X - splitter.Bounds.Width / 2) > 0.01
                || Math.Abs(BoundsIn(rule, splitter).Center.Y - splitter.Bounds.Height / 2) > 0.01)
            {
                Report(rule, $"{StateLabel}the rule is off the hit area's centre");
            }

            foreach (var fill in fills.Where(v => !IsRule(v)))
            {
                Report(fill, $"{StateLabel}fill {Describe(FillOf(fill))} {Across(fill)}px across and {Along(fill)}px along, not a 1px {name} rule along the splitter");
            }

            foreach (var animated in splitter.GetSelfAndVisualDescendants().OfType<Animatable>().Where(a => a.Transitions is { Count: > 0 }))
            {
                Report((Visual)animated, "has transitions");
            }

            if (splitter.Parent is Grid grid)
            {
                double taken = columns
                    ? grid.ColumnDefinitions[Grid.GetColumn(splitter)].ActualWidth
                    : grid.RowDefinitions[Grid.GetRow(splitter)].ActualHeight;
                if (Math.Abs(taken - 1) > 0.01)
                {
                    Report(splitter, $"{StateLabel}takes {taken}px of the grid's layout, not 1");
                }

                // The outer pixels of the hit area find the splitter, not the pane under them.
                var origin = splitter.TranslatePoint(default, _window) ?? default;
                var outer = columns
                    ? new[] { origin + new Point(0.5, splitter.Bounds.Height / 2), origin + new Point(6.5, splitter.Bounds.Height / 2) }
                    : new[] { origin + new Point(splitter.Bounds.Width / 2, 0.5), origin + new Point(splitter.Bounds.Width / 2, 6.5) };
                foreach (var point in outer)
                {
                    var hit = _window.InputHitTest(point) as Visual;
                    if (hit is null || !hit.GetSelfAndVisualAncestors().Contains(splitter))
                    {
                        Report(splitter, $"{StateLabel}the hit area at {point} finds {hit?.GetType().Name ?? "nothing"}, not the splitter");
                    }
                }
            }
        }
    }

    private void CheckHeight(Control control)
    {
        if (Math.Abs(control.Bounds.Height - 40) > 0.5)
        {
            Report(control, $"{StateLabel}{control.Bounds.Height}px tall, not 40");
        }
    }

    private void CheckType(TemplatedControl control)
    {
        if (control.FontWeight != FontWeight.SemiBold)
        {
            Report(control, $"FontWeight {control.FontWeight}, not 600");
        }

        if (control.FontSize != 14)
        {
            Report(control, $"FontSize {control.FontSize}, not 14");
        }

        if (!FontManager.Current.TryGetGlyphTypeface(new Typeface(control.FontFamily), out var face) || face.FamilyName != "Archivo")
        {
            Report(control, $"FontFamily {control.FontFamily}, not Archivo");
        }
    }

    // No fill, edge or text of the control and its parts is the Indigo token: the Studio's
    // accents are the system accent's.
    // Nested items, such as a list's, are left to their own family unless nested is set.
    private void CheckNoIndigo(Visual control, bool nested = false)
    {
        var indigo = ThemeColor("Indigo");
        foreach (var visual in Visible(control).Where(v => nested || !IsInNestedContainer(v, control)))
        {
            var brushes = new[]
            {
                FillOf(visual),
                EdgeOf(visual).Brush,
                visual is Shape shape ? shape.Stroke : null,
                visual is TextBlock text ? text.Foreground : null,
            };
            foreach (var brush in brushes.Where(b => HasColor(b, indigo)))
            {
                Report(visual, $"{StateLabel}{Describe(brush)} is Indigo");
            }
        }
    }

    private void ExpectFill(Visual chrome, Color color, string name)
    {
        if (!IsColor(FillOf(chrome), color))
        {
            Report(chrome, $"{StateLabel}fill {Describe(FillOf(chrome))}, not {name}");
        }
    }

    // The edge may be drawn by the chrome, or by an ancestor or descendant of the same size, such
    // as an outer edge Border around an inner fill Border.
    private void ExpectEdge(Visual chrome, Visual root, Color color, string name)
    {
        if (!SameBounds(chrome, root).Any(v => EdgeOf(v) is { Brush: var brush, Thickness: var thickness }
            && thickness == new Thickness(1) && IsColor(brush, color)))
        {
            var (brush, thickness, _) = EdgeOf(chrome);
            Report(chrome, $"{StateLabel}edge {thickness} {Describe(brush)}, not 1px {name}");
        }
    }

    // The visual, and its ancestors up to the root and its descendants that have its size.
    private static IEnumerable<Visual> SameBounds(Visual visual, Visual root)
    {
        bool Same(Visual v) => Math.Abs(v.Bounds.Width - visual.Bounds.Width) < 0.5 && Math.Abs(v.Bounds.Height - visual.Bounds.Height) < 0.5;
        var ancestors = visual.GetVisualAncestors().TakeWhile(v => v != root.GetVisualParent()).Where(Same);
        var descendants = Visible(visual).Where(Same);
        return descendants.Concat(ancestors);
    }

    private static (IBrush? Brush, Thickness Thickness, double Width) EdgeOf(Visual visual) => visual switch
    {
        Border border => (border.BorderBrush, border.BorderThickness, Math.Max(border.BorderThickness.Left, border.BorderThickness.Top)),
        ContentPresenter presenter => (presenter.BorderBrush, presenter.BorderThickness, Math.Max(presenter.BorderThickness.Left, presenter.BorderThickness.Top)),
        Shape shape => (shape.Stroke, new Thickness(shape.StrokeThickness), shape.StrokeThickness),
        _ => (null, default, 0),
    };

    // The controls the gallery placed as subjects, not their templates' parts.
    private IEnumerable<T> Placed<T>() where T : Control =>
        _gallery.Subjects(_stage).SelectMany(Visible).OfType<T>().Where(c => c.TemplatedParent is null).Distinct();

    private Color ThemeColor(string key) =>
        _window.TryFindResource(key, _window.ActualThemeVariant, out var value) && value is Color color
            ? color
            : throw new InvalidOperationException($"The theme colour {key} is missing.");

    // The colour of an opaque theme brush, such as AccentBrush.
    private Color BrushColor(string key) => ((ISolidColorBrush)ThemeBrush(key)).Color;

    // Resolved on a probe in a window of its own with the same theme, as a control resolves it,
    // so its colour follows the theme and the audited tree stays as it is.
    private IBrush ThemeBrush(string key)
    {
        if (_brushes.TryGetValue(key, out var cached))
        {
            return cached;
        }

        var probe = new Border();
        probe[!Border.BackgroundProperty] = new DynamicResourceExtension(key);
        var window = new Window { Width = 10, Height = 10, RequestedThemeVariant = _window.ActualThemeVariant, Content = probe };
        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            return _brushes[key] = probe.Background is ISolidColorBrush brush
                ? new ImmutableSolidColorBrush(brush.Color, brush.Opacity)
                : throw new InvalidOperationException($"The brush {key} is missing.");
        }
        finally
        {
            window.Close();
        }
    }

    // "hover: " or "pressed: " before a finding of those states; nothing at rest, so a rest
    // finding seen again in a later stage is reported once.
    private string StateLabel => _stage.State == GalleryState.Rest ? string.Empty : $"{_stage.State.ToString().ToLowerInvariant()}: ";

    private void Report(Visual visual, string message) => Note($"{PathOf(visual)}: {message}");

    private void Note(string violation)
    {
        if (_seen.Add(violation))
        {
            _violations.Add(violation);
        }
    }

    /// <summary>The visual's ancestors that say where it is: named ones and controls with templates.</summary>
    public static string PathOf(Visual visual)
    {
        var parts = visual.GetSelfAndVisualAncestors()
            .TakeWhile(v => v is not TopLevel)
            .Where(v => v is not VisualLayerManager && v.TemplatedParent is not (TopLevel or OverlayPopupHost))
            .Where(v => v == visual || v is TemplatedControl || v is StyledElement { Name.Length: > 0 })
            .Select(v => v.GetType().Name + (v is StyledElement { Name: { Length: > 0 } name } ? "#" + name : string.Empty))
            .Reverse();
        return string.Join(" > ", parts);
    }

    /// <summary>The visual and its descendants that are drawn: effectively visible and not fully transparent.</summary>
    private static IEnumerable<Visual> Visible(Visual root) =>
        root.GetSelfAndVisualDescendants().Where(v => v.IsEffectivelyVisible && OpacityOf(v) > 0);

    private static double OpacityOf(Visual visual, Visual? within = null) =>
        visual.GetSelfAndVisualAncestors().TakeWhile(v => v is not TopLevel && v != within).Aggregate(1.0, (o, v) => o * v.Opacity);

    // The first visual, from the root down, that draws a fill: what the control looks like.
    private static Visual? Chrome(Visual root) =>
        Visible(root).FirstOrDefault(v => v is Border or ContentPresenter or Panel or Shape && !IsTransparent(FillOf(v)));

    // The fill the control stands on: the nearest ancestor that draws one, or the window's background.
    private static IBrush? NearestDrawnFill(Visual visual)
    {
        foreach (var ancestor in visual.GetVisualAncestors())
        {
            if (ancestor is TopLevel top)
            {
                return top.Background;
            }

            if (!IsTransparent(FillOf(ancestor)))
            {
                return FillOf(ancestor);
            }
        }

        return null;
    }

    private static IBrush? FillOf(Visual visual) => visual switch
    {
        Border border => border.Background,
        ContentPresenter presenter => presenter.Background,
        Panel panel => panel.Background,
        Shape shape => shape.Fill,
        _ => null,
    };

    private static CornerRadius RadiusOf(Visual visual) => visual switch
    {
        Border border => border.CornerRadius,
        ContentPresenter presenter => presenter.CornerRadius,
        TemplatedControl control => control.CornerRadius,
        Rectangle rectangle => new CornerRadius(Math.Max(rectangle.RadiusX, rectangle.RadiusY)),
        _ => default,
    };

    private static bool Draws(Visual visual) =>
        !IsTransparent(FillOf(visual)) || (!IsTransparent(EdgeOf(visual).Brush) && EdgeOf(visual).Width > 0);

    // The text colour a control shows: its first TextBlock's, or its own.
    private static IBrush? TextColorOf(TemplatedControl control) =>
        Visible(control).OfType<TextBlock>().FirstOrDefault()?.Foreground ?? control.Foreground;

    // Every text in an item's own content is ink, inherited or set; or, where one of the
    // Studio's text classes marks it, such as muted, label, error or mono, the muted ink, a
    // signal colour or the accent. Any other colour, such as a Fluent brush, is reported.
    private void CheckItemText(Control item)
    {
        var ink = ThemeColor("Ink");
        var classed = new[] { ThemeColor("InkMuted"), ThemeColor("SignalFail"), ThemeColor("SignalOk"), BrushColor("AccentBrush") };
        foreach (var text in Visible(item).OfType<TextBlock>().Where(t => !IsInNestedContainer(t, item)))
        {
            if (IsColor(text.Foreground, ink))
            {
                continue;
            }

            bool studioClass = text.Classes.Any(c => !c.StartsWith(':'));
            if (!(studioClass && classed.Any(color => IsColor(text.Foreground, color))))
            {
                Report(text, $"{StateLabel}text {Describe(text.Foreground)}{(studioClass ? string.Empty : " with no Studio text class")}, not Ink, or a Studio text class's colour");
            }
        }
    }

    // The text colour an item gives its content: its content or header presenter's, which the
    // content's text inherits unless the view marks it, such as a muted second line; or its own.
    private static IBrush? ItemTextColor(TemplatedControl item) =>
        Visible(item).OfType<ContentPresenter>()
            .FirstOrDefault(p => p.TemplatedParent == item && p.Name is "PART_ContentPresenter" or "PART_HeaderPresenter")?.Foreground
            ?? TextColorOf(item);

    private static bool IsInContent(Visual visual, TemplatedControl owner) =>
        visual.GetSelfAndVisualAncestors().TakeWhile(v => v != owner)
            .Any(v => v is ContentPresenter { Name: "ContentPresenter" or "PART_ContentPresenter" } presenter && presenter.Content is not null);

    private static bool IsInNestedContainer(Visual visual, Visual container) =>
        visual != container && visual.GetSelfAndVisualAncestors().TakeWhile(v => v != container).Any(v => v is TreeViewItem or ListBoxItem or DataGridRow or MenuItem);

    // Icon buttons, and the toggles of the editor's search panel, found by their place in it.
    private static bool IsExemptButton(Control button) =>
        button.Classes.Contains("icon") || button.FindAncestorOfType<AvaloniaEdit.Search.SearchPanel>() is not null;

    // A radio button drawn as a choice, with a box and a mark, rather than as a segment.
    private static bool IsChoiceRadio(Control control) => control is RadioButton && !control.Classes.Contains("segment");

    private static bool IsCompletionItem(Control control) =>
        control is ListBoxItem && control.FindAncestorOfType<AvaloniaEdit.CodeCompletion.CompletionList>() is not null;

    private static bool IsSquare(Rect bounds) => bounds.Width > 0 && Math.Abs(bounds.Width - bounds.Height) < 0.5;

    private static bool IsRounded(CornerRadius radius) =>
        radius.TopLeft > 0 || radius.TopRight > 0 || radius.BottomRight > 0 || radius.BottomLeft > 0;

    private static bool IsTransparent(IBrush? brush) =>
        brush is null || brush.Opacity == 0 || brush is ISolidColorBrush { Color.A: 0 };

    private static bool SameBrush(IBrush? brush, IBrush expected) =>
        brush is ISolidColorBrush a && expected is ISolidColorBrush b && a.Color == b.Color && Math.Abs(a.Opacity - b.Opacity) < 0.001;

    private static bool IsColor(IBrush? brush, Color color) =>
        brush is ISolidColorBrush solid && solid.Color == color && solid.Opacity >= 0.999;

    // The colour shows at all, at any opacity.
    private static bool HasColor(IBrush? brush, Color color) =>
        brush is ISolidColorBrush solid && !IsTransparent(brush)
            && solid.Color.R == color.R && solid.Color.G == color.G && solid.Color.B == color.B;

    // The fill's colour as the container shows it: brush alpha and opacity, times the opacity of
    // the fill's visual and its ancestors inside the container.
    private static (Color Rgb, double Alpha) EffectiveColor(Visual fill, Visual container)
    {
        var solid = (ISolidColorBrush)FillOf(fill)!;
        return (Color.FromRgb(solid.Color.R, solid.Color.G, solid.Color.B), solid.Color.A / 255.0 * solid.Opacity * OpacityOf(fill, container));
    }

    private static bool SameEffectiveColor(Visual fill, Visual container, IBrush expected)
    {
        if (FillOf(fill) is not ISolidColorBrush || expected is not ISolidColorBrush want)
        {
            return false;
        }

        var (rgb, alpha) = EffectiveColor(fill, container);
        return rgb == Color.FromRgb(want.Color.R, want.Color.G, want.Color.B)
            && Math.Abs(alpha - want.Color.A / 255.0 * want.Opacity) < 0.01;
    }

    private static string DescribeEffective(Visual fill, Visual container)
    {
        if (FillOf(fill) is not ISolidColorBrush)
        {
            return Describe(FillOf(fill));
        }

        var (rgb, alpha) = EffectiveColor(fill, container);
        return $"{rgb} at {alpha:0.##}";
    }

    private static string Describe(IBrush? brush) => brush switch
    {
        null => "none",
        ISolidColorBrush solid when solid.Opacity < 0.999 => $"{solid.Color} at {solid.Opacity:0.##}",
        ISolidColorBrush solid => solid.Color.ToString(),
        _ => brush.GetType().Name,
    };
}
