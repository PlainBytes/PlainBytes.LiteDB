using System;
using System.Linq;
using System.Text;
using PlainBytes.LiteDB.Engine;
using Xunit;

namespace PlainBytes.LiteDB.Tests.Utils;

public class KeyStringCache_Tests
{
    [Fact]
    public void Returns_Same_Content_And_Shares_Instances()
    {
        var bytes = Encoding.UTF8.GetBytes("customerName");

        var a = KeyStringCache.GetString(bytes);
        var b = KeyStringCache.GetString(bytes);

        Assert.Equal("customerName", a);
        Assert.Same(a, b);
    }

    [Fact]
    public void Different_Keys_Never_Mixed_Up_Even_When_Slots_Collide()
    {
        // far more keys than slots: every lookup must still return exactly its own key
        var keys = Enumerable.Range(0, 5000).Select(i => "key_" + i + "_Árvíz").ToArray();

        for (var round = 0; round < 3; round++)
        {
            foreach (var key in keys)
            {
                Assert.Equal(key, KeyStringCache.GetString(Encoding.UTF8.GetBytes(key)));
            }
        }
    }

    [Fact]
    public void Invalid_Utf8_Always_Throws_And_Is_Not_Cached()
    {
        var invalid = new byte[] { (byte)'a', 0xC3 }; // truncated 2-byte sequence

        Assert.ThrowsAny<ArgumentException>(() => KeyStringCache.GetString(invalid));
        Assert.ThrowsAny<ArgumentException>(() => KeyStringCache.GetString(invalid));
    }

    [Fact]
    public void Long_And_Empty_Keys()
    {
        var longKey = new string('x', 200);

        Assert.Equal(longKey, KeyStringCache.GetString(Encoding.UTF8.GetBytes(longKey)));
        Assert.Equal("", KeyStringCache.GetString(ReadOnlySpan<byte>.Empty));
    }
}
