using System.Reflection;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using PlainBytes.LiteDB.Studio.Features.SqlEditor;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Features.SqlEditor;

public sealed class SqlLanguageTests
{
    [Fact]
    public void The_word_rule_matches_the_engines_tokenizer_for_every_character()
    {
        // The Studio uses only the public API; the test reads the engine's own rule to compare.
        var tokenizer = typeof(LiteDatabase).Assembly.GetType("PlainBytes.LiteDB.Tokenizer", throwOnError: true)!;
        var isWordChar = tokenizer.GetMethod("IsWordChar", BindingFlags.Public | BindingFlags.Static)!
            .CreateDelegate<Func<char, bool, bool>>();

        var starts = new List<char>();
        var parts = new List<char>();
        for (var code = 0; code <= char.MaxValue; code++)
        {
            var c = (char)code;
            if (SqlLanguage.IsWordStart(c) != isWordChar(c, true))
            {
                starts.Add(c);
            }

            if (SqlLanguage.IsWordPart(c) != isWordChar(c, false))
            {
                parts.Add(c);
            }
        }

        starts.Should().BeEmpty();
        parts.Should().BeEmpty();
    }

    [Fact]
    public void The_highlightings_word_class_holds_the_same_characters()
    {
        var wordPart = new Regex("^" + SqlLanguage.WordPartClass + "$", RegexOptions.CultureInvariant);

        var differ = new List<char>();
        for (var code = 0; code <= char.MaxValue; code++)
        {
            var c = (char)code;
            if (wordPart.IsMatch(c.ToString()) != SqlLanguage.IsWordPart(c))
            {
                differ.Add(c);
            }
        }

        differ.Should().BeEmpty();
    }

    [Theory]
    [InlineData("orders", true)]
    [InlineData("_x1", true)]
    [InlineData("$cols", true)]
    [InlineData("ügyfél", true)]
    [InlineData("1st", false)]
    [InlineData("my orders", false)]
    [InlineData("a-b", false)]
    [InlineData("", false)]
    public void A_name_is_a_word_when_it_starts_and_goes_on_as_words_do(string name, bool word)
    {
        SqlLanguage.IsWord(name).Should().Be(word);
    }
}
