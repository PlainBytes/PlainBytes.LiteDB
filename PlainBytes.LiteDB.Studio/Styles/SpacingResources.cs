using Avalonia;
using Avalonia.Controls;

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
        // theirs from the tokens: Space1 above and below a list of items, Space2 by Space1 around
        // a tooltip's text and Space3 around a flyout's content.
        resources["MenuFlyoutPresenterThemePadding"] = new Thickness(0, space1);
        resources["ComboBoxDropdownBorderPadding"] = new Thickness(0, space1);
        resources["AutoCompleteListPadding"] = new Thickness(0, space1);
        resources["ToolTipBorderThemePadding"] = new Thickness(space2, space1);
        resources["FlyoutContentThemePadding"] = new Thickness(space3);
        resources["FocusRingThickness"] = new Thickness(focus);
        // The ring sits FocusWidth out from the control: its offset plus its own width.
        resources["FocusRingMargin"] = new Thickness(-2 * focus);
    }
}
