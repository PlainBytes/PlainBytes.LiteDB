using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using Avalonia.Styling;
using AwesomeAssertions;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Shell;

public class ThemeTests
{
    public static TheoryData<string, string, string> Brushes => new()
    {
        { "Light", "SurfaceBrush", "#FFFFFF" },
        { "Light", "SurfaceSunkenBrush", "#F4F3F8" },
        { "Light", "InkBrush", "#14121F" },
        { "Light", "InkMutedBrush", "#5C5970" },
        { "Light", "LineBrush", "#DEDCEA" },
        { "Light", "LineStrongBrush", "#8B88A3" },
        { "Light", "IndigoBrush", "#5039F2" },
        { "Light", "OnIndigoBrush", "#FFFFFF" },
        { "Light", "SignalFailBrush", "#B4380A" },
        { "Dark", "SurfaceBrush", "#0F0E17" },
        { "Dark", "SurfaceSunkenBrush", "#191826" },
        { "Dark", "InkBrush", "#ECE9F7" },
        { "Dark", "InkMutedBrush", "#A7A3BF" },
        { "Dark", "LineBrush", "#2C2A42" },
        { "Dark", "LineStrongBrush", "#6E6A8A" },
        { "Dark", "IndigoBrush", "#8C7DFF" },
        { "Dark", "OnIndigoBrush", "#0F0E17" },
        { "Dark", "SignalFailBrush", "#FF8A5C" },
    };

    [AvaloniaTheory]
    [MemberData(nameof(Brushes))]
    public void Brushes_resolve_under_each_theme_variant(string variant, string key, string expected)
    {
        var border = new Border();
        border[!Border.BackgroundProperty] = new DynamicResourceExtension(key);
        var window = new Window { RequestedThemeVariant = Variant(variant), Content = border };

        window.Show();
        try
        {
            border.Background.Should().BeAssignableTo<ISolidColorBrush>()
                .Which.Color.Should().Be(Color.Parse(expected));
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaTheory]
    [InlineData("Light", "#FFFFFF", "#14121F")]
    [InlineData("Dark", "#0F0E17", "#ECE9F7")]
    public void The_main_window_uses_surface_and_ink(string variant, string surface, string ink)
    {
        var window = new MainWindow { RequestedThemeVariant = Variant(variant) };

        window.Show();
        try
        {
            window.Background.Should().BeAssignableTo<ISolidColorBrush>()
                .Which.Color.Should().Be(Color.Parse(surface));
            window.Foreground.Should().BeAssignableTo<ISolidColorBrush>()
                .Which.Color.Should().Be(Color.Parse(ink));
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void The_theme_follows_the_os()
    {
        Application.Current!.RequestedThemeVariant.Should().Be(ThemeVariant.Default);
    }

    [AvaloniaTheory]
    [InlineData("FontSans", "Archivo")]
    [InlineData("FontMono", "JetBrains Mono")]
    public void Fonts_resolve_to_the_bundled_files(string key, string family)
    {
        Application.Current!.TryGetResource(key, null, out var value).Should().BeTrue();
        var fontFamily = value.Should().BeOfType<FontFamily>().Subject;

        fontFamily.Key.Should().NotBeNull();
        fontFamily.Key!.Source.ToString().Should().StartWith("avares://PlainBytes.LiteDB.Studio/Assets/Fonts");
        FontManager.Current.TryGetGlyphTypeface(new Typeface(fontFamily), out var glyphTypeface).Should().BeTrue();
        glyphTypeface!.FamilyName.Should().Be(family);
    }

    // Archivo ships 400 to 700; JetBrains Mono ships 400 only, because the upstream static
    // Medium file has weight class 436, which Avalonia doesn't select for 500.
    [AvaloniaTheory]
    [InlineData("FontSans", 400, 400)]
    [InlineData("FontSans", 500, 500)]
    [InlineData("FontSans", 600, 600)]
    [InlineData("FontSans", 650, 700)]
    [InlineData("FontSans", 700, 700)]
    [InlineData("FontMono", 400, 400)]
    [InlineData("FontMono", 500, 400)]
    public void Each_token_weight_selects_a_real_face(string key, int weight, int face)
    {
        Application.Current!.TryGetResource(key, null, out var value).Should().BeTrue();
        var typeface = new Typeface((FontFamily)value!, FontStyle.Normal, (FontWeight)weight);

        FontManager.Current.TryGetGlyphTypeface(typeface, out var glyphTypeface).Should().BeTrue();

        glyphTypeface!.Weight.Should().Be((FontWeight)face);
        glyphTypeface.FontSimulations.Should().Be(FontSimulations.None);
    }

    [AvaloniaFact]
    public void The_main_window_sets_its_text_in_archivo()
    {
        var window = new MainWindow();

        window.Show();
        try
        {
            FontManager.Current.TryGetGlyphTypeface(new Typeface(window.FontFamily), out var glyphTypeface).Should().BeTrue();
            glyphTypeface!.FamilyName.Should().Be("Archivo");
        }
        finally
        {
            window.Close();
        }
    }

    private static ThemeVariant Variant(string name) => name == "Dark" ? ThemeVariant.Dark : ThemeVariant.Light;
}
