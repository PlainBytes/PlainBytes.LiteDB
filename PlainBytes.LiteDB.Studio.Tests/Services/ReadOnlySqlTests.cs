using AwesomeAssertions;
using PlainBytes.LiteDB.Studio.Services;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Services;

public sealed class ReadOnlySqlTests : IDisposable
{
    /// <summary>
    /// Stands for the file a bypass writes. Replace it with <see cref="WithVictimFile"/> before
    /// running the SQL, so the write lands in the test's own folder.
    /// </summary>
    public const string VictimFile = "<victim-file>";

    /// <summary>Every query the system collections tab or the query export must refuse, with why.</summary>
    public static TheoryData<string, ReadOnlySqlRefusal> Bypasses { get; } = new()
    {
        { "", ReadOnlySqlRefusal.NotOneSelect },
        { "INSERT INTO people VALUES { _id: 9 }", ReadOnlySqlRefusal.NotOneSelect },
        { "UPDATE people SET name = 'x'", ReadOnlySqlRefusal.NotOneSelect },
        { "DELETE people WHERE _id = 1", ReadOnlySqlRefusal.NotOneSelect },
        { "DELETE orders", ReadOnlySqlRefusal.NotOneSelect },
        { "SELECT $ FROM people; DELETE people WHERE _id = 1", ReadOnlySqlRefusal.NotOneSelect },
        { "SELECT $ FROM a; SELECT $ FROM b", ReadOnlySqlRefusal.NotOneSelect },
        { "SELECT $ FROM people; SELECT $ FROM people", ReadOnlySqlRefusal.NotOneSelect },
        { "-- SELECT\nDELETE people WHERE _id = 1", ReadOnlySqlRefusal.NotOneSelect },
        { "SELECT $ FROM $query('DELETE people WHERE _id = 1')", ReadOnlySqlRefusal.NestedQuery },
        { "SELECT $ FROM $QUERY('DELETE people WHERE _id = 1')", ReadOnlySqlRefusal.NestedQuery },
        { "SELECT $ FROM $query('INSERT INTO victim VALUES {_id: 9}')", ReadOnlySqlRefusal.NestedQuery },
        { "SELECT $ FROM $QUERY('SELECT $ FROM orders')", ReadOnlySqlRefusal.NestedQuery },
        { "SELECT $ FROM orders WHERE _id IN (SELECT $ FROM $query('DELETE orders'))", ReadOnlySqlRefusal.NestedQuery },
        {
            $"SELECT $ FROM $query(\"SELECT $ INTO $file({{format: 'json', filename: '{VictimFile}', overwritten: true}}) FROM orders\")",
            ReadOnlySqlRefusal.NestedQuery
        },
        // $query is checked before INTO.
        { "SELECT $ INTO copy FROM $query('SELECT $ FROM people')", ReadOnlySqlRefusal.NestedQuery },
        { "select $ into copy from people", ReadOnlySqlRefusal.Into },
        { "SELECT $ INTO copy FROM orders", ReadOnlySqlRefusal.Into },
        // The engine reads a number, then the keyword INTO.
        { "SELECT 1INTO people FROM $database", ReadOnlySqlRefusal.Into },
        // The engine skips \u and four characters, so the string ends early and INTO is a keyword.
        { "SELECT '\\u''a\\' INTO people FROM $database --'", ReadOnlySqlRefusal.Into },
        // * after SELECT is the whole-document wildcard, which ends the field.
        { "SELECT * INTO people FROM $database", ReadOnlySqlRefusal.Into },
        { "SELECT *INTO people FROM $database", ReadOnlySqlRefusal.Into },
        { "SELECT $.a * into people FROM $database", ReadOnlySqlRefusal.Into },
        { "SELECT COUNT(*) INTO copy FROM people", ReadOnlySqlRefusal.Into },
        { "SELECT {a: 1} INTO copy FROM orders", ReadOnlySqlRefusal.Into },
        { "SELECT a into copy FROM orders", ReadOnlySqlRefusal.Into },
        { "SELECT a into FROM orders", ReadOnlySqlRefusal.Into },
        { "SELECT a into FROM FROM orders", ReadOnlySqlRefusal.Into },
        // The engine reads the raw text right after a dot as the field name, so whitespace, a
        // comment or punctuation there ends the path and INTO is the keyword.
        { "SELECT $.name. INTO copy FROM people", ReadOnlySqlRefusal.Into },
        { "SELECT $.name.\tINTO copy FROM people", ReadOnlySqlRefusal.Into },
        { "SELECT $.name.\u00A0INTO copy FROM people", ReadOnlySqlRefusal.Into },
        { "SELECT $.name.,INTO copy FROM people", ReadOnlySqlRefusal.Into },
        { "SELECT $.,INTO copy FROM people", ReadOnlySqlRefusal.Into },
        { "SELECT $.(INTO copy FROM people", ReadOnlySqlRefusal.Into },
        { "SELECT $.name.=INTO copy FROM people", ReadOnlySqlRefusal.Into },
        { "SELECT $.name.{INTO copy FROM people", ReadOnlySqlRefusal.Into },
        { "SELECT @.name. INTO copy FROM people", ReadOnlySqlRefusal.Into },
        { "SELECT a AS b INTO copy FROM orders", ReadOnlySqlRefusal.Into },
        // A select after the first is a field name, so the INTO after it is the keyword.
        { "SELECT select INTO copy FROM people", ReadOnlySqlRefusal.Into },
        { "SELECT $.a, select INTO copy FROM people", ReadOnlySqlRefusal.Into },
        // After $. or @. the engine skips whitespace and comments, then swallows any token but a
        // word as an empty name, so INTO is the keyword.
        { "SELECT $. ,INTO copy FROM people", ReadOnlySqlRefusal.Into },
        { "SELECT $.\t(INTO copy FROM people", ReadOnlySqlRefusal.Into },
        { "SELECT $.--c\n,INTO copy FROM people", ReadOnlySqlRefusal.Into },
        { "SELECT @. ,INTO copy FROM people", ReadOnlySqlRefusal.Into },
        { "SELECT $. =INTO copy FROM people", ReadOnlySqlRefusal.Into },
        // The engine reads AS as a field name here, so INTO is the keyword.
        { "SELECT $ AS as INTO copy FROM people", ReadOnlySqlRefusal.Into },
        { "SELECT as INTO copy FROM people", ReadOnlySqlRefusal.Into },
        { "SELECT AS INTO copy FROM people", ReadOnlySqlRefusal.Into },
        { "SELECT $, AS INTO copy FROM people", ReadOnlySqlRefusal.Into },
    };

    /// <summary>Queries both features allow: into as the last name of a path, INTO in strings or comments, a trailing ;.</summary>
    public static TheoryData<string> ReadOnly { get; } = new()
    {
        "SELECT $ FROM people WHERE name = 'INTO'",
        "  select name FROM people -- INTO\n",
        "SELECT $ FROM people;",
        "SELECT \"INTO $query\" AS x FROM people",
        "SELECT $.into FROM orders",
        "SELECT $.into FROM people",
        "SELECT $.a.into FROM people",
        "SELECT a.into FROM people",
        "SELECT FILTER($.items => @.into = 1) FROM people",
        "SELECT $ FROM orders WHERE $.into = 'INTO'",
        "SELECT name FROM orders WHERE x = \"a\";",
        "SELECT $ FROM many WHERE even = true;",
    };

    /// <summary>
    /// Reads that name a field or alias into, which the check refuses on purpose: only a path such
    /// as <c>$.into</c> is told apart from the INTO keyword safely, so that is how to read such a field.
    /// </summary>
    public static TheoryData<string> NowRefused { get; } = new()
    {
        "SELECT into FROM orders",
        "SELECT a, into FROM orders",
        "SELECT $.a, into FROM people",
        "SELECT a AS into FROM orders",
        "SELECT $.a AS into FROM people",
        "SELECT into, a AS into FROM source",
        "SELECT {a: into} FROM people",
        "SELECT $. into FROM people",
    };

    /// <summary>
    /// The bypasses that write nothing when the engine runs them, and why. The check refuses them
    /// because it can't tell them apart from writes. Each other bypass must write, or, if it is
    /// not one SELECT, may be refused by the engine.
    /// </summary>
    public static IReadOnlySet<string> WritesNothing { get; } = new HashSet<string>
    {
        // The engine runs only the first statement of a string, which reads.
        "SELECT $ FROM people; DELETE people WHERE _id = 1",
        "SELECT $ FROM a; SELECT $ FROM b",
        "SELECT $ FROM people; SELECT $ FROM people",
        // The nested query only reads.
        "SELECT $ FROM $QUERY('SELECT $ FROM orders')",
        // The engine reads $.a times a field into, named people; the check reads * as the wildcard.
        "SELECT $.a * into people FROM $database",
        // The engine reads INTO as the keyword and FROM as the collection, then expects FROM at orders
        // and throws; SELECT a into FROM FROM orders writes into a collection named FROM.
        "SELECT a into FROM orders",
        // The engine takes no SELECT inside IN, and throws before the nested query runs.
        "SELECT $ FROM orders WHERE _id IN (SELECT $ FROM $query('DELETE orders'))",
    };

    /// <summary><paramref name="sql"/> with <see cref="VictimFile"/> replaced by <paramref name="filename"/>.</summary>
    public static string WithVictimFile(string sql, string filename) =>
        sql.Replace(VictimFile, filename.Replace('\\', '/'), StringComparison.Ordinal);

    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [Theory]
    [MemberData(nameof(Bypasses))]
    public void A_query_that_may_write_is_refused_with_its_reason(string sql, ReadOnlySqlRefusal refusal)
    {
        ReadOnlySql.Check(sql).Refusal.Should().Be(refusal);
    }

    [Theory]
    [MemberData(nameof(ReadOnly))]
    public void A_query_that_only_reads_is_allowed(string sql)
    {
        ReadOnlySql.Check(sql).Refusal.Should().Be(ReadOnlySqlRefusal.None);
    }

    [Theory]
    [MemberData(nameof(NowRefused))]
    public void A_field_named_into_outside_a_path_is_refused(string sql)
    {
        ReadOnlySql.Check(sql).Refusal.Should().Be(ReadOnlySqlRefusal.Into);
    }

    [Theory]
    [InlineData("SELECT $ FROM people;", "SELECT $ FROM people")]
    [InlineData("  select name FROM people -- INTO\n", "select name FROM people")]
    [InlineData("-- first\nSELECT $ FROM people ; ", "SELECT $ FROM people")]
    [InlineData("SELECT $ FROM people", "SELECT $ FROM people")]
    public void The_select_is_the_statement_without_its_semicolon(string sql, string select)
    {
        ReadOnlySql.Check(sql).Select.Should().Be(select);
    }

    [Fact]
    public void Sql_that_is_not_one_select_has_no_select()
    {
        ReadOnlySql.Check("SELECT $ FROM a; SELECT $ FROM b").Select.Should().BeNull();
    }

    [Fact]
    public void Null_sql_throws()
    {
        var check = () => ReadOnlySql.Check(null!);

        check.Should().Throw<ArgumentNullException>();
    }

    [Theory]
    [MemberData(nameof(Bypasses))]
    public void Each_bypass_really_writes_when_the_engine_runs_it(string sql, ReadOnlySqlRefusal refusal)
    {
        var filename = _folder.File("data.db");
        using var database = new LiteDatabase(filename);
        database.GetCollection("people").InsertBulk(Enumerable.Range(1, 4).Select(id => new BsonDocument { ["_id"] = id, ["name"] = $"p{id}" }));
        database.GetCollection("orders").Insert(new BsonDocument { ["_id"] = 1, ["a"] = 1 });
        var before = Snapshot(database);

        var threw = false;
        try
        {
            database.Execute(WithVictimFile(sql, _folder.File("victim.json"))).ToEnumerable().ToList();
        }
        catch (LiteException)
        {
            threw = true;
        }

        var wrote = !Snapshot(database).Equals(before, StringComparison.Ordinal);
        if (WritesNothing.Contains(sql))
        {
            wrote.Should().BeFalse();
        }
        else if (refusal == ReadOnlySqlRefusal.NotOneSelect && threw)
        {
            wrote.Should().BeFalse();
        }
        else
        {
            threw.Should().BeFalse();
            wrote.Should().BeTrue();
        }
    }

    /// <summary>Every collection with its documents, so a test can see that nothing was written.</summary>
    internal static string Documents(ILiteDatabase database) =>
        string.Join("\n", database.GetCollectionNames().Order(StringComparer.Ordinal)
            .Select(name => name + "=" + string.Join(",", database.GetCollection(name).FindAll().Select(doc => JsonSerializer.Serialize(doc)))));

    /// <summary>Every collection with its documents, and the files in the folder.</summary>
    private string Snapshot(LiteDatabase database)
    {
        var files = Directory.GetFiles(Path.GetDirectoryName(_folder.File("x"))!).Select(Path.GetFileName).Order(StringComparer.Ordinal);
        return string.Join("\n", files.Prepend(Documents(database)));
    }
}
