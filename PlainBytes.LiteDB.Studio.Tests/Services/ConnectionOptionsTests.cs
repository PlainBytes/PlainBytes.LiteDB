using AwesomeAssertions;
using PlainBytes.LiteDB.Studio.Services;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Services;

public class ConnectionOptionsTests
{
    private static readonly ConnectionOptions Everything = new("/data/app.db")
    {
        Password = "s3cret",
        ReadOnly = true,
        Connection = ConnectionType.Shared,
        Collation = "en-US/IgnoreCase",
        Upgrade = true,
        InitialSize = 8192 * 4,
        AutoRebuild = true,
    };

    [Fact]
    public void Every_option_reaches_the_connection_string()
    {
        var connectionString = Everything.ToConnectionString();

        connectionString.Filename.Should().Be("/data/app.db");
        connectionString.Password.Should().Be("s3cret");
        connectionString.ReadOnly.Should().BeTrue();
        connectionString.Connection.Should().Be(ConnectionType.Shared);
        connectionString.Collation.ToString().Should().Be("en-US/IgnoreCase");
        connectionString.Upgrade.Should().BeTrue();
        connectionString.InitialSize.Should().Be(8192 * 4);
        connectionString.AutoRebuild.Should().BeTrue();
    }

    [Fact]
    public void Defaults_leave_the_engine_defaults()
    {
        var connectionString = new ConnectionOptions("/data/app.db") { Password = "" }.ToConnectionString();

        connectionString.Password.Should().BeNull();
        connectionString.Collation.Should().BeNull();
        connectionString.Connection.Should().Be(ConnectionType.Direct);
        connectionString.ReadOnly.Should().BeFalse();
    }

    [Fact]
    public void WithoutPassword_keeps_every_other_option()
    {
        var stored = Everything.WithoutPassword();

        stored.Password.Should().BeNull();
        stored.HasPassword.Should().BeFalse();
        stored.Should().Be(Everything with { Password = null });
    }

    [Fact]
    public void ToString_never_shows_the_password()
    {
        Everything.ToString().Should().NotContain("s3cret").And.Contain("/data/app.db");
    }
}
