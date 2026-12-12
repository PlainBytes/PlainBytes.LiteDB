using AwesomeAssertions;
using PlainBytes.LiteDB.Studio.Features.SqlEditor;
using PlainBytes.LiteDB.Studio.Tests.Services;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Features.SqlEditor;

public sealed class SqlErrorLocationTests : IDisposable
{
    /// <summary>Runs before the failing statement, so offsets count across statements, strings and comments.</summary>
    private const string Prefix = "SELECT 'a;b' -- c;\n;\n";

    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [Theory]
    [InlineData("SELECT $ FROM orders LIMIT ten;", "ten")]
    [InlineData("SELECT { a: 'it\\'s; \\u0041' } FROM orders -- x;\n LIMIT bad;", "bad")]
    [InlineData("SELECT $ FROM orders LIMIT 'x';", "'x'")]
    [InlineData("SELECT $ FROM orders LIMIT 1.5e3;", "1.5e3")]
    [InlineData("SELECT -1 = = 2;", "=")]
    [InlineData("SELECT $ FROM orders LIMIT '' );", "''")]
    [InlineData("SELECT $\r\nFROM orders\r\n-- a; comment\r\nLIMIT ten;", "ten")]
    [InlineData("SELECT $ FROM orders WHERE name = 1 extra;", "extra")]
    [InlineData("SELEC $ FROM orders;", "SELEC")]
    [InlineData("EXPLAIN SELECT $ FROM orders OFFSET x;", "x")]
    [InlineData("INSERT INTO orders VALUE {a: 1};", "VALUE")]
    [InlineData("UPDATE orders SET name = 'x' WHERE name = 'y' extra;", "extra")]
    [InlineData("DELETE orders WHERE name = 'y' extra;", "extra")]
    [InlineData("CREATE INDEX idx orders(name);", "orders")]
    [InlineData("CREATE INDEX idx ON orders(name));", ")")]
    [InlineData("DROP INDEX orders name;", "name")]
    [InlineData("DROP COLLECTION orders now;", "now")]
    [InlineData("RENAME COLLECTION orders INTO archive;", "INTO")]
    [InlineData("BEGIN 1;", "1")]
    [InlineData("BEGIN TRANS now;", "now")]
    [InlineData("COMMIT TRANS now;", "now")]
    [InlineData("ROLLBACK TRANS now;", "now")]
    [InlineData("CHECKPOINT now;", "now")]
    [InlineData("REBUILD 5;", "5")]
    [InlineData("REBUILD 'secret';", "'secret'")]
    [InlineData("PRAGMA USER_VERSION 5;", "5")]
    [InlineData("PRAGMA USER_VERSION = 5 6;", "6")]
    public void An_unexpected_token_is_marked_in_the_script(string failing, string marked)
    {
        var sql = Prefix + failing + "\nSELECT 2;";

        var (statement, error, location) = RunUntilError(sql);

        error.ErrorCode.Should().Be(LiteException.UNEXPECTED_TOKEN);
        statement.Text.Should().Be(failing);
        location.IsWholeStatement.Should().BeFalse();
        sql.Substring(location.Offset, location.Length).Should().Be(marked);
        location.Offset.Should().Be(statement.Start + failing.LastIndexOf(marked, StringComparison.Ordinal));
    }

    [Fact]
    public void Windows_line_endings_keep_the_offsets()
    {
        const string sql = "SELECT 1;\r\n-- a; b\r\nSELECT $\r\nFROM orders LIMIT x;\r\n";

        var (statement, _, location) = RunUntilError(sql);

        statement.Start.Should().Be(sql.IndexOf("SELECT $", StringComparison.Ordinal));
        sql.Substring(location.Offset, location.Length).Should().Be("x");
    }

    [Fact]
    public void A_custom_message_marks_the_token_at_its_position()
    {
        const string sql = Prefix + "INSERT INTO orders VALUES {a: 1}, 5;";

        var (_, error, location) = RunUntilError(sql);

        error.Message.Should().Be("Value must be a valid document");
        location.IsWholeStatement.Should().BeFalse();
        sql.Substring(location.Offset, location.Length).Should().Be("5");
    }

    /// <summary>
    /// The SQL inside $query('...') is read by a tokenizer of its own, so the position LiteDB
    /// reports counts from the inner string. Whatever outer token happens to sit there is not it.
    /// </summary>
    [Theory]
    [InlineData(6)]
    [InlineData(11)]
    public void A_position_from_the_SQL_inside_query_covers_the_whole_statement(int padding)
    {
        var failing = "SELECT " + new string(' ', padding) + "$ FROM $query('SELECT $ FROM t WHERE a = = 1');";
        var sql = Prefix + failing;

        var (statement, error, location) = RunUntilError(sql);

        error.ErrorCode.Should().Be(LiteException.UNEXPECTED_TOKEN);
        location.Should().Be(new SqlErrorLocation(statement.Start, statement.Length, IsWholeStatement: true));
    }

    [Fact]
    public void A_statement_that_stops_too_soon_is_marked_at_its_end()
    {
        const string sql = Prefix + "SELECT $ FROM orders LIMIT -- the limit is missing";

        var (statement, error, location) = RunUntilError(sql);

        error.Message.Should().StartWith("Unexpected token `[EOF]`");
        location.Should().Be(new SqlErrorLocation(statement.End, 0, IsWholeStatement: false));
        statement.Text.Should().Be("SELECT $ FROM orders LIMIT");
    }

    [Theory]
    [InlineData("SELECT $ FROM $nope;")]
    [InlineData("INSERT INTO orders VALUES {_id: 1}, {_id: 1};")]
    [InlineData("DROP INDEX orders._id;")]
    [InlineData("SELECT $ FROM $query;")]
    public void An_error_without_a_position_covers_the_whole_statement(string failing)
    {
        var sql = Prefix + failing;

        var (statement, error, location) = RunUntilError(sql);

        error.ErrorCode.Should().NotBe(LiteException.UNEXPECTED_TOKEN);
        location.Should().Be(new SqlErrorLocation(statement.Start, statement.Length, IsWholeStatement: true));
        sql.Substring(location.Offset, location.Length).Should().Be(failing);
    }

    [Fact]
    public void An_error_that_is_not_from_LiteDB_covers_the_whole_statement()
    {
        var statement = SqlScript.Split("  SELECT 1;").Statements[0];

        SqlErrorLocation.From(statement, new InvalidOperationException("no"))
            .Should().Be(new SqlErrorLocation(2, 9, IsWholeStatement: true));
    }

    /// <summary>
    /// LiteException.Position counts from one for a word or a number, from zero for a bracket,
    /// and from past the closing quote less the value's length for a string. The mapping must
    /// follow these, so they are pinned here.
    /// </summary>
    [Theory]
    [InlineData("SELECT $ FROM orders LIMIT ten", 27, 28)]
    [InlineData("SELECT $ FROM orders LIMIT 1.5", 27, 28)]
    [InlineData("CREATE INDEX idx ON orders(name))", 32, 32)]
    [InlineData("SELECT $ FROM orders LIMIT 'abc'", 27, 30)]
    [InlineData("SELECT $ FROM orders LIMIT 'a\\'b'", 27, 31)]
    [InlineData("SELECT $ FROM orders LIMIT", 26, 27)]
    public void LiteDB_reports_positions_off_by_one_for_words(string sql, int offset, long position)
    {
        using var database = Database();

        var error = FluentActions.Invoking(() => database.Execute(sql)).Should().Throw<LiteException>().Which;

        error.ErrorCode.Should().Be(LiteException.UNEXPECTED_TOKEN);
        error.Position.Should().Be(position);
        var location = SqlErrorLocation.From(SqlScript.Split(sql).Statements[0], error);
        location.Offset.Should().Be(offset);
    }

    private LiteDatabase Database()
    {
        var database = new LiteDatabase(_folder.File("errors.db"));
        database.GetCollection("orders").Insert(new BsonDocument { ["_id"] = 1, ["name"] = "y" });
        return database;
    }

    /// <summary>Runs the script's statements in turn and maps the first error.</summary>
    private (SqlStatement Statement, LiteException Error, SqlErrorLocation Location) RunUntilError(string sql)
    {
        using var database = Database();
        foreach (var statement in SqlScript.Split(sql).Statements)
        {
            try
            {
                using var reader = database.Execute(statement.Text);
                while (reader.Read())
                {
                }
            }
            catch (LiteException error)
            {
                return (statement, error, SqlErrorLocation.From(statement, error));
            }
        }

        throw new InvalidOperationException("The script ran without an error.");
    }
}
