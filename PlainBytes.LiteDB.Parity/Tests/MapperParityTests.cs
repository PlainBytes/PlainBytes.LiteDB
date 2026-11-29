using System.Collections.Generic;
using System.Linq;
using PlainBytes.LiteDB.Parity.Tests.Infrastructure;
using Xunit;

namespace PlainBytes.LiteDB.Parity.Tests;

public class MapperParityTests
{
    public static IEnumerable<object[]> MapperCases() => Drivers.Current.MapperCases.Select(x => new object[] { x });

    public static IEnumerable<object[]> LinqCases() => Drivers.Current.LinqCases.Select(x => new object[] { x });

    [Fact]
    public void Case_Lists_Are_Identical()
    {
        Check.Equal("mapper/cases", Drivers.Upstream.MapperCases, Drivers.Current.MapperCases);
        Check.Equal("linq/cases", Drivers.Upstream.LinqCases, Drivers.Current.LinqCases);
    }

    [Theory]
    [MemberData(nameof(MapperCases))]
    public void ToDocument_Is_Identical(string name)
    {
        Check.Same("mapper/to-document/" + name, d => d.MapperToDocument(name));
    }

    [Theory]
    [MemberData(nameof(MapperCases))]
    public void RoundTrip_Is_Identical(string name)
    {
        Check.Same("mapper/round-trip/" + name, d => d.MapperRoundTrip(name));
    }

    [Theory]
    [MemberData(nameof(LinqCases))]
    public void Linq_Translation_Is_Identical(string name)
    {
        Check.Same("linq/" + name, d => d.LinqToExpression(name));
    }
}
