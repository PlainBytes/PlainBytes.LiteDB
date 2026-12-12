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
}
