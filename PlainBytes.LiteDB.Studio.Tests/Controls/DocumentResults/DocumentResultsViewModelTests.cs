using AwesomeAssertions;
using PlainBytes.LiteDB.Studio.Controls.DocumentResults;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Controls.DocumentResults;

public class DocumentResultsViewModelTests
{
    [Fact]
    public void Columns_are_the_ordered_union_of_the_keys_with_id_first()
    {
        var results = new DocumentResultsViewModel();

        results.Show(
        [
            new BsonDocument { ["name"] = "a", ["_id"] = 1 },
            new BsonDocument { ["age"] = 3, ["name"] = 5 },
            new BsonDocument { ["tags"] = new BsonArray { "x" }, ["_id"] = "two", ["address"] = new BsonDocument { ["city"] = "Pécs" } },
        ]);

        results.Columns.Should().Equal("_id", "name", "age", "tags", "address");
        results.IsScalar.Should().BeFalse();
        results.Rows.Should().HaveCount(3);

        // Missing keys stay empty; mixed types each format as their own type.
        results.Rows[0].Cell(2).Should().Be(DocumentCell.Missing);
        results.Rows[0].Cell(1).Should().Be(new DocumentCell("a", DocumentCellKind.Text));
        results.Rows[1].Cell(1).Should().Be(new DocumentCell("5", DocumentCellKind.Number));
        results.Rows[1].Cell(0).Should().Be(DocumentCell.Missing);
        results.Rows[2].Cell(0).Should().Be(new DocumentCell("two", DocumentCellKind.Text));
        results.Rows[2].Cell(3).Should().Be(new DocumentCell("[\"x\"]", DocumentCellKind.Nested));
        results.Rows[2].Cell(4).Should().Be(new DocumentCell("{\"city\":\"Pécs\"}", DocumentCellKind.Nested));
    }

    [Fact]
    public void Without_an_id_the_columns_keep_their_order()
    {
        DocumentResultsViewModel.InferColumns([new BsonDocument { ["b"] = 1, ["a"] = 2 }, new BsonDocument { ["c"] = 3, ["a"] = 4 }])
            .Should().Equal("b", "a", "c");
        DocumentResultsViewModel.InferColumns([]).Should().BeEmpty();
    }

    [Fact]
    public void Null_and_missing_are_different()
    {
        var results = new DocumentResultsViewModel();

        results.Show([new BsonDocument { ["a"] = BsonValue.Null }, new BsonDocument { ["b"] = 1 }]);

        results.Rows[0].Cell(0).Should().Be(DocumentCell.Null);
        results.Rows[0].Cell(0).Text.Should().Be("null");
        results.Rows[1].Cell(0).Should().Be(DocumentCell.Missing);
        results.Rows[1].Cell(0).Text.Should().BeEmpty();
        results.Rows[0].Cell(7).Should().Be(DocumentCell.Missing);
    }

    [Fact]
    public void Cells_show_each_type_in_a_readable_form()
    {
        var id = ObjectId.NewObjectId();
        var guid = Guid.Parse("6f1c2b6e-8d4a-4b0e-9a3f-2c1d5e7f8a9b");

        DocumentCell.From(id).Should().Be(new DocumentCell(id.ToString(), DocumentCellKind.Id));
        DocumentCell.From(guid).Should().Be(new DocumentCell("6f1c2b6e-8d4a-4b0e-9a3f-2c1d5e7f8a9b", DocumentCellKind.Id));
        DocumentCell.From(new DateTime(2026, 12, 12, 9, 30, 5, 250, DateTimeKind.Utc))
            .Should().Be(new DocumentCell("2026-12-12T09:30:05.250Z", DocumentCellKind.Date));
        DocumentCell.From(new byte[] { 0x0a, 0x1b, 0x2c }).Should().Be(new DocumentCell("3 bytes: 0a1b2c", DocumentCellKind.Binary));
        DocumentCell.From(Enumerable.Range(0, 16).Select(i => (byte)i).ToArray()).Text.Should().Be("16 bytes: 0001020304050607…");
        DocumentCell.From(Array.Empty<byte>()).Text.Should().Be("0 bytes");
        DocumentCell.From(12.5).Should().Be(new DocumentCell("12.5", DocumentCellKind.Number));
        DocumentCell.From(long.MaxValue).Text.Should().Be("9223372036854775807");
        DocumentCell.From(1.25m).Text.Should().Be("1.25");
        DocumentCell.From(true).Should().Be(new DocumentCell("true", DocumentCellKind.Boolean));
        DocumentCell.From("two\nlines").Text.Should().Be("two lines");
        DocumentCell.From(new string('x', 600)).Text.Should().HaveLength(DocumentCell.MaxLength + 1).And.EndWith("…");
        DocumentCell.From(new BsonDocument { ["a"] = new BsonArray { 1, BsonValue.Null } }).Text.Should().Be("{\"a\":[1,null]}");

        DocumentCell.From(1).IsMono.Should().BeTrue();
        DocumentCell.From(id).IsMono.Should().BeTrue();
        DocumentCell.From("text").IsMono.Should().BeFalse();
    }

    [Fact]
    public void Scalar_results_show_in_a_single_value_column()
    {
        var results = new DocumentResultsViewModel();

        results.Show([1, "two", BsonValue.Null, new BsonDocument { ["a"] = 1 }]);

        results.IsScalar.Should().BeTrue();
        results.Columns.Should().Equal(DocumentResultsViewModel.ValueColumn);
        results.Rows.Select(row => row.Cell(0).Text).Should().Equal("1", "two", "null", "{\"a\":1}");
        results.CountText.Should().Be("4 values");
    }

    [Fact]
    public void The_json_round_trips()
    {
        var values = new List<BsonValue>
        {
            new BsonDocument
            {
                ["_id"] = ObjectId.NewObjectId(),
                ["when"] = new DateTime(2026, 12, 12, 9, 30, 0, DateTimeKind.Utc),
                ["data"] = new byte[] { 1, 2, 3 },
                ["guid"] = Guid.NewGuid(),
                ["big"] = long.MaxValue,
                ["price"] = 1.25m,
                ["nested"] = new BsonDocument { ["list"] = new BsonArray { 1, "a", BsonValue.Null } },
            },
            new BsonDocument { ["_id"] = 2 },
        };
        var results = new DocumentResultsViewModel();

        results.Show(values);

        var json = results.ToJson();
        json.Should().Contain("\n", "it is pretty-printed");
        JsonSerializer.Deserialize(json).Should().Be(new BsonArray(values));
        results.JsonEntries.Select(entry => JsonSerializer.Deserialize(entry.Text)).Should().Equal(values);
    }

    [Fact]
    public void The_count_is_in_words()
    {
        var results = new DocumentResultsViewModel();
        results.CountText.Should().Be("No results");

        results.Show([new BsonDocument { ["_id"] = 1 }]);
        results.CountText.Should().Be("1 document");

        results.Show(Enumerable.Range(0, 1500).Select(i => (BsonValue)new BsonDocument { ["_id"] = i }));
        results.CountText.Should().Be("1,500 documents");

        results.Clear();
        results.Count.Should().Be(0);
        results.Columns.Should().BeEmpty();
    }

    [Fact]
    public void Showing_new_values_keeps_the_mode_and_notifies()
    {
        var results = new DocumentResultsViewModel { Mode = DocumentResultsMode.Json };
        var changed = new List<string?>();
        results.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        results.Show([new BsonDocument { ["_id"] = 1 }]);

        results.Mode.Should().Be(DocumentResultsMode.Json);
        changed.Should().Contain([nameof(DocumentResultsViewModel.Columns), nameof(DocumentResultsViewModel.Rows), nameof(DocumentResultsViewModel.CountText)]);

        changed.Clear();
        results.Mode = DocumentResultsMode.Grid;
        results.IsGridMode.Should().BeTrue();
        results.IsJsonMode.Should().BeFalse();
        changed.Should().Contain([nameof(DocumentResultsViewModel.IsGridMode), nameof(DocumentResultsViewModel.IsJsonMode)]);
    }

    [Fact]
    public void Keys_that_differ_only_in_case_share_a_column()
    {
        var results = new DocumentResultsViewModel();

        results.Show([new BsonDocument { ["Name"] = 1, ["ID"] = 7 }, new BsonDocument { ["name"] = 2, ["other"] = 3 }]);

        results.Columns.Should().Equal("Name", "ID", "other");
        results.Rows[1].Cell(0).Should().Be(new DocumentCell("2", DocumentCellKind.Number));
        results.Rows[0].Cell(2).Should().Be(DocumentCell.Missing);
        results.Rows[1].Cell(1).Should().Be(DocumentCell.Missing);

        DocumentResultsViewModel.InferColumns([new BsonDocument { ["a"] = 1 }, new BsonDocument { ["A"] = 2, ["_ID"] = 3 }])
            .Should().Equal("_ID", "a");
    }

    [Fact]
    public void Given_columns_come_first_and_extra_keys_follow()
    {
        var results = new DocumentResultsViewModel();

        results.Show([new BsonDocument { ["_id"] = 1, ["b"] = 2, ["extra"] = 3 }], ["name", "B", "_id"]);

        results.Columns.Should().Equal("name", "B", "_id", "extra");
        results.Rows[0].Cell(0).Should().Be(DocumentCell.Missing);
        results.Rows[0].Cell(1).Text.Should().Be("2");

        results.Show([5], ["name"]);
        results.Columns.Should().Equal(DocumentResultsViewModel.ValueColumn);
    }

    [Fact]
    public void A_caption_replaces_the_count_until_the_next_show()
    {
        var results = new DocumentResultsViewModel();

        results.Show([new BsonDocument { ["_id"] = 1 }], caption: "Documents 101–200 of 1,234");
        results.CountText.Should().Be("Documents 101–200 of 1,234");

        results.Caption = "First 100 documents";
        results.CountText.Should().Be("First 100 documents");

        results.Show([new BsonDocument { ["_id"] = 1 }]);
        results.Caption.Should().BeNull();
        results.CountText.Should().Be("1 document");
    }

    [Fact]
    public void Min_max_and_dates_have_their_own_look()
    {
        DocumentCell.From(BsonValue.MinValue).Should().Be(DocumentCell.MinValue);
        DocumentCell.From(BsonValue.MaxValue).Should().Be(new DocumentCell("max value", DocumentCellKind.MaxValue));
        DocumentCell.MinValue.IsMuted.Should().BeTrue();
        DocumentCell.MaxValue.IsMuted.Should().BeTrue();
        DocumentCell.Null.IsMuted.Should().BeTrue();
        DocumentCell.From(DateTime.UtcNow).IsMono.Should().BeTrue();
        DocumentCell.From("text").IsMuted.Should().BeFalse();
    }

    [Fact]
    public async Task Copy_copies_the_selection_or_everything_as_json()
    {
        var values = Enumerable.Range(1, 3).Select(i => (BsonValue)new BsonDocument { ["_id"] = i }).ToList();
        var results = new DocumentResultsViewModel();
        results.Show(values);
        var copied = new List<string>();
        results.ClipboardWriter = text =>
        {
            copied.Add(text);
            return Task.CompletedTask;
        };

        await results.CopyCommand.ExecuteAsync(null);
        results.Select([2, 0, 9, 2]);
        results.SelectedIndexes.Should().Equal(0, 2);
        results.SelectedValues.Should().Equal(values[0], values[2]);
        await results.CopyCommand.ExecuteAsync(null);
        results.Select([1]);
        await results.CopyCommand.ExecuteAsync(null);

        JsonSerializer.Deserialize(copied[0]).Should().Be(new BsonArray(values));
        JsonSerializer.Deserialize(copied[1]).Should().Be(new BsonArray(values[0], values[2]));
        JsonSerializer.Deserialize(copied[2]).Should().Be(values[1]);

        results.Show(values);
        results.SelectedValues.Should().BeEmpty();
    }

    [Fact]
    public void Edits_are_only_requested_when_not_read_only()
    {
        var results = new DocumentResultsViewModel();
        results.Show([new BsonDocument { ["_id"] = 1, ["a"] = 1 }]);
        var requests = new List<DocumentEditRequestedEventArgs>();
        results.EditRequested += (_, e) => requests.Add(e);

        results.IsReadOnly.Should().BeTrue();
        results.RequestEdit(results.Rows[0], "a").Should().BeFalse();

        results.IsReadOnly = false;
        results.RequestEdit(results.Rows[0], "a").Should().BeTrue();

        requests.Should().ContainSingle().Which.Column.Should().Be("a");
        requests[0].Row.Should().BeSameAs(results.Rows[0]);
    }

    [Fact]
    public void Replace_changes_one_row_or_shows_again_for_new_keys()
    {
        var results = new DocumentResultsViewModel();
        results.Show([new BsonDocument { ["_id"] = 1, ["a"] = 1 }, new BsonDocument { ["_id"] = 2, ["a"] = 2 }], caption: "Page 1");
        var rows = results.Rows;
        results.Select([1]);

        results.Replace(1, new BsonDocument { ["_id"] = 2, ["A"] = 20 });

        results.Rows.Should().BeSameAs(rows);
        results.Rows[1].Cell(1).Text.Should().Be("20");
        results.Rows[1].Index.Should().Be(1);
        results.JsonEntries[1].Value.Should().Be(results.Values[1]);
        results.SelectedValues.Should().Equal(results.Values[1]);

        results.Replace(0, new BsonDocument { ["_id"] = 1, ["b"] = 5 });

        results.Columns.Should().Equal("_id", "a", "b");
        results.Rows.Should().NotBeSameAs(rows);
        results.Rows[0].Cell(2).Text.Should().Be("5");
        results.CountText.Should().Be("Page 1");
    }

    [Fact]
    public void A_scalar_result_that_becomes_documents_infers_its_columns_again()
    {
        var results = new DocumentResultsViewModel();
        results.Show([1, new BsonDocument { ["a"] = 2 }]);
        results.Columns.Should().Equal(DocumentResultsViewModel.ValueColumn);

        results.Replace(0, new BsonDocument { ["b"] = 1, ["_id"] = 1 });

        results.IsScalar.Should().BeFalse();
        results.Columns.Should().Equal("_id", "b", "a");
    }

    [Fact]
    public void Insert_and_remove_keep_the_selection_on_the_same_values()
    {
        var values = Enumerable.Range(0, 4).Select(i => (BsonValue)new BsonDocument { ["_id"] = i }).ToList();
        var results = new DocumentResultsViewModel();
        results.Show(values);
        results.Select([1, 3]);

        results.Insert(2, new BsonDocument { ["_id"] = 9 });
        results.SelectedValues.Should().Equal(values[1], values[3]);
        results.SelectedIndexes.Should().Equal(1, 4);

        results.Remove(1);
        results.SelectedValues.Should().Equal(values[3]);
        results.SelectedIndexes.Should().Equal(3);
        results.Values.Select(value => value["_id"].AsInt32).Should().Equal(0, 9, 2, 3);

        results.Insert(4, 5);
        results.IsScalar.Should().BeTrue();
        results.SelectedValues.Should().Equal(values[3]);
        results.Remove(4);
        results.IsScalar.Should().BeFalse();
        results.Columns.Should().Equal("_id");
        results.SelectedValues.Should().Equal(values[3]);

        var empty = new DocumentResultsViewModel();
        empty.Insert(0, new BsonDocument { ["a"] = 1, ["_id"] = 1 });
        empty.Columns.Should().Equal("_id", "a");
    }
}
