using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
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
/// Checks a shown <see cref="ControlGallery"/> against the PlainBytes.Ui app rules, in its visual
/// tree (overlay popups included) and in its rendered frame, and lists every place that breaks one,
/// in the <see cref="RuleGroup"/> of the rule. Expected values come from the token resources.
/// Each family is audited over its own subjects only, so it passes once its own rules are met.
/// </summary>
public sealed class StyleAudit
{
    /// <summary>Fluent's accent colours, which PlainBytesTheme sets to Indigo and the brand ramp around it.</summary>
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

    /// <summary>The Studio's accent brushes, all from the tokens of PlainBytesTheme.</summary>
    public static readonly string[] AccentBrushes = ["IndigoBrush", "OnIndigoBrush", "IndigoTintBrush", "ButtonPrimaryHoverBrush", "SurfaceHoverBrush", "SurfaceSelectedBrush"];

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
            "hovered tab", "hovered selected tab", "pressed tab", "pressed selected tab",
            "hovered column header", "focused selected item", "disabled menu item", "sorted column header"];

    private readonly ControlGallery _gallery;
    private readonly Window _window;
    private readonly List<StyleViolation> _violations = [];
    private readonly HashSet<string> _seen = [];
    private readonly HashSet<string> _shown = [];
    private GalleryStage _stage = new("none");
    private readonly Dictionary<string, IBrush> _brushes = [];

    // The group the findings being made belong to.
    private RuleGroup _group = RuleGroup.Holds;

    /// <summary>Starts an audit of a gallery shown in a window.</summary>
    public StyleAudit(ControlGallery gallery, Window window)
    {
        _gallery = gallery;
        _window = window;
        // Before any stage opens a popup that the probe's window could close by taking focus.
        foreach (var key in AccentBrushes.Append("FieldSelectionBrush"))
        {
            ThemeBrush(key);
        }
    }

    /// <summary>Checks the window in one of the gallery's stages, with that stage's popups open.</summary>
    public void Check(GalleryStage stage)
    {
        _stage = stage;
        CheckGeneric(_gallery.GenericScope(stage));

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
                CheckMessages();
                CheckWaits();
                CheckEmptyStates();
                CheckDialog();
                CheckChoices();
                CheckLists();
                CheckPopups();
                CheckScrollBars();
                CheckSplitters();
                _group = RuleGroup.Holds;
                CheckAccentIsIndigo(_window, nested: true);
                break;
        }
    }

    /// <summary>
    /// The violations every stage found, each once, with the path of the visual that breaks the
    /// rule, and the things the gallery should have shown but no stage did.
    /// </summary>
    public IReadOnlyList<StyleViolation> Finish()
    {
        _group = RuleGroup.Holds;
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

    // Corners on the radius scale and at most a quarter of the shorter side, so never a pill or a
    // circle; no ellipses; and no shadow but ShadowOverlay, on the outermost surface of something
    // that floats. Hidden visuals are included, so a part that shows only on hover or press can't
    // escape.
    private void CheckGeneric(IEnumerable<Visual> visuals)
    {
        var scale = RadiusKeys.Select(Radius).ToArray();
        var overlay = Token<BoxShadows>("ShadowOverlay");
        foreach (var visual in visuals)
        {
            _group = GroupOf(visual);
            var radius = RadiusOf(visual);
            double[] corners = [radius.TopLeft, radius.TopRight, radius.BottomRight, radius.BottomLeft];
            if (corners.Any(corner => !scale.Any(step => Math.Abs(step - corner) < 0.01)))
            {
                Report(visual, $"CornerRadius {radius}, off the radius scale");
            }

            // The SplitView grip is 5px across with RadiusXs corners (split-view.css,
            // .pb-split__grip), over a quarter of its width by design: CheckSplitters judges it.
            double shorter = Math.Min(visual.Bounds.Width, visual.Bounds.Height);
            if (shorter > 0 && corners.Max() > (shorter / 4) + 0.01 && !IsSplitViewGrip(visual))
            {
                Report(visual, $"CornerRadius {radius} on a {shorter:0.#}px side: over a quarter of it");
            }

            if (visual is Ellipse)
            {
                Report(visual, "an Ellipse");
            }

            // Edges that meet the window or another pane stay square: the sidebar, the pane
            // bodies and their headers, grid cells, and a window in the OS frame, as the main
            // window and the JSON editor. A dialog has no frame: CheckDialog judges its panel.
            // These held before the restyle, so they are Holds. Status marks and tags aren't used
            // in the Studio, so they have no role check.
            if (PaneRole(visual) is { } pane && radius != default)
            {
                _group = RuleGroup.Holds;
                Report(visual, $"{pane}: CornerRadius {radius}, not Radius0");
            }

            var shadow = visual switch
            {
                Border border => border.BoxShadow,
                ContentPresenter presenter => presenter.BoxShadow,
                _ => default,
            };
            if (shadow.Count > 0)
            {
                _group = RuleGroup.Overlays;
                if (!IsFloatingSurface(visual) && !IsDialogPanel(visual))
                {
                    Report(visual, $"BoxShadow {shadow} on a surface that doesn't float");
                }
                else if (shadow.ToString() != overlay.ToString())
                {
                    Report(visual, $"BoxShadow {shadow}, not ShadowOverlay {overlay}");
                }
            }
        }
    }

    // The square role of a visual whose edges meet the window or another pane, or null.
    private static string? PaneRole(Visual visual) => visual switch
    {
        Studio.Shell.Sidebar.SidebarView => "sidebar",
        TreeView { Name: "Tree" } when visual.FindAncestorOfType<Studio.Shell.Sidebar.SidebarView>() is not null => "sidebar tree",
        Studio.Shell.DocumentHostView => "document pane",
        ContentControl when visual.GetVisualParent() is Panel { Name: "Pages" } => "pane body",
        HeaderedContentControl header when header.Classes.Contains("pane-header") => "pane header",
        _ when FillsFramedWindow(visual) => "framed window",
        DataGridCell => "grid cell",
        _ => null,
    };

    // Whether a visual draws and is as large as its window, which has the OS frame round it.
    private static bool FillsFramedWindow(Visual visual) =>
        Draws(visual)
        && visual.GetSelfAndVisualAncestors().OfType<Window>().FirstOrDefault() is { } window
        && !window.Classes.Contains("dialog")
        && BoundsIn(visual, window) is var box
        && box.Left < 0.5 && box.Top < 0.5 && box.Right > window.Bounds.Width - 0.5 && box.Bottom > window.Bounds.Height - 0.5;

    // The grip of a SplitView divider: 5 by 24px with RadiusXs corners, in a splitter.
    private bool IsSplitViewGrip(Visual visual) =>
        visual.FindAncestorOfType<GridSplitter>() is not null
        && Math.Min(visual.Bounds.Width, visual.Bounds.Height) is > 4.99 and < 5.01
        && Math.Max(visual.Bounds.Width, visual.Bounds.Height) is > 23.99 and < 24.01
        && RadiusOf(visual) == new CornerRadius(Radius("RadiusXs"));

    // Popups, menus, tooltips, the editor's search panel and splitters are step 13's; the rest
    // of the controls step 12's.
    private static RuleGroup GroupOf(Visual visual) =>
        visual.GetSelfAndVisualAncestors().Any(v => v is OverlayPopupHost or PopupRoot or ToolTip or GridSplitter or AvaloniaEdit.Search.SearchPanel)
            ? RuleGroup.Overlays
            : RuleGroup.Controls;

    // The host of something that floats over the window: a popup's, or the editor's search panel.
    private static Visual? FloatingHost(Visual visual) =>
        visual.GetSelfAndVisualAncestors().FirstOrDefault(v => v is OverlayPopupHost or PopupRoot or AvaloniaEdit.Search.SearchPanel);

    // The outermost visual that draws in a floating host: no visual between it and the host draws.
    private static bool IsFloatingSurface(Visual visual) =>
        FloatingHost(visual) is { } host
        && visual.GetVisualAncestors().TakeWhile(v => v != host).All(v => !Draws(v));

    // The panel that PlainBytesTheme draws in a window with the dialog class.
    private static bool IsDialogPanel(Visual visual) =>
        visual is Border { TemplatedParent: HeaderedContentControl { TemplatedParent: Window window } } && window.Classes.Contains("dialog");

    // Fluent's accent keys resolve to Indigo and brand shades, none of them Fluent's or the
    // platform's own; the Studio's accent brushes are their tokens at full strength; and every
    // accent the gallery shows is Indigo.
    private void CheckAccent()
    {
        _group = RuleGroup.Holds;
        foreach (var key in AccentKeys)
        {
            if (!_window.TryFindResource(key, _window.ActualThemeVariant, out var value) || value is not Color color)
            {
                Note($"resource {key}: not a Color");
            }
            else if (key == "SystemAccentColor" ? color != ThemeColor("Indigo") : !BrandColors().Contains(color))
            {
                Note($"resource {key}: {color}, not {(key == "SystemAccentColor" ? "Indigo" : "a brand shade")}");
            }
        }

        foreach (var key in AccentBrushes)
        {
            var color = ThemeColor(key[..^"Brush".Length]);
            if (!IsColor(ThemeBrush(key), color))
            {
                Note($"resource {key}: {Describe(ThemeBrush(key))}, not its token {color}");
            }
        }

        // Accent shows its controls for context rather than as subjects, so the whole window.
        CheckAccentIsIndigo(_window, nested: true);
        var indigo = ThemeColor("Indigo");
        if (!Visible(_window).SelectMany(BrushesOf).Any(b => IsColor(b, indigo)))
        {
            Note("nothing draws in Indigo");
        }
    }

    // The brand ramp around Indigo, Brand10 to Brand160.
    private HashSet<Color> BrandColors() => Enumerable.Range(1, 16).Select(step => ThemeColor($"Brand{step * 10}")).ToHashSet();

    // The brushes a visual draws in: its fill, edge, stroke and text.
    private static IEnumerable<IBrush?> BrushesOf(Visual visual) =>
    [
        FillOf(visual),
        EdgeOf(visual).Brush,
        visual is Shape shape ? shape.Stroke : null,
        visual is TextBlock text ? text.Foreground : null,
    ];

    // Every accent the control and its parts draw in is one of the Studio's accent brushes, at
    // full strength: no other shade of the ramp, which only Fluent's own styles would use, and
    // never Fluent's blue, the platform's accent.
    // Nested items, such as a list's, are left to their own family unless nested is set.
    private void CheckAccentIsIndigo(Visual control, bool nested = false)
    {
        var allowed = AccentBrushes.Select(BrushColor).ToHashSet();
        var blue = AccentKeys.Select(FluentColor).ToHashSet();
        var ramp = AccentKeys.Select(ThemeColor).ToHashSet();
        foreach (var visual in Visible(control).Where(v => nested || !IsInNestedContainer(v, control)))
        {
            foreach (var brush in BrushesOf(visual).OfType<ISolidColorBrush>())
            {
                if (blue.Any(color => HasColor(brush, color)))
                {
                    Report(visual, $"{StateLabel}{Describe(brush)} is Fluent's accent, not Indigo");
                }
                else if (ramp.Any(color => HasColor(brush, color)) && !allowed.Any(color => IsColor(brush, color)))
                {
                    Report(visual, $"{StateLabel}{Describe(brush)} is an accent shade, not one of the Studio's accent brushes");
                }
            }
        }
    }

    // App buttons (AppButton): ControlM tall, Space3 side padding, app-label type, RadiusM
    // corners. Secondary: sunken with a strong edge, SurfaceHover under the pointer. Primary: the
    // accent, a step towards ink under the pointer. Danger: a secondary button with a signal-fail
    // label, and a signal-fail edge instead of a new fill under the pointer; every button in a
    // view that deletes or drops something is one. Danger-fill: signal-fail with a surface label;
    // every button in a dialog that deletes or drops something is one, and none is in a view.
    // Disabled: sunken with a Line edge and muted
    // text, whatever the kind. Icon buttons (IconButton): square, RadiusM, no fill and muted ink
    // at rest, SurfaceHover and ink under the pointer, the accent on its tint when a toggle is
    // checked, line-strong when disabled. A toggle is always an icon button, as PlainBytesTheme
    // leaves the others to Fluent. Segmented switches (PaneHeader's pb-seg): see CheckSegments.
    // Inputs (Field): ControlM tall, RadiusS, app-body type, the surface with a strong edge, a
    // muted-ink edge under the pointer, an accent edge when focused, and a signal-fail edge in all
    // of these with an error.
    private void CheckButtons()
    {
        var sunken = ThemeColor("SurfaceSunken");
        var strong = ThemeColor("LineStrong");
        var accent = BrushColor("IndigoBrush");
        var onAccent = BrushColor("OnIndigoBrush");
        var ink = ThemeColor("Ink");
        var inkMuted = ThemeColor("InkMuted");
        var surface = ThemeColor("Surface");
        var surfaceHover = ThemeColor("SurfaceHover");
        var fail = ThemeColor("SignalFail");
        double space3 = Token<double>("Space3");

        // ToggleButton, RadioButton and CheckBox are Buttons too. Check boxes and radio
        // buttons are choices. The editor search panel's toggles are exempt from size and type, but
        // not from the generic checks. A tab's close button has a look of its own (CheckTabClose).
        foreach (var button in Placed<Button>().Where(c => c is not CheckBox and not RadioButton && !IsSearchPanelButton(c) && !IsTabClose(c)))
        {
            _group = RuleGroup.Holds;
            CheckAccentIsIndigo(button);

            _group = RuleGroup.Controls;
            bool icon = button.Classes.Contains("icon");
            if (button is ToggleButton && !icon)
            {
                Report(button, "a toggle without the icon class, which PlainBytesTheme leaves to Fluent");
                continue;
            }

            CheckHeight(button, square: icon, height: button.Classes.Contains("s") ? "ControlS" : null);
            ExpectCorners(button, "RadiusM", icon ? "icon button" : "button");
            if (icon)
            {
                CheckIconButton(button);
                continue;
            }

            CheckType(button, "TypeAppLabel");
            if (button.Padding != new Thickness(space3, 0))
            {
                Report(button, $"padding {button.Padding}, not Space3,0");
            }

            var chrome = Chrome(button);
            if (chrome is null)
            {
                Report(button, $"{StateLabel}no visual draws its fill");
                continue;
            }

            bool primary = button.Classes.Contains("primary");
            bool danger = button.Classes.Contains("danger");
            bool dangerFill = button.Classes.Contains("danger-fill");
            bool confirms = button.GetVisualAncestors().OfType<Window>().Any(w => w.Classes.Contains("dialog"));
            if (!(confirms ? dangerFill : danger) && button.Content is string label && (label.StartsWith("Delete", StringComparison.Ordinal) || label.StartsWith("Drop", StringComparison.Ordinal)))
            {
                Report(button, $"\"{label}\" is not a {(confirms ? "danger-fill" : "danger")} button");
            }

            if (dangerFill && !confirms)
            {
                Report(button, "a danger-fill button outside a dialog");
            }

            switch (_stage.State)
            {
                // Disabled, primary or not and in every state: sunken with a Line edge and muted
                // text, and no grey Fluent fill.
                case var _ when !button.IsEffectivelyEnabled:
                    ExpectFill(chrome, sunken, "SurfaceSunken");
                    ExpectEdge(chrome, button, ThemeColor("Line"), "Line");
                    ExpectText(button, inkMuted, "InkMuted");
                    break;

                case GalleryState.Rest when primary:
                    _group = RuleGroup.Holds;
                    ExpectFill(chrome, accent, "IndigoBrush");
                    ExpectText(button, onAccent, "OnIndigoBrush");
                    break;
                case GalleryState.Rest when dangerFill:
                    ExpectFill(chrome, fail, "SignalFail");
                    ExpectText(button, surface, "Surface");
                    break;
                case GalleryState.Rest:
                    ExpectFill(chrome, sunken, "SurfaceSunken");
                    ExpectEdge(chrome, button, strong, "LineStrong");
                    ExpectText(button, danger ? fail : ink, danger ? "SignalFail" : "Ink");
                    break;

                // Pressed looks the same as hover.
                case GalleryState.Hover or GalleryState.Pressed when primary:
                    ExpectPrimaryHover(chrome);
                    ExpectText(button, onAccent, "OnIndigoBrush");
                    break;
                case GalleryState.Hover or GalleryState.Pressed when dangerFill:
                    ExpectFill(chrome, ((ISolidColorBrush)ThemeBrush("AppButtonDangerFillHoverBrush")).Color, "AppButtonDangerFillHover");
                    ExpectText(button, surface, "Surface");
                    break;
                case GalleryState.Hover or GalleryState.Pressed when danger:
                    ExpectFill(chrome, sunken, "SurfaceSunken");
                    ExpectEdge(chrome, button, fail, "SignalFail");
                    ExpectText(button, fail, "SignalFail");
                    break;
                case GalleryState.Hover or GalleryState.Pressed:
                    ExpectFill(chrome, surfaceHover, "SurfaceHover");
                    ExpectEdge(chrome, button, strong, "LineStrong");
                    ExpectText(button, ink, "Ink");
                    break;
            }
        }

        CheckSegments(Placed<TabStrip>().Where(IsSegmented));

        foreach (var input in Placed<Control>().Where(c => c is TextBox or ComboBox or AutoCompleteBox))
        {
            // A box inside another input is its part.
            bool part = input.FindAncestorOfType<AutoCompleteBox>() is not null || input.FindAncestorOfType<ComboBox>() is not null;

            // A one-line input is as tall as a button; a multi-line editor, such as a JSON box,
            // as tall as its dialog gives it.
            _group = RuleGroup.Controls;
            if (!part && input is not TextBox { AcceptsReturn: true })
            {
                CheckHeight(input);
            }

            if (!part && input is TemplatedControl field)
            {
                ExpectCorners(field, "RadiusS", "input");
                bool mono = field.FontFamily.ToString().Contains("Mono", StringComparison.Ordinal);
                double size = Token<double>(mono ? "TypeAppMonoSize" : "TypeAppBodySize");
                if (Math.Abs(field.FontSize - size) > 0.01)
                {
                    Report(field, $"FontSize {field.FontSize}, not {(mono ? "TypeAppMonoSize" : "TypeAppBodySize")} {size}");
                }
            }

            // An enabled input stands on the surface in every state, with no grey Fluent fill, and
            // shows a 1px line-strong edge at rest.
            _group = RuleGroup.Holds;
            if (!input.IsEffectivelyEnabled || part)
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
            if (input.Classes.Contains(":error"))
            {
                ExpectEdge(chrome, input, fail, "SignalFail");
            }
            else if (input.IsKeyboardFocusWithin)
            {
                bool edged = Visible(input).Any(v => EdgeOf(v) is { Brush: var brush, Thickness: var thickness }
                    && thickness == new Thickness(1) && IsColor(brush, accent)
                    && Math.Abs(v.Bounds.Width - chrome.Bounds.Width) < 0.5 && Math.Abs(v.Bounds.Height - chrome.Bounds.Height) < 0.5);
                if (!edged)
                {
                    Report(chrome, $"{StateLabel}focused, but no 1px IndigoBrush edge");
                }
            }
            else if (_stage.State == GalleryState.Rest)
            {
                ExpectEdge(chrome, input, strong, "LineStrong");
            }
            else if (_stage.State == GalleryState.Hover)
            {
                _group = RuleGroup.Controls;
                ExpectEdge(chrome, input, inkMuted, "InkMuted");
                _group = RuleGroup.Holds;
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

            // Selected text: FieldSelection with ink text, as in the SQL editor. A box that sets
            // no colour for it keeps that of its text.
            if (input is TextBox box && (!SameBrush(box.SelectionBrush, ThemeBrush("FieldSelectionBrush")) || !IsColor(box.SelectionForegroundBrush ?? box.Foreground, ink)))
            {
                Report(box, $"selection {Describe(box.SelectionBrush)} with {Describe(box.SelectionForegroundBrush ?? box.Foreground)} text, not FieldSelectionBrush with Ink");
            }
        }

        // A disabled drop-down's text is muted, as disabled items' and buttons' is.
        _group = RuleGroup.Holds;
        foreach (var combo in Placed<ComboBox>().Where(c => !c.IsEffectivelyEnabled))
        {
            ExpectText(combo, inkMuted, "InkMuted");
        }
    }

    // An icon button: muted ink on no fill at rest, ink on SurfaceHover under the pointer or
    // pressed; a checked toggle, the accent on IndigoTint in every state; disabled, line-strong
    // on no fill.
    private void CheckIconButton(Button button)
    {
        var fills = Visible(button).Where(v => v is Border or ContentPresenter or Panel && !IsTransparent(FillOf(v))).ToList();
        if (!button.IsEffectivelyEnabled)
        {
            foreach (var fill in fills)
            {
                Report(fill, $"{StateLabel}disabled: fill {Describe(FillOf(fill))}, not none");
            }

            ExpectText(button, ThemeColor("LineStrong"), "disabled: LineStrong");
            return;
        }

        if (button is ToggleButton { IsChecked: true })
        {
            var tint = ThemeBrush("IndigoTintBrush");
            if (!fills.Any(v => SameEffectiveColor(v, button, tint)))
            {
                Report(button, $"{StateLabel}checked toggle: no IndigoTintBrush fill");
            }

            ExpectText(button, BrushColor("IndigoBrush"), "checked toggle: IndigoBrush");
            return;
        }

        if (_stage.State == GalleryState.Rest)
        {
            foreach (var fill in fills)
            {
                Report(fill, $"fill {Describe(FillOf(fill))}, not none");
            }

            ExpectText(button, ThemeColor("InkMuted"), "InkMuted");
        }
        else
        {
            if (!fills.Any(v => IsColor(FillOf(v), ThemeColor("SurfaceHover"))))
            {
                Report(button, $"{StateLabel}no SurfaceHover fill");
            }

            ExpectText(button, ThemeColor("Ink"), "Ink");
        }
    }

    // The primary button under the pointer takes ButtonPrimaryHover.
    private void ExpectPrimaryHover(Visual chrome) =>
        ExpectFill(chrome, ThemeColor("ButtonPrimaryHover"), "ButtonPrimaryHover");

    // A colour of Fluent's own theme for the window's variant, as the platform leaves it.
    private Color FluentColor(string key)
    {
        var fluent = Application.Current!.Styles.OfType<Avalonia.Themes.Fluent.FluentTheme>().Single();
        return fluent.TryGetResource(key, _window.ActualThemeVariant, out var value) && value is Color color
            ? color
            : throw new InvalidOperationException($"Fluent has no colour {key}.");
    }

    // A segmented switch (PaneHeader's pb-seg): a SurfaceSunken track with a 1px LineStrong edge
    // and RadiusM corners, and its shown options 2px in from the track's edge and 2px apart. Each
    // option: ControlS tall, RadiusS, 12px labels in the label weight; selected, SurfaceRaised with
    // a 1px LineStrong edge and ink text; the others, nothing drawn, and muted text at rest, ink
    // under the pointer or pressed. Disabled: line-strong text, selected or not.
    private void CheckSegments(IEnumerable<TabStrip> strips)
    {
        _group = RuleGroup.Controls;
        var strong = ThemeColor("LineStrong");
        foreach (var strip in strips.Where(s => s.IsEffectivelyVisible))
        {
            if (Chrome(strip) is not Border track || BoundsIn(track, strip) != new Rect(strip.Bounds.Size))
            {
                Report(strip, $"{StateLabel}no track drawn behind the options");
                continue;
            }

            ExpectFill(track, ThemeColor("SurfaceSunken"), "track: SurfaceSunken");
            ExpectEdge(track, strip, strong, "track: LineStrong");
            ExpectCorners(strip, "RadiusM", "track");

            var shown = strip.GetRealizedContainers().OfType<TabStripItem>().Where(o => o.IsEffectivelyVisible).ToList();
            if (shown.Count == 0)
            {
                Report(strip, "no options shown");
            }

            double at = 0;
            foreach (var option in shown)
            {
                var bounds = BoundsIn(option, strip);
                if (Math.Abs(bounds.X - at - 2) > 0.01 || Math.Abs(bounds.Y - 2) > 0.01 || Math.Abs(strip.Bounds.Height - bounds.Bottom - 2) > 0.01
                    || (option == shown[^1] && Math.Abs(strip.Bounds.Width - bounds.Right - 2) > 0.01))
                {
                    Report(option, $"option at {bounds} in {strip.Bounds.Size}, not 2px from the track's edge and 2px from its neighbours");
                }

                at = bounds.Right;
                CheckHeight(option, height: "ControlS");
                CheckType(option, size: "TypeAppCaptionSize", weight: "TypeAppLabelWeight");
                ExpectCorners(option, "RadiusS", "option");

                if (option.IsSelected)
                {
                    if (Chrome(option) is { } raised)
                    {
                        ExpectFill(raised, ThemeColor("SurfaceRaised"), "SurfaceRaised");
                        ExpectEdge(raised, option, strong, "LineStrong");
                    }
                    else
                    {
                        Report(option, $"{StateLabel}selected, but no fill");
                    }
                }

                foreach (var drawn in Visible(option).Where(Draws))
                {
                    if (!option.IsSelected)
                    {
                        Report(drawn, $"{StateLabel}unselected, but draws {Describe(FillOf(drawn))} with an edge of {Describe(EdgeOf(drawn).Brush)}, not nothing");
                    }
                    else if (RadiusOf(drawn) != option.CornerRadius)
                    {
                        Report(drawn, $"{StateLabel}option: CornerRadius {RadiusOf(drawn)}, not RadiusS");
                    }
                }

                var text = !option.IsEffectivelyEnabled ? "LineStrong"
                    : option.IsSelected || _stage.State != GalleryState.Rest ? "Ink"
                    : "InkMuted";
                ExpectText(option, ThemeColor(text), text);
            }
        }
    }

    private void ExpectText(TemplatedControl control, Color color, string name)
    {
        if (!IsColor(TextColorOf(control), color))
        {
            Report(control, $"{StateLabel}text {Describe(TextColorOf(control))}, not {name}");
        }
    }

    // Square boxes: a check box's with RadiusXs corners, a radio button's with RadiusS. Checked: an
    // accent box with an on-accent glyph, or an accent edge round an 8px accent square mark.
    // Indeterminate: an accent box with an on-accent bar. Unchecked: a line-strong edge and no
    // accent; a radio button's edge is muted ink under the pointer, and a check box's stays.
    // Disabled ones are muted in every state.
    private void CheckChoices()
    {
        var accent = BrushColor("IndigoBrush");
        var onAccent = BrushColor("OnIndigoBrush");
        var xs = Radius("RadiusXs");
        double markSize = Token<double>("StatusMark");
        foreach (var choice in Placed<ToggleButton>().Where(c => c is CheckBox or RadioButton))
        {
            _group = RuleGroup.Holds;
            CheckAccentIsIndigo(choice);

            var marks = Visible(choice).Where(v => v != choice && !IsInContent(v, choice)).ToList();
            var box = marks.Where(v => IsSquare(v.Bounds) && v.Bounds.Width is >= 12 and <= 24 && Draws(v))
                .OrderByDescending(v => v.Bounds.Width)
                .FirstOrDefault();
            if (box is null)
            {
                Report(choice, $"{StateLabel}no square box between 12 and 24px");
                continue;
            }

            if (box is Ellipse)
            {
                Report(box, "the box is not square");
            }

            _group = RuleGroup.Controls;
            string corners = choice is CheckBox ? "RadiusXs" : "RadiusS";
            if (RadiusOf(box) != new CornerRadius(Radius(corners)))
            {
                Report(box, $"the box's CornerRadius {RadiusOf(box)}, not {corners} {Radius(corners)}");
            }

            _group = RuleGroup.Holds;

            if (!choice.IsEffectivelyEnabled)
            {
                CheckDisabledChoice(choice, box, marks);
                continue;
            }

            // Pressed looks the same as hover.
            var (edge, edgeName) = choice.IsChecked != false ? (accent, "IndigoBrush")
                : choice is RadioButton && _stage.State != GalleryState.Rest ? (ThemeColor("InkMuted"), "InkMuted")
                : (ThemeColor("LineStrong"), "LineStrong");
            ExpectEdge(box, choice, edge, edgeName);

            if (_stage.State != GalleryState.Rest)
            {
                continue;
            }

            if (choice is CheckBox && choice.IsChecked is null)
            {
                if (!IsColor(FillOf(box), accent))
                {
                    Report(box, $"indeterminate fill {Describe(FillOf(box))}, not IndigoBrush");
                }

                if (!marks.Any(v => v is Shape or Border && IsColor(FillOf(v), onAccent) && v.Bounds.Width > v.Bounds.Height))
                {
                    Report(choice, "no OnIndigoBrush indeterminate bar");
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
                    Report(box, $"checked fill {Describe(FillOf(box))}, not IndigoBrush");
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
                    Report(choice, "no OnIndigoBrush check glyph");
                }
            }
            else
            {
                var mark = marks.FirstOrDefault(v => v is Border or Rectangle
                    && Math.Abs(v.Bounds.Width - markSize) < 0.5 && Math.Abs(v.Bounds.Height - markSize) < 0.5
                    && IsColor(FillOf(v), accent) && RadiusOf(v).TopLeft <= xs && v is not Ellipse);
                if (mark is null)
                {
                    Report(choice, $"no filled {markSize}px IndigoBrush square mark");
                }
            }
        }
    }

    // A disabled choice, in every state: a sunken box with a line edge; a muted glyph, bar or mark
    // when checked; muted label text; and no accent.
    private void CheckDisabledChoice(ToggleButton choice, Visual box, List<Visual> marks)
    {
        var accent = BrushColor("IndigoBrush");
        var muted = ThemeColor("InkMuted");
        double markSize = Token<double>("StatusMark");
        ExpectFill(box, ThemeColor("SurfaceSunken"), "disabled: SurfaceSunken");
        ExpectEdge(box, choice, ThemeColor("Line"), "disabled: Line");
        ExpectText(choice, muted, "disabled: InkMuted");
        foreach (var mark in marks.Where(v => HasColor(FillOf(v), accent) || HasColor(EdgeOf(v).Brush, accent)))
        {
            Report(mark, $"{StateLabel}disabled, but shows the accent");
        }

        if (choice is CheckBox && choice.IsChecked is null)
        {
            if (!marks.Any(v => v is Shape or Border && IsColor(FillOf(v), muted) && v.Bounds.Width > v.Bounds.Height))
            {
                Report(choice, $"{StateLabel}disabled: no InkMuted indeterminate bar");
            }

            return;
        }

        if (choice.IsChecked != true)
        {
            return;
        }

        if (choice is CheckBox)
        {
            if (!marks.Any(v => v is Shape shape && (IsColor(shape.Fill, muted) || IsColor(shape.Stroke, muted))))
            {
                Report(choice, $"{StateLabel}disabled: no InkMuted check glyph");
            }
        }
        else if (!marks.Any(v => v is Border or Rectangle && Math.Abs(v.Bounds.Width - markSize) < 0.5 && IsColor(FillOf(v), muted)))
        {
            Report(choice, $"{StateLabel}disabled: no {markSize}px InkMuted mark");
        }
    }

    // Selected items fill with SurfaceSelected in every state; other items show
    // nothing, or SurfaceHover while hovered or pressed, which a hovered one always shows. Menu bar
    // and menu items use SurfaceHover or nothing, open or not. List rows take RadiusM corners, menu
    // rows, menu bar items and drop-down rows RadiusS, and tree, grid and JSON rows none. Menu rows
    // are ControlM tall in 14px app-body type, and tree rows FileTreeRowHeight. Lists stand on the
    // surface.
    private void CheckLists()
    {
        var subjects = _gallery.Subjects(_stage).ToList();
        var selected = ThemeBrush("SurfaceSelectedBrush");
        var hover = new ImmutableSolidColorBrush(ThemeColor("SurfaceHover"));
        var ink = ThemeColor("Ink");
        var items = subjects.SelectMany(Visible).OfType<Control>()
            .Where(c => c is ListBoxItem and not TabStripItem or TreeViewItem or DataGridRow or MenuItem).Distinct().ToList();
        foreach (var item in items)
        {
            // Menu rows in a menu are step 13's; menu bar items and list rows step 12's.
            var restyle = item is MenuItem { Parent: not Menu } ? RuleGroup.Overlays : RuleGroup.Controls;
            _group = restyle;
            // Grid and tree rows keep square corners (DataTable, FileTree), and so do JSON rows, as
            // the hairlines between them need; menu and drop-down rows take RadiusS (Menu, Select);
            // list rows RadiusM (DataTable's pb-list).
            switch (item)
            {
                // Square grid and tree rows held before the restyle, so they are Holds.
                case DataGridRow:
                    _group = RuleGroup.Holds;
                    ExpectCorners((TemplatedControl)item, "Radius0", "grid row");
                    _group = restyle;
                    break;
                case TreeViewItem:
                    _group = RuleGroup.Holds;
                    ExpectCorners((TemplatedControl)item, "Radius0", "tree row");
                    _group = restyle;
                    CheckTreeRowHeight((TreeViewItem)item);
                    break;
                case MenuItem:
                    ExpectCorners((TemplatedControl)item, "RadiusS", "menu row");
                    break;
                case ComboBoxItem:
                    ExpectCorners((TemplatedControl)item, "RadiusS", "drop-down row");
                    break;
                case ListBoxItem { Parent: ListBox list } when list.Classes.Contains("json"):
                    ExpectCorners((TemplatedControl)item, "Radius0", "JSON row");
                    break;
                default:
                    ExpectCorners((TemplatedControl)item, "RadiusM", "row");
                    break;
            }

            // Menu rows (Menu): ControlM tall, in 14px app-body type.
            if (item is MenuItem { Parent: not Menu } menuRow)
            {
                CheckHeight(menuRow);
                CheckType(menuRow, "TypeAppBody");
            }

            _group = RuleGroup.Holds;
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

                // An open menu bar item shows the hover fill.
                if (menuItem is { Parent: Menu, IsSubMenuOpen: true } && !SelectionFills(item).Any(v => SameEffectiveColor(v, item, hover)))
                {
                    _group = restyle;
                    Report(item, $"{StateLabel}open, but no SurfaceHover fill");
                    _group = RuleGroup.Holds;
                }
            }
            else if (hovered)
            {
                _shown.Add(item is ComboBoxItem ? "hovered ComboBox item" : isSelected ? "hovered selected item" : "hovered item");
            }

            // Items keep ink text in every state, so it doesn't shift on hover or selection. Menu
            // items' text is checked above.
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
                    Report(fill, $"{StateLabel}selection fill {DescribeEffective(fill, item)}, not SurfaceSelectedBrush {Describe(selected)}");
                }
            }
            else
            {
                bool hoverAllowed = hovered || item is MenuItem;
                _group = hoverAllowed ? restyle : RuleGroup.Holds;
                foreach (var fill in fills.Where(v => !(hoverAllowed && SameEffectiveColor(v, item, hover))))
                {
                    Report(fill, $"{StateLabel}fill {DescribeEffective(fill, item)}, not {(hoverAllowed ? $"Transparent or SurfaceHover {Describe(hover)}" : "Transparent")}");
                }

                // A menu shows the item under the pointer as selected, one at a time.
                bool shows = item is MenuItem entry ? entry.IsSelected : item.Classes.Contains(":pointerover");
                if (shows && item.IsEffectivelyEnabled && !fills.Any(v => SameEffectiveColor(v, item, hover)))
                {
                    Report(item, $"{StateLabel}hovered, but no SurfaceHover fill");
                }
            }
        }

        CheckTabs(subjects);
        CheckColumnHeaders(subjects, hover);

        // A list in a floating panel, such as the completion list, or without a fill of its own in a
        // dialog's panel, stands on SurfaceRaised.
        _group = RuleGroup.Holds;
        foreach (var list in subjects.SelectMany(Visible).OfType<TemplatedControl>().Where(c => c is ListBox or TreeView or DataGrid).Distinct())
        {
            bool floating = FloatingHost(list) is not null
                || (IsTransparent(list.Background) && list.GetVisualAncestors().FirstOrDefault(Draws) is { } behind && IsDialogPanel(behind));
            var surface = ThemeColor(floating ? "SurfaceRaised" : "Surface");
            var background = IsTransparent(list.Background) ? NearestDrawnFill(list) : list.Background;
            if (!IsColor(background, surface))
            {
                Report(list, $"Background {Describe(list.Background)} on {Describe(background)}, not {(floating ? "SurfaceRaised" : "Surface")}");
            }
        }
    }

    // A tree row is FileTreeRowHeight tall, without the rows it holds.
    private void CheckTreeRowHeight(TreeViewItem item)
    {
        double want = Token<double>("FileTreeRowHeight");
        var row = item.GetVisualDescendants().OfType<Border>().First(b => b.Name == "PART_LayoutRoot" && b.TemplatedParent == item);
        if (Math.Abs(row.Bounds.Height - want) > 0.01)
        {
            Report(item, $"{StateLabel}row {row.Bounds.Height}px tall, not FileTreeRowHeight {want}");
        }
    }

    // Column headers stand on the surface: no tint at rest, SurfaceHover while hovered or pressed,
    // and separators in Line or none.
    private void CheckColumnHeaders(IEnumerable<Control> subjects, IBrush hover)
    {
        var surface = ThemeColor("Surface");
        var line = ThemeColor("Line");

        // A 1px LineStrong rule under the heads, across the grid. A grid without columns, as of an empty result, has no heads.
        _group = RuleGroup.Controls;
        foreach (var grid in subjects.SelectMany(Visible).OfType<DataGrid>().Where(g => g.HeadersVisibility.HasFlag(DataGridHeadersVisibility.Column) && g.Columns.Count > 0).Distinct())
        {
            var rule = Visible(grid).OfType<Rectangle>().FirstOrDefault(r => r.Name == "PART_ColumnHeadersAndRowsSeparator" && r.TemplatedParent == grid);
            if (rule is null || !IsColor(rule.Fill, ThemeColor("LineStrong")) || Math.Abs(rule.Bounds.Height - 1) > 0.01)
            {
                Report(rule ?? (Visual)grid, $"the rule under the heads: {(rule is null ? "none" : $"{rule.Bounds.Height}px {Describe(rule.Fill)}")}, not 1px LineStrong");
            }
        }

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

            // Heads (DataTable): app-label in muted ink.
            _group = RuleGroup.Controls;
            if (header.Name != "PART_TopLeftCornerHeader" && header.Content is not null)
            {
                CheckType(header, "TypeAppLabel");
                ExpectText(header, ThemeColor("InkMuted"), "InkMuted");
            }

            if (hovered && header.Name != "PART_TopLeftCornerHeader" && header.Content is not null
                && !Visible(header).Any(v => SameEffectiveColor(v, header, hover)))
            {
                Report(header, $"{StateLabel}no SurfaceHover fill");
            }

            // Glyphs, such as a sorted column's arrow, are not fills: only the header's panels and
            // its separator rules are.
            foreach (var visual in Visible(header).Where(v => v is Border or Panel or ContentPresenter or Rectangle && !IsTransparent(FillOf(v))))
            {
                _group = hovered ? RuleGroup.Controls : RuleGroup.Holds;
                if (Math.Min(visual.Bounds.Width, visual.Bounds.Height) <= 1.01)
                {
                    if (!IsColor(FillOf(visual), line))
                    {
                        Report(visual, $"{StateLabel}separator {Describe(FillOf(visual))}, not Line");
                    }
                }
                else if (!IsColor(FillOf(visual), surface) && !(hovered && SameEffectiveColor(visual, header, hover)))
                {
                    Report(visual, $"{StateLabel}header fill {DescribeEffective(visual, header)}, not {(hovered ? "Surface, Transparent or SurfaceHover" : "Surface or Transparent")}");
                }
            }
        }
    }

    // Tabs (Tabs): ControlM tall in app-label type. The selected tab: ink text, a 2px accent
    // underline, and no other fill. The others: muted text, ink while hovered or pressed, and
    // nothing drawn behind it. A tab's close button: see CheckTabClose.
    private void CheckTabs(IEnumerable<Control> subjects)
    {
        var ink = ThemeColor("Ink");
        var accent = BrushColor("IndigoBrush");
        var tabs = subjects.SelectMany(Visible).OfType<TabStripItem>().Distinct()
            .Where(tab => tab.FindAncestorOfType<TabStrip>() is not { } strip || !IsSegmented(strip)).ToList();
        foreach (var tab in tabs)
        {
            _group = RuleGroup.Controls;
            CheckHeight(tab);
            CheckType(tab, "TypeAppLabel");
            foreach (var close in Visible(tab).OfType<Button>().Where(IsTabClose))
            {
                CheckTabClose(close);
            }

            // Hovered or pressed, every text in a tab is ink, whether the tab is selected or not.
            var states = new[] { (":pointerover", "hovered"), (":pressed", "pressed") }
                .Where(state => tab.Classes.Contains(state.Item1)).Select(state => state.Item2).ToList();
            foreach (var state in states)
            {
                _shown.Add($"{state} {(tab.IsSelected ? "selected " : string.Empty)}tab");
                foreach (var text in Visible(tab).OfType<TextBlock>().Where(text => !IsColor(text.Foreground, ink)))
                {
                    Report(text, $"{state} tab text {Describe(text.Foreground)}, not Ink");
                }
            }
        }

        foreach (var tab in tabs.Where(t => t.IsSelected))
        {
            _group = RuleGroup.Holds;
            _shown.Add("selected tab");
            if (!IsColor(TextColorOf(tab), ink))
            {
                Report(tab, $"{StateLabel}text {Describe(TextColorOf(tab))}, not Ink");
            }

            var fills = Visible(tab).Where(v => v != tab && !IsTransparent(FillOf(v)) && !IsInTabButton(v, tab)).ToList();
            bool IsPipe(Visual v) => IsColor(FillOf(v), accent) && Math.Min(v.Bounds.Width, v.Bounds.Height) <= 4;
            if (fills.FirstOrDefault(IsPipe) is not { } pipe)
            {
                Report(tab, $"{StateLabel}no IndigoBrush underline");
            }
            else if (Math.Abs(Math.Min(pipe.Bounds.Width, pipe.Bounds.Height) - 2) > 0.01)
            {
                _group = RuleGroup.Controls;
                Report(pipe, $"{StateLabel}underline {Math.Min(pipe.Bounds.Width, pipe.Bounds.Height)}px, not 2");
                _group = RuleGroup.Holds;
            }

            foreach (var fill in fills.Where(v => !IsPipe(v)))
            {
                Report(fill, $"{StateLabel}fill {Describe(FillOf(fill))}, not none");
            }
        }

        // A tab that isn't selected draws nothing behind its text: no fill and no underline.
        _group = RuleGroup.Holds;
        var unselected = tabs.Where(t => !t.IsSelected).ToList();
        if (!_gallery.IsScreen && unselected.Count == 0 && subjects.SelectMany(Visible).OfType<TabStrip>().Any(strip => !IsSegmented(strip)))
        {
            Note("TabStrip: no unselected tab shown");
        }

        foreach (var tab in unselected)
        {
            foreach (var fill in Visible(tab).Where(v => v != tab && !IsTransparent(FillOf(v)) && !IsInTabButton(v, tab)))
            {
                Report(fill, $"{StateLabel}unselected tab fill {Describe(FillOf(fill))}, not none");
            }

            bool hovered = tab.Classes.Contains(":pointerover") || tab.Classes.Contains(":pressed");
            if (!hovered && !IsColor(TextColorOf(tab), ThemeColor("InkMuted")))
            {
                _group = RuleGroup.Controls;
                Report(tab, $"{StateLabel}unselected text {Describe(TextColorOf(tab))}, not InkMuted");
                _group = RuleGroup.Holds;
            }
        }
    }

    // A tab's close button (Tabs): IconS square, a muted glyph on no fill in every state. It
    // doesn't take the focus, so its name says which tab it closes.
    private void CheckTabClose(Button close)
    {
        double size = Token<double>("IconS");
        if (Math.Abs(close.Bounds.Width - size) > 0.01 || Math.Abs(close.Bounds.Height - size) > 0.01)
        {
            Report(close, $"tab close button {close.Bounds.Size}, not IconS {size} square");
        }

        // A PathIcon fills its drawing, so one of open lines alone would show nothing: the cross is
        // filled at its centre.
        if (!Visible(close).OfType<PathIcon>().Any(icon => IsColor(icon.Foreground, ThemeColor("InkMuted")) && icon.Data?.FillContains(new Point(12, 12)) == true))
        {
            Report(close, $"{StateLabel}no InkMuted close glyph");
        }

        foreach (var fill in Visible(close).Where(v => v is Border or ContentPresenter or Panel && !IsTransparent(FillOf(v))))
        {
            Report(fill, $"{StateLabel}tab close button fill {Describe(FillOf(fill))}, not none");
        }

        if (close.Focusable)
        {
            Report(close, "a tab close button takes the focus, so the strip isn't one stop");
        }

        var name = Avalonia.Automation.AutomationProperties.GetName(close);
        var title = close.FindAncestorOfType<TabStripItem>()?.GetVisualDescendants().OfType<TextBlock>().FirstOrDefault()?.Text;
        if (name is null || string.IsNullOrEmpty(title) || !name.Contains(title, StringComparison.Ordinal))
        {
            Report(close, $"tab close button named \"{name}\", which doesn't say it closes \"{title}\"");
        }
    }

    private static bool IsTabClose(Button button) =>
        button.Classes.Contains("close") && button.FindAncestorOfType<TabStripItem>() is not null;

    // A part of a button in a tab, such as its close button, which has rules of its own.
    private static bool IsInTabButton(Visual visual, TabStripItem tab) =>
        visual.GetSelfAndVisualAncestors().TakeWhile(v => v != tab).Any(v => v is Button);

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

    // Every popup floats (Menu, Dialog): SurfaceRaised with a 1px Line edge, RadiusL corners and
    // ShadowOverlay, with room round it for the shadow. A menu insets its rows by Space1. A
    // tooltip (IconButton's pb-tip): an Ink fill with Surface text in 12px app-caption type,
    // RadiusS corners and ShadowOverlay. Drop-downs and menus open aligned to their owners. None
    // asks the window manager for a shadow of its own.
    private void CheckPopups()
    {
        var raised = ThemeColor("SurfaceRaised");
        var line = ThemeColor("Line");
        var overlay = Token<BoxShadows>("ShadowOverlay");
        foreach (var popup in _stage.Popups)
        {
            _group = RuleGroup.Holds;
            var root = popup.Root();
            if (root is null || TopLevel.GetTopLevel(root) != _window || !root.IsEffectivelyVisible)
            {
                Note($"{popup.Name}: not open in stage {_stage.Name}");
                continue;
            }

            _shown.Add(popup.Name);
            CheckGlyphContrast(popup.Name, root);
            if (root.GetLogicalAncestors().OfType<Popup>().FirstOrDefault() is { WindowManagerAddShadowHint: true })
            {
                Report(root, $"{popup.Name}: the popup asks the window manager for a shadow");
            }

            _group = RuleGroup.Overlays;
            bool tip = root is ToolTip;
            var chrome = Chrome(root);
            if (chrome is null)
            {
                Report(root, $"{popup.Name}: no visual draws its fill");
            }
            else
            {
                if (tip)
                {
                    ExpectFill(chrome, ThemeColor("Ink"), $"{popup.Name}: Ink");
                }
                else
                {
                    ExpectFill(chrome, raised, $"{popup.Name}: SurfaceRaised");
                    ExpectEdge(chrome, root, line, $"{popup.Name}: Line");
                }

                string key = tip ? "RadiusS" : "RadiusL";
                if (RadiusOf(chrome) != new CornerRadius(Radius(key)))
                {
                    Report(chrome, $"{popup.Name}: CornerRadius {RadiusOf(chrome)}, not {key} {Radius(key)}");
                }

                var shadow = chrome switch
                {
                    Border border => border.BoxShadow,
                    ContentPresenter presenter => presenter.BoxShadow,
                    _ => default,
                };
                if (shadow.ToString() != overlay.ToString())
                {
                    Report(chrome, $"{popup.Name}: BoxShadow {(shadow.Count == 0 ? "none" : shadow.ToString())}, not ShadowOverlay");
                }

                // A visual that clips to the panel's own bounds, the panel included, hides the shadow.
                var clip = chrome.GetSelfAndVisualAncestors().TakeWhile(v => v == chrome || v != FloatingHost(chrome))
                    .FirstOrDefault(v => v.ClipToBounds && BoundsIn(v, _window).Bottom - BoundsIn(chrome, _window).Bottom < 0.5);
                if (clip is not null)
                {
                    Report(chrome, $"{popup.Name}: {clip.GetType().Name} clips to its bounds, which hides ShadowOverlay");
                }
            }

            // A tooltip's text is the surface on its ink fill, in 12px app-caption type.
            if (root is ToolTip toolTip)
            {
                ExpectText(toolTip, ThemeColor("Surface"), $"{popup.Name}: Surface");
                CheckType(toolTip, "TypeAppCaption");
            }

            if (chrome is not null)
            {
                CheckShadowRoom(popup.Name, chrome);
                CheckMenuInset(popup.Name, chrome);
                CheckPlacement(popup.Name, chrome);
            }

            // The search panel's expander toggle shows SurfaceHover under the pointer or pressed.
            if (_stage.State != GalleryState.Rest
                && root.GetVisualDescendants().OfType<ToggleButton>().FirstOrDefault(t => t.Name == "Expander") is { IsEffectivelyVisible: true } expander
                && !Visible(expander).Any(v => SameEffectiveColor(v, expander, new ImmutableSolidColorBrush(ThemeColor("SurfaceHover")))))
            {
                Report(expander, $"{StateLabel}{popup.Name}: no SurfaceHover fill");
            }

            // The toggles in its text boxes, such as Match case, look like icon toggles.
            foreach (var toggle in Visible(root).OfType<ToggleButton>().Where(t => t.Name != "Expander" && IsSearchPanelButton(t)))
            {
                var (fill, glyph) = toggle.IsChecked == true ? ("IndigoTint", "Indigo")
                    : _stage.State == GalleryState.Rest ? (null, "InkMuted")
                    : ("SurfaceHover", "Ink");
                var drawn = Visible(toggle).Where(v => v is Border or ContentPresenter or Panel && Draws(v)).ToList();
                if (fill is null ? drawn.Count > 0 : !drawn.Any(v => IsColor(FillOf(v), ThemeColor(fill))))
                {
                    Report(toggle, $"{StateLabel}{popup.Name}: toggle fill {Describe(drawn.Count > 0 ? FillOf(drawn[0]) : null)}, not {fill ?? "none"}");
                }

                if (!IsColor(toggle.Foreground, ThemeColor(glyph)))
                {
                    Report(toggle, $"{StateLabel}{popup.Name}: toggle glyph {Describe(toggle.Foreground)}, not {glyph}");
                }
            }
        }
    }

    // On the desktop a popup is a transparent window as big as its content, so a panel's shadow
    // shows only as far as the room round the panel inside its popup. The completion and
    // auto-complete lists have it on every side but the top, where it would cover their owner on
    // the desktop, and the shadow is faint. PlainBytesTheme's panels have room as far as
    // ShadowOverlay reaches on every side here, in the window's overlay layer, where the room
    // takes no pointer, and a drop-down its gap to the box besides. The editor's search panel
    // draws over the code, in the window, and needs no room.
    private void CheckShadowRoom(string name, Visual chrome)
    {
        if (FloatingHost(chrome) is not { } host || host is AvaloniaEdit.Search.SearchPanel)
        {
            return;
        }

        var reach = Studio.Styles.SpacingResources.ShadowRoom(Application.Current!);
        var room = chrome switch
        {
            StyledElement { TemplatedParent: AutoCompleteBox } => new Thickness(reach.Left, 0, reach.Right, reach.Bottom),
            _ when chrome.FindAncestorOfType<AvaloniaEdit.CodeCompletion.CompletionList>() is not null => new Thickness(reach.Left, 0, reach.Right, reach.Bottom),
            StyledElement { TemplatedParent: ComboBox } => reach + Token<Thickness>("FieldListGap"),
            _ => reach,
        };
        var panel = BoundsIn(chrome, host);
        var free = new Thickness(panel.Left, panel.Top, host.Bounds.Width - panel.Right, host.Bounds.Height - panel.Bottom);
        double[] got = [free.Left, free.Top, free.Right, free.Bottom];
        double[] want = [room.Left, room.Top, room.Right, room.Bottom];
        if (got.Zip(want).Any(side => side.Second == 0 ? side.First > 0.5 : Math.Abs(side.First - side.Second) > 0.5))
        {
            Report(chrome, $"{StateLabel}{name}: room round the panel {free}, not {room}: the popup cuts its shadow off, or its room covers what it opens from");
        }
    }

    // A menu and every floating list, the drop-downs, the auto-complete list and the completion
    // list, insets its rows by Space1 inside its 1px edge (Menu's 4px inset), on every side. A
    // list that scrolls has its vertical bar on the right and rows past the bottom, so it is
    // judged on the left and the top only.
    private void CheckMenuInset(string name, Visual chrome)
    {
        var rows = chrome.GetVisualDescendants().Where(v => v is MenuItem or ListBoxItem && v.IsEffectivelyVisible).ToList();
        if (rows.Count == 0)
        {
            return;
        }

        bool scrolls = chrome.GetVisualDescendants().OfType<ScrollBar>().Any(bar => bar.Orientation == Orientation.Vertical && bar.IsEffectivelyVisible);
        double inset = Token<double>("Space1") + Token<double>("Hairline");
        var placed = rows.Select(row => BoundsIn(row, chrome)).ToList();
        double left = placed.Min(r => r.Left);
        double top = placed.Min(r => r.Top);
        double right = scrolls ? inset : chrome.Bounds.Width - placed.Max(r => r.Right);
        double bottom = scrolls ? inset : chrome.Bounds.Height - placed.Max(r => r.Bottom);
        if (new[] { left, top, right, bottom }.Any(side => Math.Abs(side - inset) > 0.5))
        {
            Report(chrome, $"{StateLabel}{name}: rows inset {left:0.#},{top:0.#},{right:0.#},{bottom:0.#}, not Space1 inside the edge, {inset}");
        }
    }

    // A drop-down opens under its owner, a select's FieldListGap below it and an auto-complete
    // box's just under it, centred on it and at least as wide; a menu bar's
    // menu just under its item, their left edges aligned; and a submenu's panel meets its
    // parent's, overlapping it by the inset, with its first row level with the row that opened it.
    private void CheckPlacement(string name, Visual chrome)
    {
        if (chrome is not StyledElement { TemplatedParent: Control owner } || FloatingHost(chrome) is not OverlayPopupHost)
        {
            return;
        }

        var panel = BoundsIn(chrome, _window);
        var at = BoundsIn(owner, _window);
        string? problem = owner switch
        {
            ComboBox or AutoCompleteBox when Math.Abs(panel.Top - at.Bottom - (owner is ComboBox ? Token<Thickness>("FieldListGap").Top : 0)) > 0.5 || panel.Width < at.Width - 0.5 || Math.Abs(panel.Center.X - at.Center.X) > 0.5 =>
                $"panel at {panel}, not centred under its owner at {at}, at least as wide",
            MenuItem { Parent: Menu } when Math.Abs(panel.Top - at.Bottom) > 0.5 || Math.Abs(panel.Left - at.Left) > 0.5 =>
                $"panel at {panel}, not just under its item at {at}, left edges aligned",
            MenuItem { Parent: MenuItem } when Math.Abs(panel.Left - at.Right) > 0.5
                || chrome.GetVisualDescendants().OfType<MenuItem>().FirstOrDefault() is not { } first
                || Math.Abs(BoundsIn(first, _window).Top - at.Top) > 0.5 =>
                $"panel at {panel}, not meeting the row at {at} with its first row level with it",
            _ => null,
        };
        if (problem is not null)
        {
            Report(chrome, $"{StateLabel}{name}: {problem}");
        }
    }

    // Each scroller shows its bars, always: 8px, no arrows, a transparent track, page areas
    // included, and a square line-strong thumb.
    private void CheckScrollBars()
    {
        _group = RuleGroup.Holds;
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
        // Scroll bars meet the pane's edge: square, as the bar and its thumb.
        foreach (var part in Visible(bar).Where(v => v is ScrollBar or Thumb || (v.FindAncestorOfType<Thumb>() is not null && Draws(v))))
        {
            if (RadiusOf(part) != default)
            {
                Report(part, $"CornerRadius {RadiusOf(part)}, not Radius0");
            }
        }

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
            var expected = hot ? BrushColor("IndigoBrush") : strong;
            if (Chrome(thumb) is not { } chrome || !IsColor(FillOf(chrome), expected))
            {
                Report(thumb, $"{StateLabel}fill {Describe(Chrome(thumb) is { } c ? FillOf(c) : null)}, not {(hot ? "IndigoBrush" : "LineStrong")}");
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

    // The divider of a SplitView: a transparent hit area 9px across that takes 1px of the grid's
    // layout and stands over the panes either side; along its whole length, centred, a 1px Line
    // rule at rest, 2px of the accent under the pointer and while dragged; in its middle a 5 by
    // 24px grip with RadiusXs corners, the surface with a 1px LineStrong edge at rest, the accent
    // under the pointer and while dragged; and no transitions.
    private void CheckSplitters()
    {
        bool hot = _stage.State != GalleryState.Rest;
        var expected = hot ? BrushColor("IndigoBrush") : ThemeColor("Line");
        var name = hot ? "IndigoBrush" : "Line";
        double ruleWidth = hot ? 2 : 1;
        double xs = Radius("RadiusXs");
        foreach (var splitter in Placed<GridSplitter>().ToList())
        {
            bool columns = splitter.ResizeDirection == GridResizeDirection.Columns
                || (splitter.ResizeDirection == GridResizeDirection.Auto && splitter.Bounds.Width <= splitter.Bounds.Height);
            double Across(Visual v) => columns ? v.Bounds.Width : v.Bounds.Height;
            double Along(Visual v) => columns ? v.Bounds.Height : v.Bounds.Width;
            // Layout rounding puts the rule and the grip on whole pixels, so where the hit area and
            // the part differ by an odd number of pixels, such as the 2px rule in the 9px area,
            // the part's centre is half a pixel off the area's.
            bool Centred(Visual v) => Math.Abs(BoundsIn(v, splitter).Center.X - (splitter.Bounds.Width / 2)) < 0.51
                && Math.Abs(BoundsIn(v, splitter).Center.Y - (splitter.Bounds.Height / 2)) < 0.51;

            _group = RuleGroup.Holds;
            // The Background is the colour of the line; the hit area draws nothing (the fills below).
            if (!IsColor(splitter.Background, ThemeColor("Line")))
            {
                Report(splitter, $"Background {Describe(splitter.Background)}, not Line");
            }

            if (_gallery.IsScreen && string.IsNullOrEmpty(Avalonia.Automation.AutomationProperties.GetName(splitter)))
            {
                Report(splitter, "has no accessible name");
            }

            foreach (var animated in splitter.GetSelfAndVisualDescendants().OfType<Animatable>().Where(a => a.Transitions is { Count: > 0 }))
            {
                Report((Visual)animated, "has transitions");
            }

            if (splitter.Parent is Grid layout)
            {
                double taken = columns
                    ? layout.ColumnDefinitions[Grid.GetColumn(splitter)].ActualWidth
                    : layout.RowDefinitions[Grid.GetRow(splitter)].ActualHeight;
                if (Math.Abs(taken - 1) > 0.01)
                {
                    Report(splitter, $"{StateLabel}takes {taken}px of the grid's layout, not 1");
                }
            }

            _group = RuleGroup.Overlays;
            if (Math.Abs(Across(splitter) - 9) > 0.01)
            {
                Report(splitter, $"{StateLabel}hit area {Across(splitter)}px, not 9");
            }

            bool IsRule(Visual v) => IsColor(FillOf(v), expected) && Math.Abs(Across(v) - ruleWidth) < 0.01 && Math.Abs(Along(v) - Along(splitter)) < 0.5;
            bool IsGrip(Visual v) => Math.Abs(Across(v) - 5) < 0.01 && Math.Abs(Along(v) - 24) < 0.01;
            // The grip's focus ring, shown only when the divider is focused from the keyboard.
            double ring = 4 * Token<double>("FocusWidth");
            bool IsGripRing(Visual v) => Math.Abs(Across(v) - 5 - ring) < 0.01 && Math.Abs(Along(v) - 24 - ring) < 0.01 && splitter.IsFocused;
            var fills = Visible(splitter).Where(v => v != splitter && Draws(v)).ToList();
            if (fills.FirstOrDefault(IsRule) is not { } rule)
            {
                Report(splitter, $"{StateLabel}no {ruleWidth}px {name} rule along its length");
            }
            else if (!Centred(rule))
            {
                Report(rule, $"{StateLabel}the rule is off the hit area's centre");
            }

            if (fills.FirstOrDefault(IsGrip) is not { } grip)
            {
                Report(splitter, $"{StateLabel}no 5 by 24px grip");
            }
            else
            {
                if (!Centred(grip))
                {
                    Report(grip, $"{StateLabel}the grip is off the hit area's centre");
                }

                if (RadiusOf(grip) != new CornerRadius(xs))
                {
                    Report(grip, $"the grip's CornerRadius {RadiusOf(grip)}, not RadiusXs {xs}");
                }

                if (hot)
                {
                    ExpectFill(grip, expected, "grip: IndigoBrush");
                }
                else
                {
                    ExpectFill(grip, ThemeColor("Surface"), "grip: Surface");
                    ExpectEdge(grip, splitter, ThemeColor("LineStrong"), "grip: LineStrong");
                }
            }

            foreach (var fill in fills.Where(v => !IsRule(v) && !IsGrip(v) && !IsGripRing(v) && !v.GetVisualAncestors().Any(IsGrip)))
            {
                Report(fill, $"{StateLabel}fill {Describe(FillOf(fill))} {Across(fill)}px across and {Along(fill)}px along, not the rule or the grip");
            }

            // The outer pixels of the hit area find the splitter, not the pane under them.
            if (splitter.Parent is Grid)
            {
                var origin = splitter.TranslatePoint(default, _window) ?? default;
                var outer = columns
                    ? new[] { origin + new Point(0.5, splitter.Bounds.Height / 2), origin + new Point(8.5, splitter.Bounds.Height / 2) }
                    : new[] { origin + new Point(splitter.Bounds.Width / 2, 0.5), origin + new Point(splitter.Bounds.Width / 2, 8.5) };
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

    // Message bars (MessageBar): RadiusM corners, the tint of their kind, a word in its signal
    // colour and a sentence in ink; and the texts of fields: an error in signal-fail, a hint in
    // muted ink, both in app-caption size.
    private void CheckMessages()
    {
        _group = RuleGroup.Holds;
        foreach (var bar in Placed<HeaderedContentControl>().Where(c => c.Classes.Contains("message")))
        {
            var kind = bar.Classes.Contains("fail") ? "SignalFail" : bar.Classes.Contains("wait") ? "SignalWait" : bar.Classes.Contains("ok") ? "SignalOk" : "Indigo";
            ExpectCorners(bar, "RadiusM", "message bar");
            ExpectFill(Chrome(bar)!, ThemeColor(kind + "Tint"), kind + "Tint");
            var texts = Visible(bar).OfType<TextBlock>().Where(t => t.FindAncestorOfType<Button>() is null).ToList();
            foreach (var (text, color) in texts.Zip(texts.Select((_, i) => i == 0 ? kind : "Ink")))
            {
                if (!IsColor(text.Foreground, ThemeColor(color)))
                {
                    Report(text, $"message bar: text {Describe(text.Foreground)}, not {color}");
                }
            }
        }

        foreach (var text in Placed<TextBlock>().Where(t => t.Parent is StackPanel field && (field.Classes.Contains("field") || field.Classes.Contains("radios"))))
        {
            var color = text.Classes.Contains("error") ? "SignalFail" : text.Classes.Contains("hint") ? "InkMuted" : null;
            if (color is not null && (!IsColor(text.Foreground, ThemeColor(color)) || Math.Abs(text.FontSize - Token<double>("TypeAppCaptionSize")) > 0.01))
            {
                Report(text, $"field text {Describe(text.Foreground)} at {text.FontSize}px, not {color} in TypeAppCaptionSize");
            }
        }
    }

    // A wait (Spinner): one 16px spinner in Indigo, with a word beside it that a screen reader says
    // instead of the spinner.
    private void CheckWaits()
    {
        _group = RuleGroup.Holds;
        foreach (var spinner in Placed<PathIcon>().Where(c => c.Classes.Contains("spinner")))
        {
            var line = spinner.GetVisualParent()!;
            if (Visible(line).OfType<PathIcon>().Count() != 1 || !Visible(line).OfType<TextBlock>().Any(t => (t.Inlines?.Text ?? t.Text) is { Length: > 0 }))
            {
                Report(spinner, "wait: not one spinner with a word beside it");
            }

            if (AutomationProperties.GetAccessibilityView(spinner) != AccessibilityView.Raw)
            {
                Report(spinner, "wait: a screen reader hears the spinner besides the word");
            }

            if (spinner.Bounds.Size != new Size(Token<double>("IconS"), Token<double>("IconS")) || !IsColor(spinner.Foreground, BrushColor("IndigoBrush")))
            {
                Report(spinner, $"wait: spinner {spinner.Bounds.Size} in {Describe(spinner.Foreground)}, not IconS in IndigoBrush");
            }
        }
    }

    // An empty state (EmptyState): a glyph, a title in app-heading type that is a heading to a
    // screen reader, at most one more sentence and at most one button, all inside their pane and clear of
    // the column heads of the grid under them.
    private void CheckEmptyStates()
    {
        _group = RuleGroup.Holds;
        foreach (var empty in Placed<StackPanel>().Where(c => c.Classes.Contains("empty")))
        {
            var parts = empty.Children.Where(c => c.IsVisible).ToList();
            if (parts is not [PathIcon { Data: not null }, TextBlock title, ..] || !title.Classes.Contains("title") || string.IsNullOrEmpty(title.Text)
                || parts.Skip(2).Count(c => c is TextBlock) > 1 || parts.Count(c => c is Button) > 1)
            {
                Report(empty, "empty state: not a glyph, a title, a sentence and at most one button");
                continue;
            }

            if (Math.Abs(title.FontSize - Token<double>("TypeAppHeadingSize")) > 0.01 || AutomationProperties.GetHeadingLevel(title) == 0)
            {
                Report(title, "empty state: its title is not a heading in TypeAppHeading");
            }

            // The panel cuts off what is outside its own bounds, which its pane limits.
            foreach (var part in parts.Where(part => part.Bounds.Top < -0.01 || part.Bounds.Bottom > empty.Bounds.Height + 0.01
                || part.Bounds.Left < -0.01 || part.Bounds.Right > empty.Bounds.Width + 0.01))
            {
                Report(part, "empty state: cut off by its pane");
            }

            var heads = Visible(empty.GetVisualParent()!).OfType<DataGridColumnHeader>().Select(BoundsInWindow).ToList();
            foreach (var part in parts.Where(part => heads.Any(head => head.Intersects(BoundsInWindow(part)))))
            {
                Report(part, "empty state: over the column heads");
            }

            Rect BoundsInWindow(Visual visual) => new Rect(visual.Bounds.Size).TransformToAABB(visual.TransformToVisual(_window)!.Value);
        }
    }

    // A dialog (Dialog): a SurfaceRaised panel with a 1px Line edge, RadiusL corners and
    // ShadowOverlay, in a window that draws nothing itself and has room for the shadow. Its
    // heading is the window's title in app-heading type, once.
    private void CheckDialog()
    {
        if (!_window.Classes.Contains("dialog"))
        {
            return;
        }

        _group = RuleGroup.Holds;
        if (Visible(_window).OfType<Border>().SingleOrDefault(IsDialogPanel) is not { } panel)
        {
            Report(_window, "dialog: no panel");
            return;
        }

        ExpectFill(panel, ThemeColor("SurfaceRaised"), "SurfaceRaised");
        ExpectEdge(panel, panel, ThemeColor("Line"), "Line");
        if (panel.CornerRadius != new CornerRadius(Radius("RadiusL")))
        {
            Report(panel, $"dialog: CornerRadius {panel.CornerRadius}, not RadiusL");
        }

        if (panel.BoxShadow.ToString() != Token<BoxShadows>("ShadowOverlay").ToString())
        {
            Report(panel, $"dialog: BoxShadow {panel.BoxShadow}, not ShadowOverlay");
        }

        if (!IsTransparent(_window.Background) || panel.GetVisualAncestors().Any(Draws)
            || Visible(_window).Any(v => v is Border { Name: "PART_TransparencyFallback" } && Draws(v)))
        {
            Report(_window, $"dialog: the window has a fill round the panel, {Describe(_window.Background)}");
        }

        var reach = Studio.Styles.SpacingResources.ShadowRoom(Application.Current!);
        var at = BoundsIn(panel, _window);
        if (at.Left < reach.Left || at.Top < reach.Top || _window.Bounds.Width - at.Right < reach.Right || _window.Bounds.Height - at.Bottom < reach.Bottom)
        {
            Report(panel, $"dialog: the panel at {at} leaves no room for its shadow");
        }

        var titles = Visible(panel).OfType<TextBlock>().Where(t => t.Text == _window.Title && t.FindAncestorOfType<Button>() is null).ToList();
        if (titles.Count != 1)
        {
            Report(panel, $"dialog: its title shows {titles.Count} times");
        }
        else if (Math.Abs(titles[0].FontSize - Token<double>("TypeAppHeadingSize")) > 0.01 || titles[0].FontWeight != Token<FontWeight>("TypeAppHeadingWeight"))
        {
            Report(titles[0], $"dialog: heading at {titles[0].FontSize}px {titles[0].FontWeight}, not TypeAppHeading");
        }
    }

    // App controls are ControlM tall, or ControlS in the dense rows of a list, tree or grid;
    // a square one, such as an icon button, as wide as it is tall.
    private void CheckHeight(Control control, bool square = false, string? height = null)
    {
        height ??= control.GetVisualAncestors().Any(a => a is ListBoxItem or TreeViewItem or DataGridRow) ? "ControlS" : "ControlM";
        double want = Token<double>(height);
        if (Math.Abs(control.Bounds.Height - want) > 0.5)
        {
            Report(control, $"{StateLabel}{control.Bounds.Height}px tall, not {height} {want}");
        }

        if (square && Math.Abs(control.Bounds.Width - control.Bounds.Height) > 0.5)
        {
            Report(control, $"{StateLabel}{control.Bounds.Width}px wide, not square");
        }
    }

    // The type of an app type style, such as TypeAppLabel: its size and weight, in Archivo.
    private void CheckType(TemplatedControl control, string style) =>
        CheckType(control, style + "Size", style + "Weight");

    private void CheckType(TemplatedControl control, string size, string weight)
    {
        if (control.FontWeight != Token<FontWeight>(weight))
        {
            Report(control, $"FontWeight {control.FontWeight}, not {weight} {Token<FontWeight>(weight)}");
        }

        if (Math.Abs(control.FontSize - Token<double>(size)) > 0.01)
        {
            Report(control, $"FontSize {control.FontSize}, not {size} {Token<double>(size)}");
        }

        if (!FontManager.Current.TryGetGlyphTypeface(new Typeface(control.FontFamily), out var face) || face.FamilyName != "Archivo")
        {
            Report(control, $"FontFamily {control.FontFamily}, not Archivo");
        }
    }

    // A control's corners for its role: its own CornerRadius, and that of the visual that draws
    // its fill when that covers the whole control.
    private void ExpectCorners(TemplatedControl control, string key, string role)
    {
        var want = new CornerRadius(Radius(key));
        if (control.CornerRadius != want)
        {
            Report(control, $"{role}: CornerRadius {control.CornerRadius}, not {key} {want.TopLeft}");
        }

        if (Chrome(control) is { } chrome && chrome != control
            && Math.Abs(chrome.Bounds.Width - control.Bounds.Width) < 0.5 && Math.Abs(chrome.Bounds.Height - control.Bounds.Height) < 0.5
            && RadiusOf(chrome) != want)
        {
            Report(chrome, $"{StateLabel}{role}: CornerRadius {RadiusOf(chrome)}, not {key} {want.TopLeft}");
        }
    }

    private void ExpectFill(Visual chrome, Color color, string name)
    {
        if (!IsColor(FillOf(chrome), color))
        {
            Report(chrome, $"{StateLabel}fill {Describe(FillOf(chrome))}, not {name}");
        }
    }

    // The edge may be drawn by the chrome, or by another visual of the same size in its place, such
    // as an outer edge Border around an inner fill Border, or the Border over a button's fill.
    private void ExpectEdge(Visual chrome, Visual root, Color color, string name)
    {
        if (!SameBounds(chrome, root).Any(v => EdgeOf(v) is { Brush: var brush, Thickness: var thickness }
            && thickness == new Thickness(1) && IsColor(brush, color)))
        {
            var (brush, thickness, _) = EdgeOf(chrome);
            Report(chrome, $"{StateLabel}edge {thickness} {Describe(brush)}, not 1px {name}");
        }
    }

    // The visuals that have the visual's size, from its outermost such ancestor up to the root down.
    private static IEnumerable<Visual> SameBounds(Visual visual, Visual root)
    {
        bool Same(Visual v) => Math.Abs(v.Bounds.Width - visual.Bounds.Width) < 0.5 && Math.Abs(v.Bounds.Height - visual.Bounds.Height) < 0.5;
        var outermost = visual.GetSelfAndVisualAncestors().TakeWhile(v => v != root.GetVisualParent()).Last(Same);
        return Visible(outermost).Where(Same);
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

    // The radius scale, from square to the largest corner.
    private static readonly string[] RadiusKeys = ["Radius0", "RadiusXs", "RadiusS", "RadiusM", "RadiusL"];

    private T Token<T>(string key) =>
        _window.TryFindResource(key, _window.ActualThemeVariant, out var value) && value is T token
            ? token
            : throw new InvalidOperationException($"The token {key} is missing or not a {typeof(T).Name}.");

    private double Radius(string key) => Token<CornerRadius>(key).TopLeft;

    private Color ThemeColor(string key) =>
        _window.TryFindResource(key, _window.ActualThemeVariant, out var value) && value is Color color
            ? color
            : throw new InvalidOperationException($"The theme colour {key} is missing.");

    // The colour of an opaque theme brush, such as IndigoBrush.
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
        if (_seen.Add($"{_group}: {violation}"))
        {
            _violations.Add(new StyleViolation(_group, violation));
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
        var classed = new[] { ThemeColor("InkMuted"), ThemeColor("SignalFail"), ThemeColor("SignalOk"), BrushColor("IndigoBrush") };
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

    // The toggles of the editor's search panel, found by their place in it.
    private static bool IsSearchPanelButton(Control button) =>
        button.FindAncestorOfType<AvaloniaEdit.Search.SearchPanel>() is not null;

    // A segmented switch, which has rules of its own (CheckSegments), rather than a row of tabs.
    private static bool IsSegmented(TabStrip strip) => strip.Classes.Contains("segmented");

    private static bool IsCompletionItem(Control control) =>
        control is ListBoxItem && control.FindAncestorOfType<AvaloniaEdit.CodeCompletion.CompletionList>() is not null;

    private static bool IsSquare(Rect bounds) => bounds.Width > 0 && Math.Abs(bounds.Width - bounds.Height) < 0.5;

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
