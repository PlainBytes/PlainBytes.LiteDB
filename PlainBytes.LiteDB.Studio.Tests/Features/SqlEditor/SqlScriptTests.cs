using AwesomeAssertions;
using PlainBytes.LiteDB.Studio.Features.SqlEditor;
using PlainBytes.LiteDB.Studio.Tests.Services;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Features.SqlEditor;

public sealed class SqlScriptTests : IDisposable
{
    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void Statements_keep_their_offsets_in_the_script()
    {
        const string sql = "  SELECT 1;\n\nINSERT INTO orders VALUES {a: 1};  SELECT 2";

        var script = SqlScript.Split(sql);

        script.Text.Should().Be(sql);
        script.Statements.Select(statement => statement.Text).Should().Equal(
            "SELECT 1;",
            "INSERT INTO orders VALUES {a: 1};",
            "SELECT 2");
        script.Statements.Should().AllSatisfy(statement =>
            sql.Substring(statement.Start, statement.Length).Should().Be(statement.Text));
        script.Statements[0].Start.Should().Be(2);
        script.Statements[1].Start.Should().Be(13);
        script.Statements[2].End.Should().Be(sql.Length);
    }

    [Theory]
    [InlineData("SELECT 'a;b';", "SELECT 'a;b';")]
    [InlineData("SELECT \"a;b\";", "SELECT \"a;b\";")]
    [InlineData(@"SELECT 'it\'s;';", @"SELECT 'it\'s;';")]
    [InlineData(@"SELECT ""say \""hi;\"""";", @"SELECT ""say \""hi;\"""";")]
    [InlineData(@"SELECT 'a\\';", @"SELECT 'a\\';")]
    [InlineData("SELECT 'a\";' + \"b';\";", "SELECT 'a\";' + \"b';\";")]
    [InlineData("SELECT 1 -- a; comment\n;", "SELECT 1 -- a; comment\n;")]
    [InlineData("SELECT 1 - 2;", "SELECT 1 - 2;")]
    public void A_semicolon_inside_a_string_or_a_comment_does_not_split(string sql, string statement)
    {
        SqlScript.Split(sql).Statements.Select(item => item.Text).Should().Equal(statement);
    }

    [Theory]
    [InlineData("SELECT 1;   \n\t ")]
    [InlineData("SELECT 1; -- done\n-- really; done")]
    [InlineData("-- a note\nSELECT 1;\n-- the end")]
    [InlineData("SELECT 1;;\n;")]
    public void Whitespace_comments_and_empty_statements_give_no_statement(string sql)
    {
        SqlScript.Split(sql).Statements.Select(item => item.Text).Should().Equal("SELECT 1;");
    }

    [Theory]
    [InlineData("")]
    [InlineData("  \n ")]
    [InlineData("-- only a comment")]
    [InlineData(";")]
    public void A_script_without_tokens_has_no_statements(string sql)
    {
        var script = SqlScript.Split(sql);

        script.Statements.Should().BeEmpty();
        script.StatementAt(0).Should().BeNull();
    }

    [Fact]
    public void An_unclosed_string_runs_to_the_end()
    {
        SqlScript.Split("SELECT 'a; SELECT 2;").Statements.Select(item => item.Text).Should().Equal("SELECT 'a; SELECT 2;");
    }

    [Fact]
    public void A_trailing_comment_without_a_semicolon_is_left_out()
    {
        SqlScript.Split("SELECT 1 -- the end").Statements.Select(item => item.Text).Should().Equal("SELECT 1");
    }

    [Theory]
    [InlineData(0, 0)] // at the start
    [InlineData(5, 0)] // inside
    [InlineData(8, 0)] // just before the ;
    [InlineData(9, 0)] // just after the ;
    [InlineData(10, 1)] // between statements
    [InlineData(11, 1)] // at the next statement
    [InlineData(20, 1)] // just after the last ;
    [InlineData(23, 1)] // after the end
    public void The_statement_at_the_caret(int caret, int index)
    {
        var script = SqlScript.Split("SELECT 1;\n\nSELECT 2;\n\n ");

        script.StatementAt(caret).Should().BeSameAs(script.Statements[index]);
    }

    [Theory]
    [InlineData("SELECT $ FROM orders", SqlCommand.Select)]
    [InlineData("select $ from orders", SqlCommand.Select)]
    [InlineData("EXPLAIN SELECT $ FROM orders", SqlCommand.Explain)]
    [InlineData("INSERT INTO orders VALUES {a: 1}", SqlCommand.Insert)]
    [InlineData("UPDATE orders SET a = 1", SqlCommand.Update)]
    [InlineData("DELETE orders WHERE a = 1", SqlCommand.Delete)]
    [InlineData("CREATE INDEX a ON orders(a)", SqlCommand.Create)]
    [InlineData("DROP COLLECTION orders", SqlCommand.Drop)]
    [InlineData("RENAME COLLECTION orders TO archive", SqlCommand.Rename)]
    [InlineData("BEGIN TRANSACTION", SqlCommand.Begin)]
    [InlineData("COMMIT", SqlCommand.Commit)]
    [InlineData("ROLLBACK TRANS", SqlCommand.Rollback)]
    [InlineData("CHECKPOINT", SqlCommand.Checkpoint)]
    [InlineData("REBUILD", SqlCommand.Rebuild)]
    [InlineData("PRAGMA USER_VERSION", SqlCommand.Pragma)]
    [InlineData("-- why\nCOMMIT", SqlCommand.Commit)]
    [InlineData("SELEC 1", SqlCommand.Unknown)]
    [InlineData("$cols", SqlCommand.Unknown)]
    [InlineData("(SELECT 1)", SqlCommand.Unknown)]
    public void The_command_comes_from_the_first_word(string sql, SqlCommand command)
    {
        SqlScript.Split(sql + ";").Statements.Should().ContainSingle().Which.Command.Should().Be(command);
    }

    [Fact]
    public void Each_statement_runs_on_its_own_in_LiteDB()
    {
        const string sql = """
            -- set up
            INSERT INTO orders VALUES {_id: 1, note: 'a; b'}, {_id: 2, note: "it\"s; fine"};
            UPDATE orders SET note = 'x -- not a comment;' WHERE _id = 2; -- the second
            SELECT $ FROM orders WHERE note = 'x -- not a comment;';
            DELETE orders WHERE _id = 1;
            SELECT COUNT(*) AS n FROM orders
            """;
        using var database = new LiteDatabase(_folder.File("split.db"));

        var results = new List<BsonValue>();
        foreach (var statement in SqlScript.Split(sql).Statements)
        {
            using var reader = database.Execute(statement.Text);
            while (reader.Read())
            {
                results.Add(reader.Current);
            }
        }

        results.Should().HaveCount(5);
        results[0].AsInt32.Should().Be(2);
        results[1].AsInt32.Should().Be(1);
        results[2].AsDocument["_id"].AsInt32.Should().Be(2);
        results[3].AsInt32.Should().Be(1);
        results[4].AsDocument["n"].AsInt32.Should().Be(1);
    }
}
