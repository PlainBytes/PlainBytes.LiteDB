using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;

namespace PlainBytes.LiteDB.Studio.Styles;

/// <summary>
/// Points Fluent's accent colours at the vendored Indigo token, so the controls that draw in the
/// accent draw in indigo rather than the Fluent blues.
/// </summary>
public static class AccentResources
{
    private static readonly string[] AccentKeys =
    [
        "SystemAccentColor",
        "SystemAccentColorLight1",
        "SystemAccentColorLight2",
        "SystemAccentColorLight3",
        "SystemAccentColorDark1",
        "SystemAccentColorDark2",
        "SystemAccentColorDark3",
    ];

    public static void AddTo(IResourceDictionary resources)
    {
        ArgumentNullException.ThrowIfNull(resources);

        Color Token(string key, ThemeVariant variant) =>
            resources.TryGetResource(key, variant, out var value) && value is Color color
                ? color
                : throw new InvalidOperationException($"The style token {key} is missing from the {variant} theme.");

        var light = Token("Indigo", ThemeVariant.Light);
        var dark = Token("Indigo", ThemeVariant.Dark);

        // Fluent's light-mode controls don't see keys under Light, so light goes under Default.
        Write(resources, ThemeVariant.Default, light);
        Write(resources, ThemeVariant.Dark, dark);
    }

    private static void Write(IResourceDictionary resources, ThemeVariant variant, Color accent)
    {
        if (!resources.ThemeDictionaries.TryGetValue(variant, out var provider)
            || provider is not IResourceDictionary dictionary)
        {
            var created = new ResourceDictionary();
            resources.ThemeDictionaries[variant] = created;
            dictionary = created;
        }

        foreach (var key in AccentKeys)
        {
            dictionary[key] = accent;
        }
    }
}
