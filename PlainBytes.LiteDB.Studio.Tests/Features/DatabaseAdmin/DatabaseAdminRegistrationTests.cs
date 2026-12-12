using AwesomeAssertions;
using PlainBytes.LiteDB.Studio.Features;
using PlainBytes.LiteDB.Studio.Features.DatabaseAdmin;
using PlainBytes.LiteDB.Studio.Features.SystemCollections;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Features.DatabaseAdmin;

public sealed class DatabaseAdminRegistrationTests
{
    [Fact]
    public void The_database_admin_feature_is_registered()
    {
        FeatureRegistrations.All.Should().ContainSingle(feature => feature is DatabaseAdminFeature);
    }

    [Fact]
    public void The_system_collections_feature_is_registered()
    {
        FeatureRegistrations.All.Should().ContainSingle(feature => feature is SystemCollectionsFeature);
    }
}
