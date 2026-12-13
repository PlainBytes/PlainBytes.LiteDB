using Avalonia;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using AwesomeAssertions;
using PlainBytes.LiteDB.Studio.Features;
using PlainBytes.LiteDB.Studio.Features.SqlEditor;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Features.SqlEditor;

public sealed class SqlEditorRegistrationTests
{
    [Fact]
    public void It_is_registered_with_the_features()
    {
        FeatureRegistrations.All.Should().ContainSingle(feature => feature is SqlEditorFeature);
    }

    [Fact]
    public void The_query_menu_comes_after_view()
    {
        StudioRegistry.MenuOrder.Should().Equal("File", "Edit", "View", "Query", "Tools", "Help");
    }

    [AvaloniaFact]
    public void The_file_menu_opens_and_saves_scripts_with_the_platforms_command_modifier()
    {
        var command = Application.Current!.PlatformSettings!.HotkeyConfiguration.CommandModifiers;
        var registry = new StudioRegistry([new SqlEditorFeature(null)]);

        var scripts = registry.Menus.Where(menu => menu.Group == SqlEditorFeature.ScriptGroup).ToList();
        scripts.Select(menu => (menu.Menu, menu.Header)).Should().Equal(
            ("File", "Open script…"),
            ("File", "Save script"),
            ("File", "Save script as…"));
        scripts[0].Gesture.Should().BeNull("Open script has no shortcut");
        scripts[1].Gesture.Should().Be(new KeyGesture(Key.S, command));
        scripts[2].Gesture.Should().Be(new KeyGesture(Key.S, command | KeyModifiers.Shift));
    }

    [AvaloniaFact]
    public void No_two_features_share_a_shortcut()
    {
        // The registry throws on a gesture registered twice.
        var registry = new StudioRegistry(FeatureRegistrations.All);

        var gestures = registry.Menus.Where(menu => menu.Gesture is not null).Select(menu => menu.Gesture!).ToList();
        gestures.Should().Contain([SqlEditorFeature.SaveGesture, SqlEditorFeature.SaveAsGesture]);
        gestures.Should().OnlyHaveUniqueItems();
    }
}
