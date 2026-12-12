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
        var focus = Token("FocusWidth");

        resources["PanelHeaderPadding"] = new Thickness(space3, space2);
        resources["IconButtonPadding"] = new Thickness(space1);
        resources["TabPadding"] = new Thickness(space3, 0, space1, 0);
        resources["FocusRingThickness"] = new Thickness(focus);
        // The ring sits FocusWidth out from the control: its offset plus its own width.
        resources["FocusRingMargin"] = new Thickness(-2 * focus);
    }
}
