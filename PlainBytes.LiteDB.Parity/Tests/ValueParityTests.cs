using PlainBytes.LiteDB.Parity.Tests.Infrastructure;
using Xunit;

namespace PlainBytes.LiteDB.Parity.Tests;

public class ValueParityTests
{
    [Fact]
    public void Curated_Value_List_Is_Identical()
    {
        Check.Equal("values/names", Drivers.Upstream.CompareValueNames, Drivers.Current.CompareValueNames);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("en-US/IgnoreCase")]
    [InlineData("en-US/None")]
    [InlineData("en-US/Ordinal")]
    [InlineData("en-US/OrdinalIgnoreCase")]
    [InlineData("en-US/IgnoreCase,IgnoreNonSpace")]
    [InlineData("en-US/IgnoreSymbols")]
    [InlineData("hu-HU/IgnoreCase")]
    [InlineData("tr-TR/IgnoreCase")]
    [InlineData("pt-BR/IgnoreCase")]
    [InlineData("de-DE/None")]
    [InlineData("ja-JP/IgnoreKanaType,IgnoreWidth")]
    public void Compare_Matrix_Is_Identical(string collation)
    {
        Check.Same("compare/" + (collation ?? "default"), d => d.CompareMatrix(collation));
    }

    [Theory]
    [InlineData("en-US")]
    [InlineData("de-DE")]
    [InlineData("tr-TR")]
    public void Compare_Matrix_Default_Collation_Under_Culture(string culture)
    {
        using var _ = new CultureScope(culture);

        Check.Same("compare-culture/" + culture, d => d.CompareMatrix(null));
    }

    [Theory]
    [InlineData("en-US")]
    [InlineData("de-DE")]
    [InlineData("hu-HU")]
    public void Conversions_Are_Identical(string culture)
    {
        using var _ = new CultureScope(culture);

        Check.Same("conversions/" + culture, d => d.ValueConversions());
    }

    [Fact]
    public void ObjectId_Vectors_Are_Identical()
    {
        Check.Same("objectid", d => d.ObjectIdVectors());
    }
}
