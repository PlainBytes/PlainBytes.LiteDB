using AwesomeAssertions;
using PlainBytes.LiteDB.Studio.Features.SqlEditor;
using PlainBytes.LiteDB.Studio.Services;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Features.SqlEditor;

public sealed class SqlCompletionTests
{
    [Theory]
    [InlineData("SELECT 'abc", 9, true)]
    [InlineData("SELECT 'abc'", 12, false)]
    [InlineData("SELECT 'abc'", 7, false)]
    [InlineData("SELECT \"a b\" x", 10, true)]
    [InlineData("SELECT 1 -- a", 13, true)]
    [InlineData("SELECT 1 -- a\n", 14, false)]
    [InlineData("SELECT 1 -- a\nFROM x", 18, false)]
    [InlineData("SELECT 1 - 2", 12, false)]
    [InlineData("SEL", 3, false)]
    [InlineData("", 0, false)]
    public void Strings_and_comments_are_read_as_the_tokenizer_reads_them(string text, int caret, bool inside) =>
        SqlCompletion.IsInStringOrComment(text, caret).Should().Be(inside);

    [Fact]
    public void The_words_of_a_prefix_are_keywords_then_functions_in_any_case()
    {
        var source = new SqlCompletionSource();
        source.For(SqlCompletionPlace.Words, "sel").Select(item => item.Text).Should().Equal("SELECT");
        source.For(SqlCompletionPlace.Words, "co").Select(item => (item.Text, item.Kind)).Should().Equal(
            ("COLLECTION", SqlCompletionKind.Keyword),
            ("COMMIT", SqlCompletionKind.Keyword),
            ("COALESCE", SqlCompletionKind.Function),
            ("CONCAT", SqlCompletionKind.Function),
            ("COUNT", SqlCompletionKind.Function));
        source.For(SqlCompletionPlace.Words, "$x").Should().BeEmpty();
        SqlCompletion.WordStart("SELECT ab", 9).Should().Be(7);
        SqlCompletion.WordStart("SELECT ", 7).Should().Be(7);
    }

    [Theory]
    [InlineData("SELECT * FROM ", "")]
    [InlineData("select $ from or", "or")]
    [InlineData("INSERT INTO ", "")]
    [InlineData("SELECT $ INTO ", "")]
    [InlineData("UPDATE ", "")]
    [InlineData("DELETE ", "")]
    [InlineData("DROP COLLECTION ", "")]
    [InlineData("RENAME COLLECTION ", "")]
    [InlineData("CREATE INDEX idx ON ", "")]
    [InlineData("CREATE UNIQUE INDEX idx ON o", "o")]
    [InlineData("SELECT 1; SELECT $ FROM\n  ", "")]
    [InlineData("SELECT $ FROM $", "$")]
    [InlineData("SELECT $ FROM $co", "$co")]
    public void A_statement_names_a_collection_after_its_collection_words(string text, string prefix)
    {
        var context = SqlCompletion.At(text, text.Length);

        context.Should().Be(new SqlCompletionContext(text.Length - prefix.Length, prefix, SqlCompletionPlace.Collections));
    }

    [Theory]
    [InlineData("SELECT ")]
    [InlineData("SELECT $ FROM orders ")]
    [InlineData("SELECT $ FROM orders FOR UPDATE ")]
    [InlineData("SELECT $ FROM orders WHERE a ON ")]
    [InlineData("SELECT $ FROM orders; ")]
    [InlineData("RENAME COLLECTION a TO ")]
    [InlineData("CREATE INDEX i ON orders(x) ON ")]
    [InlineData("CREATE INDEX i ON orders(x); SELECT $ FROM a WHERE x ON ")]
    [InlineData("SELECT 'FROM ")]
    public void Elsewhere_it_offers_the_words(string text)
    {
        var context = SqlCompletion.At(text, text.Length);

        if (context is { } found)
        {
            found.Place.Should().Be(SqlCompletionPlace.Words);
        }
        else
        {
            text.Should().Contain("'", "only a string offers nothing here");
        }
    }

    [Theory]
    [InlineData("SELECT $ FROM orders WHERE a = @")]
    [InlineData("SELECT $ FROM orders WHERE a = @na")]
    [InlineData("SELECT $ FROM @")]
    [InlineData("SELECT $ FROM @x")]
    [InlineData("SELECT $.na")]
    [InlineData("SELECT $ FROM a.b")]
    [InlineData("SELECT 'it' -- FROM ")]
    public void Nothing_is_offered_after_a_parameter_sign_a_dot_or_in_comments(string text) =>
        SqlCompletion.At(text, text.Length).Should().BeNull();

    [Theory]
    [InlineData("SELECT $. FROM orders", 9, "orders", null, "")]
    [InlineData("SELECT $ FROM orders WHERE $.na", -1, "orders", null, "na")]
    [InlineData("SELECT $ FROM orders WHERE @.", -1, "orders", null, "")]
    [InlineData("SELECT $ FROM orders WHERE $.address.ci", -1, "orders", "address", "ci")]
    [InlineData("SELECT $ FROM orders WHERE @.address.", -1, "orders", "address", "")]
    [InlineData("SELECT $ FROM orders WHERE $.['my key'].", -1, "orders", "my key", "")]
    [InlineData("SELECT $.x INTO archive FROM orders WHERE $.", -1, "orders", null, "")]
    [InlineData("INSERT INTO archive SELECT $ FROM orders WHERE $.", -1, "orders", null, "")]
    [InlineData("UPDATE orders SET a = $.", -1, "orders", null, "")]
    [InlineData("DELETE orders WHERE $.", -1, "orders", null, "")]
    [InlineData("CREATE INDEX i ON orders($.", -1, "orders", null, "")]
    [InlineData("SELECT $ FROM a; SELECT $. FROM b;", 26, "b", null, "")]
    public void A_dollar_or_at_dot_offers_the_fields_of_the_clauses_collection(string text, int caret, string collection, string? parent, string prefix)
    {
        caret = caret < 0 ? text.Length : caret;

        SqlCompletion.At(text, caret).Should().Be(
            new SqlCompletionContext(caret - prefix.Length, prefix, SqlCompletionPlace.Fields, collection, parent));
    }

    [Theory]
    [InlineData("SELECT $.na")]
    [InlineData("SELECT $ FROM orders WHERE a.b")]
    [InlineData("SELECT $ FROM orders WHERE a.")]
    [InlineData("SELECT $ FROM orders WHERE $.a.b.")]
    [InlineData("SELECT $ FROM orders WHERE $ .")]
    [InlineData("SELECT $ FROM orders WHERE 'x'.")]
    public void Other_dots_offer_nothing(string text) =>
        SqlCompletion.At(text, text.Length).Should().BeNull();

    [Fact]
    public void The_statement_is_read_ahead_only_so_far()
    {
        var near = "SELECT $." + new string(' ', SqlCompletion.LookAhead - 100) + "FROM orders";
        var far = "SELECT $." + new string(' ', SqlCompletion.LookAhead + 100) + "FROM orders";

        SqlCompletion.At(near, 9)!.Value.Collection.Should().Be("orders");
        SqlCompletion.At(far, 9).Should().BeNull("the FROM is past the look-ahead");
        SqlCompletion.At("SELECT $. FROM a; SELECT $ FROM b", 9)!.Value.Collection.Should().Be("a");
    }

    [Fact]
    public void Words_know_the_statements_collection_even_when_it_comes_after_the_caret()
    {
        const string text = "SELECT na FROM orders";

        SqlCompletion.At(text, "SELECT na".Length).Should().Be(
            new SqlCompletionContext("SELECT ".Length, "na", SqlCompletionPlace.Words, "orders"));
        SqlCompletion.At("SELECT ", 7).Should().Be(new SqlCompletionContext(7, string.Empty, SqlCompletionPlace.Words));
    }

    [Fact]
    public void Only_the_text_before_the_caret_counts()
    {
        const string text = "SELECT $ FROM  WHERE 'open";

        SqlCompletion.At(text, "SELECT $ FROM ".Length).Should().Be(
            new SqlCompletionContext("SELECT $ FROM ".Length, string.Empty, SqlCompletionPlace.Collections));
    }

    [Fact]
    public void Collections_come_user_first_then_system_written_as_sql_writes_them()
    {
        var source = new SqlCompletionSource();
        source.SetCollections(SqlCompletionSource.Items(new DatabaseCollections(["café_2", "orders"], ["$cols", "$file"])));

        source.For(SqlCompletionPlace.Collections, string.Empty).Select(item => (item.Text, item.Kind)).Should().Equal(
            ("café_2", SqlCompletionKind.Collection),
            ("orders", SqlCompletionKind.Collection),
            ("$cols", SqlCompletionKind.SystemCollection),
            ("$file", SqlCompletionKind.SystemCollection));
        source.For(SqlCompletionPlace.Collections, "CA").Select(item => item.Text).Should().Equal("café_2");
        source.For(SqlCompletionPlace.Collections, "$").Select(item => item.Text).Should().Equal("$cols", "$file");
        SqlCompletionSource.Items(new DatabaseCollections(["has space"], [])).Should().BeEmpty("SQL can't name it");
    }

    [Theory]
    [InlineData("SELECT $ FROM a", false)]
    [InlineData("SELECT $ INTO b FROM a", true)]
    [InlineData("EXPLAIN SELECT $ FROM a", false)]
    [InlineData("PRAGMA USER_VERSION", false)]
    [InlineData("BEGIN", false)]
    [InlineData("INSERT INTO a VALUES {}", true)]
    [InlineData("DROP COLLECTION a", true)]
    [InlineData("ROLLBACK", true)]
    public void Writes_and_rollbacks_may_change_the_collections(string text, bool changes) =>
        SqlCompletionSource.MayChangeCollections(SqlScript.Split(text).Statements.Single()).Should().Be(changes);
}
