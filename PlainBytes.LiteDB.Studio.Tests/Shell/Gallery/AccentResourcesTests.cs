using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Styling;
using AwesomeAssertions;
using PlainBytes.LiteDB.Studio.Styles;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Shell.Gallery;

public class AccentResourcesTests
{
    // On the UI thread: touching Avalonia objects from a pool thread can start the compositor there.
    [AvaloniaFact]
    public void Throws_when_the_indigo_token_is_missing()
    {
        var resources = new ResourceDictionary();
        resources.ThemeDictionaries[ThemeVariant.Light] = new ResourceDictionary { ["Ink"] = Colors.Black };
        resources.ThemeDictionaries[ThemeVariant.Dark] = new ResourceDictionary { ["Ink"] = Colors.White };

        var add = () => AccentResources.AddTo(resources);

        add.Should().Throw<InvalidOperationException>().WithMessage("*Indigo*");
    }
}
