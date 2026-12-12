using AwesomeAssertions;
using PlainBytes.LiteDB.Studio.Services;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Services;

public class DatabaseOpenExceptionTests
{
    private static readonly ConnectionOptions Options = new("/data/app.db");

    [Fact]
    public void An_IO_error_says_the_file_may_be_in_use()
    {
        var error = DatabaseOpenException.From(new IOException("sharing violation"), Options);

        error.Error.Should().Be(DatabaseOpenError.FileInUse);
        error.Message.Should().Contain("another program");
        error.InnerException.Should().BeOfType<IOException>();
    }

    [Fact]
    public void An_already_open_datafile_says_the_file_is_in_use()
    {
        var error = DatabaseOpenException.From(new LiteException(LiteException.ALREADY_OPEN_DATAFILE, "open"), Options);

        error.Error.Should().Be(DatabaseOpenError.FileInUse);
    }

    [Fact]
    public void An_unknown_collation_is_an_invalid_option()
    {
        var error = DatabaseOpenException.From(new System.Globalization.CultureNotFoundException("bad culture"), Options);

        error.Error.Should().Be(DatabaseOpenError.InvalidOption);
    }

    [Fact]
    public void An_unknown_error_keeps_the_engine_message()
    {
        var error = DatabaseOpenException.From(new LiteException(LiteException.LOCK_TIMEOUT, "Timeout."), Options);

        error.Error.Should().Be(DatabaseOpenError.Unknown);
        error.Message.Should().Be("Timeout.");
        error.Filename.Should().Be("/data/app.db");
    }
}
