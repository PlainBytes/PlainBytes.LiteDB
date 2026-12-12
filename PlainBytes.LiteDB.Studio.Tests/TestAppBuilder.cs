using Avalonia;
using Avalonia.Headless;
using PlainBytes.LiteDB.Studio.Tests;

[assembly: AvaloniaTestApplication(typeof(TestAppBuilder))]

namespace PlainBytes.LiteDB.Studio.Tests;

public static class TestAppBuilder
{
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions());
}
