using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using AvaloniaEdit.Document;
using AvaloniaEdit.Highlighting;
using AwesomeAssertions;
using PlainBytes.LiteDB.Studio.Features.SqlEditor;
using PlainBytes.LiteDB.Studio.Tests.Services;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Features.SqlEditor;

public sealed class SqlHighlightingTests : IDisposable
{
    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [AvaloniaFact]
    public void Keywords_strings_numbers_parameters_and_comments_get_their_colours()
    {
        const string sql = "select $.name, 'a -- not' FROM orders WHERE n > 12.5 AND tag = @tag -- the rest";

        var colours = Highlight(sql);

        colours.Should().Contain(("select", SqlHighlighting.KeywordColor));
        colours.Should().Contain(("FROM", SqlHighlighting.KeywordColor));
        colours.Should().Contain(("WHERE", SqlHighlighting.KeywordColor));
        colours.Should().Contain(("AND", SqlHighlighting.KeywordColor));
        colours.Should().Contain(("12.5", SqlHighlighting.NumberColor));
        colours.Should().Contain(("@tag", SqlHighlighting.ParameterColor));
        colours.Should().Contain(("-- the rest", SqlHighlighting.CommentColor));
        colours.Where(colour => colour.Colour == SqlHighlighting.StringColor).Select(colour => colour.Text)
            .Should().Equal("'a -- not'");
        colours.Should().NotContain(colour => colour.Text == "name" || colour.Text == "orders" || colour.Text == "tag");
    }

    [AvaloniaFact]
    public void Words_inside_paths_and_names_stay_plain()
    {
        var colours = Highlight("SELECT $.from, selection, order_by, x1 FROM $cols");

        colours.Select(colour => colour.Text).Should().Equal("SELECT", "FROM");
    }

    [AvaloniaFact]
    public void A_backslash_escapes_a_quote_inside_a_string()
    {
        var colours = Highlight("""SELECT 'a\'b', "c\"d" FROM t""");

        colours.Should().Contain(("""'a\'b'""", SqlHighlighting.StringColor));
        colours.Should().Contain(("\"c\\\"d\"", SqlHighlighting.StringColor));
        colours.Should().Contain(("FROM", SqlHighlighting.KeywordColor));
        colours.Should().NotContain(colour => colour.Text.EndsWith(" FROM t", StringComparison.Ordinal));
    }

    [AvaloniaFact]
    public void The_definition_names_its_colours()
    {
        var definition = SqlHighlighting.Instance;

        definition.NamedHighlightingColors.Select(colour => colour.Name).Should().BeEquivalentTo(
        [
            SqlHighlighting.KeywordColor,
            SqlHighlighting.StringColor,
            SqlHighlighting.NumberColor,
            SqlHighlighting.ParameterColor,
            SqlHighlighting.CommentColor,
        ]);
        definition.GetNamedRuleSet(string.Empty).Should().BeSameAs(definition.MainRuleSet);
        SqlLanguage.Keywords.Should().Contain(["SELECT", "FROM", "WHERE", "BEGIN", "COMMIT", "ROLLBACK", "PRAGMA"]);
        SqlLanguage.Commands.Should().Contain(["SELECT", "INSERT INTO", "CREATE INDEX", "DROP COLLECTION"]);
        SqlLanguage.Functions.Should().Contain(["COUNT", "UPPER", "DATEADD"]);
    }

    // The token of each kind of text, as the code view of PlainBytes.Ui gives them.
    private static readonly (string Text, string Token)[] Tokens =
    [
        ("SELECT", "CodeKeywordBrush"),
        ("TRUE", "CodeKeywordBrush"),
        ("orders", "InkBrush"),
        ("10", "CodeNumberBrush"),
        ("'x'", "CodeStringBrush"),
        ("@tag", "CodeVariableBrush"),
        ("-- rest", "CodeCommentBrush"),
    ];

    [AvaloniaTheory]
    [InlineData("Light")]
    [InlineData("Dark")]
    public void Each_kind_of_text_takes_its_code_token_and_follows_the_theme(string theme)
    {
        const string sql = "SELECT TRUE FROM orders LIMIT 10 'x' @tag -- rest";
        var (first, second) = theme == "Light" ? (ThemeVariant.Light, ThemeVariant.Dark) : (ThemeVariant.Dark, ThemeVariant.Light);
        var view = new SqlEditorView();
        var window = new Window { RequestedThemeVariant = first, Content = view, Width = 900, Height = 600 };
        window.Show();
        try
        {
            view.Editor.Document.Insert(0, sql);
            // A name, which keeps its colour under the selection.
            view.Editor.Select(sql.IndexOf("orders", StringComparison.Ordinal), 6);
            Settle();
            Drawn().Should().Equal(Expected(first));

            window.RequestedThemeVariant = second;
            Settle();

            Drawn().Should().Equal(Expected(second));
            Expected(second).Should().NotEqual(Expected(first));
            view.Editor.Text.Should().Be(sql);
            view.Editor.SelectedText.Should().Be("orders");
            view.Editor.Undo().Should().BeTrue();
            view.Editor.Text.Should().BeEmpty();
        }
        finally
        {
            window.Close();
        }

        void Settle()
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
        }

        // The lines the view has drawn, not new ones, which would hide that it kept the old colours.
        List<Color> Drawn()
        {
            var line = view.TextArea.TextView.VisualLines.Should().ContainSingle().Subject;
            return Tokens.Select(token => sql.IndexOf(token.Text, StringComparison.Ordinal))
                .Select(offset => line.Elements.First(element => element.RelativeTextOffset <= offset && offset < element.RelativeTextOffset + element.VisualLength))
                .Select(element => ((ISolidColorBrush)element.TextRunProperties.ForegroundBrush!).Color)
                .ToList();
        }

        List<Color> Expected(ThemeVariant variant) => Tokens
            .Select(token => window.TryFindResource(token.Token, variant, out var value) ? ((ISolidColorBrush)value!).Color : throw new InvalidOperationException(token.Token))
            .ToList();
    }

    [AvaloniaFact]
    public void The_editor_draws_keywords_numbers_and_strings_in_their_colours()
    {
        var view = new SqlEditorView();
        var window = new Window { RequestedThemeVariant = ThemeVariant.Light, Content = view };
        window.Show();
        try
        {
            view.Editor.Text = "SELECT $ FROM orders LIMIT 10 'x'";
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            var textView = view.TextArea.TextView;
            var line = textView.GetOrConstructVisualLine(view.Editor.Document.GetLineByNumber(1));
            AvaloniaEdit.Rendering.VisualLineElement At(int offset) =>
                line.Elements.First(element => element.RelativeTextOffset <= offset && offset < element.RelativeTextOffset + element.VisualLength);
            var select = At(0);
            var orders = At("SELECT $ FROM ".Length);

            var limit = At("SELECT $ FROM orders LIMIT ".Length);
            var text = At("SELECT $ FROM orders LIMIT 10 ".Length);

            select.VisualLength.Should().Be("SELECT".Length);
            select.TextRunProperties.ForegroundBrush.Should().BeAssignableTo<ISolidColorBrush>()
                .Which.Color.Should().Be(Color.Parse("#4F46D8"));
            orders.TextRunProperties.ForegroundBrush.Should().BeAssignableTo<ISolidColorBrush>()
                .Which.Color.Should().Be(Color.Parse("#18181B"), "a collection name is plain ink");
            limit.TextRunProperties.ForegroundBrush.Should().BeAssignableTo<ISolidColorBrush>()
                .Which.Color.Should().Be(Color.Parse("#8F5300"));
            text.TextRunProperties.ForegroundBrush.Should().BeAssignableTo<ISolidColorBrush>()
                .Which.Color.Should().Be(Color.Parse("#126B5E"));
            view.Editor.Background.Should().BeAssignableTo<ISolidColorBrush>()
                .Which.Color.Should().Be(Color.Parse("#F5F5F6"), "code sits on the sunken surface");
            view.Editor.FontFamily.Name.Should().Be("JetBrains Mono");
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaTheory]
    [InlineData("orders")]
    [InlineData("limit")]
    [InlineData("where")]
    [InlineData("café_2")]
    public void The_collection_query_runs_for_any_collection_name(string collection)
    {
        using var database = new LiteDatabase(_folder.File("names.db"));
        database.GetCollection(collection).Insert(new BsonDocument { ["n"] = 1 });

        var sql = SqlLanguage.SelectFirst(collection);
        using var reader = database.Execute(sql);

        sql.Should().Be($"SELECT $ FROM {collection} LIMIT 100;");
        reader.Read().Should().BeTrue();
        reader.Current.AsDocument["n"].AsInt32.Should().Be(1);
    }

    [AvaloniaTheory]
    [InlineData("")]
    [InlineData("two words")]
    [InlineData("1st")]
    [InlineData("a-b")]
    public void A_name_that_is_not_a_word_cannot_be_written(string collection)
    {
        SqlLanguage.IsWord(collection).Should().BeFalse();
        FluentActions.Invoking(() => SqlLanguage.SelectFirst(collection)).Should().Throw<ArgumentException>();
    }

    /// <summary>The highlighted pieces of the first line, as their text and colour name.</summary>
    private static List<(string Text, string Colour)> Highlight(string sql)
    {
        var document = new TextDocument(sql);
        var highlighter = new DocumentHighlighter(document, SqlHighlighting.Instance);
        var line = highlighter.HighlightLine(1);
        return line.Sections
            .Where(section => section.Color?.Name is not null)
            .Select(section => (document.GetText(section.Offset, section.Length), section.Color.Name))
            .ToList();
    }
}
