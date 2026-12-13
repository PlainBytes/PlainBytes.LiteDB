using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AwesomeAssertions;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Shell.Gallery;

/// <summary>
/// Renders each family of controls the Studio uses, in light and dark, and audits it against the
/// style rules. Set STUDIO_GALLERY_DIR to a folder to keep each window's frame as a PNG there.
/// </summary>
public class ControlGalleryTests(ITestOutputHelper output)
{
    /// <summary>
    /// The families not restyled yet. Each still breaks a rule, and the test fails once it
    /// doesn't, so it moves out of this set with the change that restyles it.
    /// </summary>
    private static readonly HashSet<GalleryFamily> Pending =
    [
        GalleryFamily.Choices,
        GalleryFamily.Lists,
        GalleryFamily.Popups,
        GalleryFamily.ScrollBars,
        GalleryFamily.Splitters,
    ];

    public static TheoryData<GalleryFamily, string> Families()
    {
        var data = new TheoryData<GalleryFamily, string>();
        foreach (var family in Enum.GetValues<GalleryFamily>())
        {
            data.Add(family, "Light");
            data.Add(family, "Dark");
        }

        return data;
    }

    [AvaloniaTheory]
    [MemberData(nameof(Families))]
    public void Each_family_follows_the_style_rules(GalleryFamily family, string theme)
    {
        var gallery = ControlGallery.For(family);
        var window = new Window
        {
            Width = 1000,
            Height = 720,
            RequestedThemeVariant = theme == "Dark" ? ThemeVariant.Dark : ThemeVariant.Light,
            Content = gallery.Content,
        };
        GalleryStage? open = null;
        try
        {
            window.Show();
            Settle();
            var audit = new StyleAudit(gallery, window);
            foreach (var stage in gallery.Stages)
            {
                open = stage;
                stage.Open();
                Settle();
                var frame = window.CaptureRenderedFrame();
                Save(frame, family, theme, stage == gallery.Stages[0] ? null : stage.Name);
                audit.Check(stage);
                stage.Close();
                open = null;
                Settle();
            }

            var violations = audit.Finish();
            output.WriteLine($"{family} {theme}: {violations.Count} violations");
            foreach (var violation in violations)
            {
                output.WriteLine(violation);
            }

            if (Pending.Contains(family))
            {
                violations.Should().NotBeEmpty("restyled: remove it from Pending");
            }
            else
            {
                violations.Should().BeEmpty();
            }
        }
        finally
        {
            open?.Close();
            window.Close();
        }
    }

    // Headless windows embed their popups in the overlay layer, so the audit walks them and the
    // frame shows them.
    [AvaloniaFact]
    public void Popups_open_in_the_window_overlay_layer()
    {
        var gallery = ControlGallery.For(GalleryFamily.Popups);
        var window = new Window { Width = 1000, Height = 720, Content = gallery.Content };
        GalleryStage? open = null;
        try
        {
            window.Show();
            Settle();
            foreach (var stage in gallery.Stages)
            {
                open = stage;
                stage.Open();
                Settle();
                foreach (var popup in stage.Popups)
                {
                    var root = popup.Root();
                    root.Should().NotBeNull($"the {popup.Name} is open");
                    TopLevel.GetTopLevel(root).Should().BeSameAs(window, $"the {popup.Name} is in the window's tree, so in its frame");
                    root!.IsEffectivelyVisible.Should().BeTrue($"the {popup.Name} shows");
                }

                stage.Close();
                open = null;
            }
        }
        finally
        {
            open?.Close();
            window.Close();
        }
    }

    // Keeps the frame as a PNG when STUDIO_GALLERY_DIR names a folder.
    private static void Save(Bitmap? frame, GalleryFamily family, string theme, string? stage)
    {
        if (Environment.GetEnvironmentVariable("STUDIO_GALLERY_DIR") is not { Length: > 0 } folder || frame is null)
        {
            return;
        }

        Directory.CreateDirectory(folder);
        var name = $"gallery-{family.ToString().ToLowerInvariant()}-{theme.ToLowerInvariant()}{(stage is null ? string.Empty : "-" + stage)}.png";
        frame.Save(Path.Combine(folder, name), new PngBitmapEncoderOptions());
    }

    private static void Settle()
    {
        for (int i = 0; i < 5; i++)
        {
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        }
    }
}
