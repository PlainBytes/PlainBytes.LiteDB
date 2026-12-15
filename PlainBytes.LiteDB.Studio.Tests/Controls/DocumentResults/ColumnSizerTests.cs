using System.Reflection;
using AwesomeAssertions;
using PlainBytes.LiteDB.Studio.Controls.DocumentResults;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Controls.DocumentResults;

public class ColumnSizerTests
{
    // Ten pixels a character, so widths read as character counts.
    private static double Measure(string text) => text.Length * 10;

    [Fact]
    public void Only_the_longest_cells_of_the_sample_are_measured()
    {
        var rows = Rows(ColumnSizer.SampleRows + 500, i => i switch
        {
            3 => "longest in the sample",
            ColumnSizer.SampleRows - 1 => "last row in the sample",
            ColumnSizer.SampleRows => new string('x', 200),
            _ => $"r{i}",
        });
        var measured = new List<string>();

        var width = ColumnSizer.Width("name", rows, 0, 1, Measure, cell =>
        {
            measured.Add(cell.Text);
            return Measure(cell.Text);
        }, padding: 24, maxWidth: 400);

        measured.Should().HaveCount(ColumnSizer.MeasuredCells);
        measured.Should().StartWith(["last row in the sample", "longest in the sample"]);
        measured.Should().NotContain(new string('x', 200), "the row is past the sample");
        width.Should().Be(Measure("last row in the sample") + 24);
    }

    [Fact]
    public void The_longest_keep_ties_in_row_order_and_skip_empty_cells()
    {
        var rows = Rows(8, i => i switch { 0 => "", 1 => "aa", 2 => "bb", _ => $"{i}" });

        ColumnSizer.Longest(rows, 0, 1).Select(cell => cell.Text).Should().Equal("aa", "bb", "3", "4", "5");
    }

    [Fact]
    public void A_column_is_no_wider_than_the_cap()
    {
        var rows = Rows(10, i => i == 4 ? new string('x', 100) : "short");

        ColumnSizer.Width("name", rows, 0, 1, Measure, cell => Measure(cell.Text), padding: 24, maxWidth: 400).Should().Be(400);
    }

    [Fact]
    public void A_column_without_rows_fits_its_header()
    {
        ColumnSizer.Width("header", [], 0, 1, Measure, _ => throw new InvalidOperationException("no cells to measure"), padding: 24, maxWidth: 400)
            .Should().Be(Measure("header") + 24);
        ColumnSizer.Longest([], 0, 1).Should().BeEmpty();
    }

    [Fact]
    public void The_header_counts_and_widths_round_up()
    {
        var rows = Rows(3, _ => "a");

        ColumnSizer.Width("a long header", rows, 0, 1, Measure, _ => 10.2, padding: 24, maxWidth: 400).Should().Be(130 + 24);
        ColumnSizer.Width("", rows, 0, 1, _ => 0, _ => 10.2, padding: 24, maxWidth: 400).Should().Be(11 + 24);
    }

    [Fact]
    public void A_wide_result_samples_fewer_rows()
    {
        ColumnSizer.SampleSize(1).Should().Be(ColumnSizer.SampleRows);
        ColumnSizer.SampleSize(200).Should().Be(ColumnSizer.SampleCells / 200);
        ColumnSizer.SampleSize(100_000).Should().Be(1);

        var rows = Rows(500, i => i == 150 ? "past the sample of a wide result" : $"r{i}");

        ColumnSizer.Longest(rows, 0, 1).Should().Contain(cell => cell.Text == "past the sample of a wide result");
        ColumnSizer.Longest(rows, 0, 200).Should().NotContain(cell => cell.Text == "past the sample of a wide result");
    }

    [Fact]
    public void The_longest_nested_cells_rank_first_without_serializing_them_all()
    {
        var results = new DocumentResultsViewModel();
        results.Show(Enumerable.Range(0, 50).Select(i => (BsonValue)new BsonDocument
        {
            ["items"] = new BsonArray(Enumerable.Range(0, i % 7).Select(n => (BsonValue)new BsonDocument { ["n"] = n })),
        }));

        var longest = ColumnSizer.Longest(results.Rows, 0, 1);

        // The longest arrays, with six items, rank first; rows 6, 13, 20, 27 and 34.
        longest.Should().HaveCount(ColumnSizer.MeasuredCells).And.OnlyContain(cell => cell.Kind == DocumentCellKind.Nested);
        longest.Should().AllSatisfy(cell => cell.Text.Should().Be(results.Rows[6].Cell(0).Text));
    }

    [Fact]
    public void A_length_hint_is_close_and_stops_past_the_longest_cell()
    {
        DocumentCell.LengthHint(null).Should().Be(0);
        DocumentCell.LengthHint("abc").Should().Be(3);
        DocumentCell.LengthHint(new string('x', 10_000)).Should().Be(DocumentCell.MaxLength + 1);
        DocumentCell.LengthHint(12345).Should().Be(5);
        DocumentCell.LengthHint(BsonValue.Null).Should().Be(4);

        var small = new BsonDocument { ["a"] = 1, ["b"] = new BsonArray { "x", 2 } };
        var text = DocumentCell.From(small).Text;
        DocumentCell.LengthHint(small).Should().BeCloseTo(text.Length, 4);

        var huge = new BsonArray(Enumerable.Range(0, 100_000).Select(n => (BsonValue)new BsonDocument { ["n"] = n }));
        DocumentCell.LengthHint(huge).Should().Be(DocumentCell.MaxLength + 1);
    }

    public static TheoryData<string, BsonValue> NestedValues() => new()
    {
        { "binary", new BsonValue(Enumerable.Range(0, 300).Select(i => (byte)i).ToArray()) },
        { "large binary", new BsonValue(new byte[10_000]) },
        { "date", new BsonValue(new DateTime(2026, 12, 13, 9, 30, 0, DateTimeKind.Utc)) },
        { "long", new BsonValue(5L) },
        { "emoji", "😀😀😀😀😀" },
        { "quotes and backslashes", "say \"hi\" \\ there" },
        { "control characters", "a\u0001b\tc\nd\u007f" },
        { "object id", new BsonValue(ObjectId.NewObjectId()) },
        { "guid", new BsonValue(Guid.NewGuid()) },
        { "decimal", new BsonValue(12345.6789m) },
        { "double", new BsonValue(1.5) },
        { "min value", BsonValue.MinValue },
        { "max value", BsonValue.MaxValue },
        { "long string", new string('x', 2_000) },
    };

    [Theory]
    [MemberData(nameof(NestedValues))]
    public void A_nested_value_is_never_estimated_shorter_than_drawn(string name, BsonValue value)
    {
        foreach (var nested in new BsonValue[] { new BsonDocument { ["v"] = value }, new BsonArray { value, value } })
        {
            var drawn = DocumentCell.From(nested).Text.Length;

            // A cell is cut at MaxLength with an ellipsis, so the estimate stops there too.
            DocumentCell.LengthHint(nested).Should().BeGreaterThanOrEqualTo(Math.Min(drawn, DocumentCell.MaxLength + 1), name);
        }
    }

    [Fact]
    public void Strings_are_counted_as_the_json_writer_escapes_every_char()
    {
        // DocumentCell copies JsonWriter's private rule for which chars it writes as they are.
        var writers = typeof(JsonWriter).GetMethod("IsVerbatim", BindingFlags.NonPublic | BindingFlags.Static, [typeof(char)]);
        var cells = typeof(DocumentCell).GetMethod("IsVerbatim", BindingFlags.NonPublic | BindingFlags.Static, [typeof(char)]);
        writers.Should().NotBeNull("JsonWriter.IsVerbatim(char) in PlainBytes.LiteDB/Document/Json/JsonWriter.cs was renamed or removed; update DocumentCell.IsVerbatim to match its replacement");
        cells.Should().NotBeNull("DocumentCell.IsVerbatim(char) was renamed or removed");

        for (var code = 0; code <= char.MaxValue; code++)
        {
            var c = (char)code;
            var verbatim = (bool)writers!.Invoke(null, [c])!;
            if ((bool)cells!.Invoke(null, [c])! != verbatim)
            {
                throw new Xunit.Sdk.XunitException($"DocumentCell.IsVerbatim and JsonWriter.IsVerbatim disagree on U+{code:X4}.");
            }

            // And the whole count, escapes included, against what the writer writes: ["c"] and the comma the count adds.
            var array = new BsonArray { new string(c, 1) };
            var hint = DocumentCell.LengthHint(array);
            var written = JsonSerializer.Serialize(array).Length;
            if (hint != written + 1)
            {
                throw new Xunit.Sdk.XunitException($"U+{code:X4} is counted as {hint - 5} chars but written as {written - 4}.");
            }
        }
    }

    private static IReadOnlyList<DocumentRow> Rows(int count, Func<int, string> name)
    {
        var results = new DocumentResultsViewModel();
        results.Show(Enumerable.Range(0, count).Select(i => (BsonValue)new BsonDocument { ["name"] = name(i) }));
        results.Columns.Should().Equal("name");
        return results.Rows;
    }
}
