using Avalonia.Headless.XUnit;
using AwesomeAssertions;

namespace PlainBytes.LiteDB.Studio.Tests.Shell;

public class MainWindowSmokeTests
{
    [AvaloniaFact]
    public void MainWindow_shows_headless()
    {
        var window = new MainWindow();

        window.Show();

        window.IsVisible.Should().BeTrue();
        window.Title.Should().Be("PlainBytes LiteDB Studio");
    }
}
