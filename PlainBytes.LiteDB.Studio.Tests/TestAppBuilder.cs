using Avalonia;
using Avalonia.Headless;
using PlainBytes.LiteDB.Studio.Tests;

[assembly: AvaloniaTestApplication(typeof(TestAppBuilder))]

namespace PlainBytes.LiteDB.Studio.Tests;

public static class TestAppBuilder
{
    // Skia, not the headless drawing stub, so the bundled fonts load as they do in the app.
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UseSkia()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
            // Spinners stand still, so a frame doesn't depend on when it is drawn.
            .AfterSetup(builder => builder.Instance!.Resources["ReduceMotion"] = true);
}
