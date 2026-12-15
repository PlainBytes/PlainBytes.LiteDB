using AwesomeAssertions;
using PlainBytes.LiteDB.Studio.Features;
using PlainBytes.LiteDB.Studio.Features.ImportExport;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Features.ImportExport;

public sealed class ImportExportRegistrationTests
{
    [Fact]
    public void It_is_registered_with_the_features()
    {
        FeatureRegistrations.All.Should().ContainSingle(feature => feature is ImportExportFeature);
    }
}
