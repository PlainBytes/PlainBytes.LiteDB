using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;

namespace PlainBytes.LiteDB.Studio.Styles;

/// <summary>
/// Builds the Thickness resources that Controls.axaml uses from the vendored Space tokens,
/// since XAML can't compose a Thickness from double resources.
/// </summary>
public static class SpacingResources
{
    public static void AddTo(IResourceDictionary resources)
    {
        ArgumentNullException.ThrowIfNull(resources);

        double Token(string key) =>
            resources.TryGetResource(key, null, out var value) && value is double size
                ? size
                : throw new InvalidOperationException($"The style token {key} is missing.");

        var space1 = Token("Space1");
        var space2 = Token("Space2");
        var space3 = Token("Space3");
        var space4 = Token("Space4");
        var space6 = Token("Space6");
        var focus = Token("FocusWidth");
        var hairline = Token("Hairline");
        var radiusM = resources.TryGetResource("RadiusM", null, out var radius) && radius is CornerRadius corners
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
        // An input's ring hugs its edge (Field): offset 0, so only its own width out.
        resources["FocusRingHugMargin"] = new Thickness(-focus);
        // An input's padding (Field's pb-input): 5px above and below, 10px at the sides.
        resources["TextControlThemePadding"] = new Thickness(10, 5);
        // A select's, the same; Fluent's drop-down glyph has a column of its own at the right.
        resources["ComboBoxPadding"] = new Thickness(10, 5, 0, 5);

        AddShadowRoom(resources, space1, hairline);
    }

    /// <summary>
    /// On the desktop a popup is a transparent window of its own, as big as its content, so a
    /// panel's ShadowOverlay would be cut off at the panel's edge. A floating panel stands in a
    /// transparent margin as wide as the shadow reaches past it, and Avalonia places a popup by
    /// its child's edges inside that margin, so the panel stays where Fluent places it. The
    /// margin is part of the popup's window and takes the pointer, so it never covers what the
    /// panel opens from: a tooltip has room on every side (<c>OverlayShadowRoom</c>); a panel
    /// that opens below its owner or the pointer, such as a drop-down, a menu or the completion
    /// list, none above (<c>OverlayShadowRoomBelow</c>), where its shadow is faint; and a
    /// submenu, beside the row that opened it, none on the left either
    /// (<c>SubmenuShadowRoom</c>). A press in the margin closes the popup (PopupMarginDismiss).
    /// A submenu's panel meets its parent's, overlapping it by the inset, with its first row
    /// level with the row that opened it.
    /// </summary>
    private static void AddShadowRoom(IResourceDictionary resources, double space1, double hairline)
    {
        var room = ShadowRoom(resources);
        resources["OverlayShadowRoom"] = room;
        resources["OverlayShadowRoomBelow"] = new Thickness(room.Left, 0, room.Right, room.Bottom);
        resources["SubmenuShadowRoom"] = new Thickness(0, 0, room.Right, room.Bottom);
        // Fluent's key for the submenu's horizontal offset, from the row's right edge.
        resources["MenuFlyoutSubItemPopupHorizontalOffset"] = hairline;
        resources["SubmenuVerticalOffset"] = -(space1 + hairline);
    }

    /// <summary>
    /// How far ShadowOverlay reaches past a panel on each side: its blur less its spread, moved
    /// by its offset. The shadow's shape is the same in both themes; only its colour differs.
    /// </summary>
    public static Thickness ShadowRoom(IResourceDictionary resources)
    {
        if (!resources.TryGetResource("ShadowOverlay", ThemeVariant.Light, out var value) || value is not BoxShadows { Count: > 0 } shadows)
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
