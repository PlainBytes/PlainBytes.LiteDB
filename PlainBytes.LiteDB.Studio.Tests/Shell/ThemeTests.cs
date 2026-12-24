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
        { "Light", "SurfaceSunkenBrush", "#F5F5F6" },
        { "Light", "InkBrush", "#18181B" },
        { "Light", "InkMutedBrush", "#5F5F67" },
        { "Light", "LineBrush", "#E4E4E7" },
        { "Light", "LineStrongBrush", "#8A8A93" },
        { "Light", "IndigoBrush", "#4F46D8" },
        { "Light", "OnIndigoBrush", "#FFFFFF" },
        { "Light", "ButtonPrimaryHoverBrush", "#4641BB" },
        { "Light", "SurfaceHoverBrush", "#F0F0F2" },
        { "Light", "SurfaceSelectedBrush", "#EBEBF3" },
        { "Light", "SignalFailBrush", "#C03A2B" },
        { "Dark", "SurfaceBrush", "#18181B" },
        { "Dark", "SurfaceSunkenBrush", "#1F1F23" },
        { "Dark", "InkBrush", "#EDEDEF" },
        { "Dark", "InkMutedBrush", "#A1A1AA" },
        { "Dark", "LineBrush", "#2E2E33" },
        { "Dark", "LineStrongBrush", "#6C6C75" },
        { "Dark", "IndigoBrush", "#9B95F7" },
        { "Dark", "OnIndigoBrush", "#18181B" },
        { "Dark", "ButtonPrimaryHoverBrush", "#A6A2F7" },
        { "Dark", "SurfaceHoverBrush", "#27272C" },
        { "Dark", "SurfaceSelectedBrush", "#2B2A36" },
        { "Dark", "SignalFailBrush", "#F2826F" },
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
    [InlineData("Light", "#FFFFFF", "#18181B")]
    [InlineData("Dark", "#18181B", "#EDEDEF")]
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
    public void Fonts_resolve_to_the_packages_files(string key, string family)
    {
        Application.Current!.TryGetResource(key, null, out var value).Should().BeTrue();
        var fontFamily = value.Should().BeOfType<FontFamily>().Subject;

        fontFamily.Key.Should().NotBeNull();
        fontFamily.Key!.Source.ToString().Should().Contain("avares://PlainBytes.Ui.Avalonia/Assets/Fonts");
        FontManager.Current.TryGetGlyphTypeface(new Typeface(fontFamily), out var glyphTypeface).Should().BeTrue();
        glyphTypeface!.FamilyName.Should().Be(family);
    }

    // The package ships Archivo in 400 to 700 and JetBrains Mono in 400 and 500.
    [AvaloniaTheory]
    [InlineData("FontSans", 400, 400)]
    [InlineData("FontSans", 500, 500)]
    [InlineData("FontSans", 600, 600)]
    [InlineData("FontSans", 650, 700)]
    [InlineData("FontSans", 700, 700)]
    [InlineData("FontMono", 400, 400)]
    [InlineData("FontMono", 500, 500)]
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
