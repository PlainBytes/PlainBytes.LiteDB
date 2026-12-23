using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;

namespace PlainBytes.LiteDB.Studio.Styles;

/// <summary>
/// Builds the Thickness resources that Controls.axaml uses from the Space tokens of PlainBytesTheme,
/// since XAML can't compose a Thickness from double resources.
/// </summary>
public static class SpacingResources
{
    /// <summary>Adds the resources to the application, once its styles have loaded the tokens.</summary>
    public static void AddTo(Application app)
    {
        ArgumentNullException.ThrowIfNull(app);
        var resources = app.Resources;

        double Token(string key) =>
            app.TryGetResource(key, null, out var value) && value is double size
                ? size
                : throw new InvalidOperationException($"The style token {key} is missing.");

        var space1 = Token("Space1");
        var space2 = Token("Space2");
        var space3 = Token("Space3");
        var space4 = Token("Space4");
        var space6 = Token("Space6");
        var focus = Token("FocusWidth");
        var radiusM = app.TryGetResource("RadiusM", null, out var radius) && radius is CornerRadius corners
            ? corners.TopLeft
            : throw new InvalidOperationException("The style token RadiusM is missing.");

        resources["PanelHeaderPadding"] = new Thickness(space3, space2);
        // The AppButton component's padding: none above and below, Space3 at the sides. It reuses
        // Fluent's own key, so Fluent controls that read ButtonPadding get it too.
        resources["ButtonPadding"] = new Thickness(space3, 0);
        resources["TabPadding"] = new Thickness(space3, 0, space1, 0);
        resources["DialogPadding"] = new Thickness(space6);
        resources["DialogSectionMargin"] = new Thickness(0, 0, 0, space6);
        resources["DialogDividerMargin"] = new Thickness(space6, 0);
        resources["InlineButtonMargin"] = new Thickness(space2, 0, 0, 0);
        resources["SegmentPadding"] = new Thickness(space3, space1);
        // A segmented switch's option (pb-seg__opt): 10px at the sides, centred in its 24px.
        resources["SegmentOptionPadding"] = new Thickness(10, 0);
        // The track's outer corners, on its first and its last segment.
        resources["SegmentTrackFirstCorners"] = new CornerRadius(radiusM, 0, 0, radiusM);
        resources["SegmentTrackLastCorners"] = new CornerRadius(0, radiusM, radiusM, 0);
        resources["BannerPadding"] = new Thickness(space4, space2);
        resources["BannerLabelMargin"] = new Thickness(0, 0, space3, 0);
        resources["OptionMargin"] = new Thickness(0, 0, space4, 0);
        resources["ToolbarPadding"] = new Thickness(space3, space2);
        resources["ToolbarItemMargin"] = new Thickness(0, 0, space3, 0);
        resources["ListRowPadding"] = new Thickness(space3, space2);
        resources["JsonEntryPadding"] = new Thickness(space3, space2);
        // A results grid's header and cells share it, so a cell's text lines up under its header
        // and never meets the next column's.
        resources["GridCellPadding"] = new Thickness(space3, 0);
        resources["MessagePadding"] = new Thickness(space4, space3);
        // Fluent's own padding keys for popup panels, so menus, tooltips and drop-downs take
        // theirs from the tokens: Space1 round the rows of a menu and of every floating list
        // (Menu's 4px inset), Space2 by Space1 around a tooltip's text and Space3 around a
        // flyout's content. The scrollers and margins inside add nothing to the inset.
        resources["MenuFlyoutPresenterThemePadding"] = new Thickness(space1);
        resources["MenuFlyoutScrollerMargin"] = new Thickness(0);
        // A menu row (pb-menu__item): 10px at the sides, centred in its ControlM height.
        resources["MenuFlyoutItemThemePaddingNarrow"] = new Thickness(10, 0);
        resources["ComboBoxDropdownBorderPadding"] = new Thickness(space1);
        resources["ComboBoxDropdownContentMargin"] = new Thickness(0);
        resources["AutoCompleteListPadding"] = new Thickness(space1);
        resources["AutoCompleteListMargin"] = new Thickness(0);
        resources["ToolTipBorderThemePadding"] = new Thickness(space2, space1);
        resources["FlyoutContentThemePadding"] = new Thickness(space3);
        resources["FocusRingThickness"] = new Thickness(focus);
        // The ring sits FocusWidth out from the control: its offset plus its own width.
        resources["FocusRingMargin"] = new Thickness(-2 * focus);
        // An input's padding (Field's pb-input): 5px above and below, 10px at the sides.
        resources["TextControlThemePadding"] = new Thickness(10, 5);
        // A select's, the same; Fluent's drop-down glyph has a column of its own at the right.
        resources["ComboBoxPadding"] = new Thickness(10, 5, 0, 5);

        // The transparent margin that shows a floating list's shadow in its popup's own window. The
        // margin takes the pointer, so there is none above, where it would cover what the list
        // opens from. PlainBytesTheme gives its own panels theirs.
        var room = ShadowRoom(app);
        resources["OverlayShadowRoomBelow"] = new Thickness(room.Left, 0, room.Right, room.Bottom);
    }

    /// <summary>
    /// How far ShadowOverlay reaches past a panel on each side: its blur less its spread, moved
    /// by its offset. The shadow's shape is the same in both themes; only its colour differs.
    /// </summary>
    public static Thickness ShadowRoom(Application app)
    {
        if (!app.TryGetResource("ShadowOverlay", ThemeVariant.Light, out var value) || value is not BoxShadows { Count: > 0 } shadows)
        {
            throw new InvalidOperationException("The style token ShadowOverlay is missing.");
        }

        double left = 0, top = 0, right = 0, bottom = 0;
        foreach (var shadow in shadows)
        {
            double reach = Math.Max(0, shadow.Blur + shadow.Spread);
            left = Math.Max(left, reach - shadow.OffsetX);
            top = Math.Max(top, reach - shadow.OffsetY);
            right = Math.Max(right, reach + shadow.OffsetX);
            bottom = Math.Max(bottom, reach + shadow.OffsetY);
        }

        return new Thickness(Math.Ceiling(left), Math.Ceiling(top), Math.Ceiling(right), Math.Ceiling(bottom));
    }
}
