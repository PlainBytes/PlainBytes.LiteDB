using Xunit;

namespace PlainBytes.LiteDB.Tests.Utils;

public class Ensure_Tests
{
    [Fact]
    public void Ensure_With_Arguments_Throws_Formatted_Message()
    {
        // regression: the format string was thrown instead of the formatted message
        var ex = Assert.Throws<LiteException>(() => Constants.ENSURE(false, "value {0} in page {1}", 42, "p7"));

        Assert.Equal(LiteException.INVALID_DATAFILE_STATE, ex.ErrorCode);
        Assert.Equal("value 42 in page p7", ex.Message);
    }

    [Fact]
    public void Ensure_With_Arguments_Does_Not_Throw_When_True()
    {
        Constants.ENSURE(true, "value {0}", 1);
        Constants.ENSURE(true, "value {0} {1} {2}", 1, 2L, "x");
    }
}
