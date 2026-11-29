using System.Collections.Generic;
using System.Linq;
using PlainBytes.LiteDB.Parity.Tests.Infrastructure;
using Xunit;

namespace PlainBytes.LiteDB.Parity.Tests;

/// <summary>
/// Expressions are evaluated against the fixed document in Driver/Expressions.cs, with parameters
/// @0=10, @1="Doe", @2=[1,2,3], @3={k:"v"}, @4=null.
/// </summary>
public class ExpressionParityTests
{
    private static readonly string[] Expressions =
    {
        // paths
        "$", "$._id", "_id", "name", "NAME", "$.address.city", "address.geo[0]", "address.geo[-1]", "tags[0]", "tags[10]", "tags[*]",
        "tags[@ = 'b']", "items[*].name", "items[qty > 1].name", "items[*].tags[*]", "missing", "missing.deep.path", "$.items[1].price",
        "mixed[*]", "scores[*] > 10", "@0", "@1", "@2", "@3.k", "@4", "@5", "$.['name']", "$['first']", "nil", "nil.x",

        // literals
        "1", "-1", "1.5", "1e3", "'str'", "\"dq\"", "true", "false", "null", "[]", "[1, 'a', null]", "{}", "{ a: 1, b: { c: [1,2] } }",
        "{ name, age }", "{ _id, n: name }", "2147483648", "9223372036854775807", "1.0", "0.1 + 0.2",

        // arithmetic
        "age + 1", "age - 1.5", "age * 2", "age / 5", "age / 0", "age / 0.0", "height * 100", "salary + 1", "salary * height", "big + 1",
        "big * 1000000", "age + big", "'a' + 'b'", "name + age", "age + name", "age + nil", "nil + nil", "-age", "-(age + 1)",
        "1 + 2 * 3", "(1 + 2) * 3", "10 / 4", "10.0 / 4", "7 / 2 * 2", "age + '1'", "dbl_nan + 1", "born + 1",

        // comparisons
        "age = 42", "age = 42.0", "age = 42.5", "age > 40", "age >= 42", "age < 'a'", "name = 'john doe'", "name = 'JOHN DOE'",
        "name != 'x'", "name > 'J'", "name LIKE 'J%'", "name LIKE '%doe'", "name LIKE '_ohn%'", "name NOT LIKE 'x%'", "unicode LIKE 'árv%'",
        "age BETWEEN 40 AND 50", "age NOT BETWEEN 1 AND 2", "age IN [1, 42]", "age IN @2", "name IN ['John Doe']", "tags ANY = 'b'",
        "tags ALL = 'b'", "tags ANY LIKE 'c%'", "scores ANY > 25", "scores ALL > 1", "items[*].qty ANY > 2", "nil = null", "nil != null",
        "minv < nil", "maxv > name", "oid = OBJECTID('507f1f77bcf86cd799439011')", "guid = GUID('0f8fad5b-d9cb-469f-a165-70867728950e')",
        "born > DATETIME(1980, 1, 1)", "born = DATETIME_UTC(1980, 5, 17)", "active = true", "active AND age > 40", "active OR nil",
        "NOT(active)", "!active", "age > 40 AND (name = 'x' OR tags ANY = 'a')", "bin = bin", "address = address", "tags = ['a','b','C','b']",
        "dbl_nan = dbl_nan", "dbl_nan > 1", "salary > height", "big > age", "age = @0 * 4.2",

        // math
        "ABS(neg)", "ABS(-1.5)", "ROUND(height, 1)", "ROUND(salary, 0)", "ROUND(2.5, 0)", "ROUND(3.5, 0)", "POW(2, 10)", "POW(age, 0.5)",

        // aggregates
        "COUNT(tags)", "COUNT($.tags[*])", "SUM(scores)", "SUM(scores[*])", "AVG(scores[*])", "MIN(scores[*])", "MAX(scores[*])",
        "MIN(tags[*])", "MAX(mixed[*])", "FIRST(tags[*])", "LAST(tags[*])", "ANY(tags[*])", "ANY(empty_arr[*])", "SUM(empty_arr[*])",
        "AVG(empty_arr[*])", "SUM(items[*].qty)", "SUM(items[*].price)", "AVG(items[*].price)", "COUNT(*)", "SUM(*.age)", "MAX(*.name)",

        // strings
        "LENGTH(name)", "LENGTH(tags)", "LENGTH(address)", "LENGTH(bin)", "LENGTH(nil)", "LENGTH(age)", "LOWER(name)", "UPPER(unicode)",
        "LTRIM(ws)", "RTRIM(ws)", "TRIM(ws)", "INDEXOF(name, 'o')", "INDEXOF(name, 'o', 2)", "INDEXOF(name, 'xyz')", "SUBSTRING(name, 5)",
        "SUBSTRING(name, 0, 4)", "SUBSTRING(name, 20)", "SUBSTRING(name, -1, 2)", "REPLACE(name, 'o', '0')", "REPLACE(name, '', 'x')",
        "LPAD(STRING(age), 6, '0')", "RPAD(first, 8, '*')", "LPAD(name, 2, '0')", "FORMAT(salary, 'N2')", "FORMAT(born, 'yyyy-MM-dd HH:mm')",
        "FORMAT(age, 'X4')", "FORMAT(height, 'P1')", "FORMAT(born, 'D')", "JOIN(tags)", "JOIN(tags, '-')", "JOIN(scores[*], ';')",
        "IS_MATCH(name, '^J.*e$')", "MATCH(name, '(\\w+) (\\w+)', 2)", "MATCH(name, 'x', 0)", "SPLIT(name, ' ')", "SPLIT('a1b2c', '[0-9]', true)",
        "unicode + '!'", "STRING(born)", "STRING(height)", "STRING(salary)", "STRING(big)", "STRING(oid)", "STRING(guid)", "STRING(bin)",
        "STRING(tags)", "STRING(address)", "STRING(nil)", "STRING(minv)", "STRING(active)",

        // types / conversion
        "INT32('12')", "INT32('x')", "INT32(height)", "INT32(salary)", "INT32(big)", "INT64(age)", "INT64('9000000000')", "DOUBLE('1.5')",
        "DOUBLE(num_str)", "DOUBLE('1,5', 'de-DE')", "DOUBLE(salary)", "DECIMAL(height)", "DECIMAL('1.10')", "DECIMAL('1,5', 'pt-BR')",
        "BOOLEAN('true')", "BOOLEAN('yes')", "BOOLEAN(1)", "DATETIME(date_str)", "DATETIME('2020-13-01')", "DATETIME('01/02/2020', 'en-GB')",
        "DATETIME_UTC(date_str)", "DATE(2020, 2, 29)", "DATE(2019, 2, 29)", "OBJECTID('bad')", "GUID('bad')", "BINARY('AQID')", "BINARY(bin)",
        "ARRAY(tags[*])", "ARRAY(items[*].name)", "JSON(json_str)", "JSON('{bad')", "EXTEND(address, { country: 'US' })", "EXTEND(nil, {a:1})",
        "KEYS(address)", "VALUES(address)", "OID_CREATIONTIME(oid)", "IS_NUMBER(age)", "IS_NUMBER(salary)", "IS_STRING(name)",
        "IS_DATE(born)", "IS_INT32(big)", "IS_INT64(big)", "IS_DOUBLE(height)", "IS_DECIMAL(salary)", "IS_DOCUMENT(address)",
        "IS_ARRAY(tags)", "IS_BINARY(bin)", "IS_OBJECTID(oid)", "IS_GUID(guid)", "IS_BOOLEAN(active)", "IS_NULL(nil)", "IS_NULL(missing)",
        "IS_MINVALUE(minv)", "IS_MAXVALUE(maxv)", "IS_DATETIME(NOW())", "IS_DATETIME(TODAY())", "IS_OBJECTID(OBJECTID())", "IS_GUID(GUID())",
        "IS_DOUBLE(RANDOM())", "RANDOM(5, 5)", "MINVALUE()", "MAXVALUE()",

        // dates
        "YEAR(born)", "MONTH(born)", "DAY(born)", "HOUR(born)", "MINUTE(born)", "SECOND(born)", "DATEADD('d', 10, born)",
        "DATEADD('M', -3, born)", "DATEADD('y', 1, born)", "DATEADD('h', 1.5, born)", "DATEADD('x', 1, born)", "DATEDIFF('d', born, DATETIME_UTC(2020, 1, 1))",
        "DATEDIFF('M', born, DATETIME_UTC(2020, 1, 1))", "DATEDIFF('y', born, born)", "TO_UTC(local)", "TO_LOCAL(born)", "YEAR(local)",

        // misc
        "IIF(age > 18, 'adult', 'minor')", "IIF(nil, 1, 2)", "COALESCE(nil, name)", "COALESCE(name, 'x')", "name ?? 'x'",
        "MAP(items => @.name)", "MAP(tags => UPPER(@))", "FILTER(scores => @ > 10)", "FILTER(items => @.qty > 0)", "SORT(tags)",
        "SORT(tags, 'desc')", "SORT(items => @.qty, -1)", "SORT(scores)", "SORT(mixed)", "UNION(tags, ['z'])", "EXCEPT(tags, ['a'])",
        "DISTINCT(tags)", "DISTINCT(tags[*])", "ITEMS(tags)", "CONCAT(tags, scores)", "CONTAINS(tags, 'C')", "CONTAINS(name, 'Doe')",
        "TOP(tags, 2)", "@0 + @1",

        // syntax errors and edge cases
        "", " ", "(", "name =", "= 1", "1 +", "UNKNOWN_FN(1)", "LENGTH()", "LENGTH(1, 2)", "name[", "[1,", "{a:", "'unterminated",
        "a.b.c.d.e", "$..name", "name name", "@99", "1 = 1 = 1", "NOT", "age %", "age % 5", "big % 7", "10 % 3",
    };

    public static IEnumerable<object[]> Cases() => Expressions.Distinct().Select(x => new object[] { x });

    [Theory]
    [MemberData(nameof(Cases))]
    public void Parse_Is_Identical(string expression)
    {
        Check.Same("expr-parse/" + expression, d => d.ExpressionInfo(expression));
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void Evaluate_Is_Identical(string expression)
    {
        Check.Same("expr-eval/" + expression, d => d.Evaluate(expression, null));
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void Evaluate_With_Ordinal_Collation_Is_Identical(string expression)
    {
        Check.Same("expr-eval-ordinal/" + expression, d => d.Evaluate(expression, "en-US/Ordinal"));
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void Evaluate_Under_German_Culture_Is_Identical(string expression)
    {
        using var _ = new CultureScope("de-DE");

        Check.Same("expr-eval-de/" + expression, d => d.Evaluate(expression, null));
    }

    [Fact]
    public void Registered_Methods_Are_Identical()
    {
        Check.Same("expr-methods", d => d.ExpressionInfo("::methods"));
    }
}
