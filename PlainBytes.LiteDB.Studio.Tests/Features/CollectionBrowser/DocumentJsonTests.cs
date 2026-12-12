using AwesomeAssertions;
using PlainBytes.LiteDB.Studio.Features.CollectionBrowser;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Features.CollectionBrowser;

public sealed class DocumentJsonTests
{
    [Theory]
    [InlineData("{ \"name\": \"Ada\", \"age\": 36 }")]
    [InlineData("  \n{ \"name\": \"Ada\", \"age\": 36 }\n\t ")]
    [InlineData("{\"name\":\"Ada\",\"age\":36}")]
    public void It_reads_one_document_with_blanks_around_it(string text)
    {
        DocumentJson.TryParse(text, out var document, out var error).Should().BeTrue();

        error.Should().BeNull();
        document!["name"].AsString.Should().Be("Ada");
        document["age"].AsInt32.Should().Be(36);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  \n\t ")]
    public void Empty_text_is_refused(string? text) => Refused(text, DocumentJson.EmptyMessage);

    [Theory]
    [InlineData("1")]
    [InlineData("\"Ada\"")]
    [InlineData("true")]
    [InlineData("null")]
    public void A_scalar_is_refused(string text) => Refused(text, DocumentJson.ScalarMessage);

    [Theory]
    [InlineData("[]")]
    [InlineData("[{ \"name\": \"Ada\" }]")]
    public void An_array_is_refused(string text) => Refused(text, DocumentJson.ArrayMessage);

    [Theory]
    [InlineData("{ \"a\": 1 } x")]
    [InlineData("{ \"a\": 1 } { \"b\": 2 }")]
    [InlineData("{ \"a\": 1 }null")]
    [InlineData("{ \"a\": 1 },")]
    [InlineData("{}}")]
    public void Text_after_the_document_is_refused(string text) => Refused(text, DocumentJson.TrailingMessage);

    [Theory]
    [InlineData("{")]
    [InlineData("{ \"a\": }")]
    [InlineData("{ \"a\" 1 }")]
    [InlineData("{ \"a\": \"open }")]
    public void Invalid_json_is_refused_with_the_reason(string text)
    {
        DocumentJson.TryParse(text, out var document, out var error).Should().BeFalse();

        (document is null).Should().BeTrue();
        error.Should().StartWith(DocumentJson.InvalidPrefix).And.NotBe(DocumentJson.InvalidPrefix);
    }

    [Fact]
    public void The_messages_differ()
    {
        string[] messages = [DocumentJson.EmptyMessage, DocumentJson.ScalarMessage, DocumentJson.ArrayMessage, DocumentJson.TrailingMessage, DocumentJson.InvalidPrefix];

        messages.Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void Format_writes_extended_json_that_reads_back_the_same()
    {
        var id = ObjectId.NewObjectId();
        var original = new BsonDocument
        {
            ["_id"] = id,
            ["when"] = new DateTime(2026, 12, 12, 10, 30, 0, DateTimeKind.Utc),
            ["big"] = 12345678901L,
            ["price"] = 9.95m,
            ["tags"] = new BsonArray { "a", "b" },
            ["nested"] = new BsonDocument { ["x"] = 1 },
        };

        var text = DocumentJson.Format(original);

        text.Should().Contain("\n");
        DocumentJson.TryParse(text, out var document, out _).Should().BeTrue();
        (document == original).Should().BeTrue();
        document!["_id"].AsObjectId.Should().Be(id);
        document["big"].IsInt64.Should().BeTrue();
        document["price"].IsDecimal.Should().BeTrue();
    }

    private static void Refused(string? text, string message)
    {
        DocumentJson.TryParse(text, out var document, out var error).Should().BeFalse();

        (document is null).Should().BeTrue();
        error.Should().Be(message);
    }
}
