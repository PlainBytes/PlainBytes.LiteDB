using System.Text.Json;
using AwesomeAssertions;
using PlainBytes.LiteDB.Studio.Features.SqlEditor;
using PlainBytes.LiteDB.Studio.Services;
using PlainBytes.LiteDB.Studio.Tests.Services;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Features.SqlEditor;

public sealed class QueryHistoryStoreTests : IDisposable
{
    private static readonly DateTimeOffset Start = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);

    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void A_missing_file_reads_as_empty()
    {
        new QueryHistoryStore(_folder.File("missing/query-history.json")).Load(_folder.File("a.db")).Should().BeEmpty();
    }

    [Fact]
    public void A_new_store_on_the_same_path_reads_back_what_was_written()
    {
        var path = _folder.File("query-history.json");
        var first = Entry("SELECT 1", 0);
        var second = Entry("SELECT $ FROM orders", 1, failed: true);

        var store = new QueryHistoryStore(path);
        store.Add(_folder.File("a.db"), first);
        store.Add(_folder.File("a.db"), second);
        store.Add(_folder.File("b.db"), Entry("PRAGMA USER_VERSION", 2));

        var again = new QueryHistoryStore(path);
        again.Load(_folder.File("a.db")).Should().Equal(second, first);
        again.Load(_folder.File("b.db")).Should().ContainSingle().Which.Sql.Should().Be("PRAGMA USER_VERSION");
        again.Load(_folder.File("c.db")).Should().BeEmpty();
    }

    [Fact]
    public void The_file_is_version_1_keyed_by_normalized_path_with_only_sql_time_and_outcome()
    {
        var path = _folder.File("query-history.json");
        var database = _folder.File("a.db");

        new QueryHistoryStore(path).Add(Path.Combine(Path.GetDirectoryName(database)!, ".", "a.db"), Entry("SELECT 1", 0, failed: true));

        using var json = JsonDocument.Parse(File.ReadAllText(path));
        var root = json.RootElement;
        Names(root).Should().Equal("version", "databases");
        root.GetProperty("version").GetInt32().Should().Be(1);
        var databases = root.GetProperty("databases");
        Names(databases).Should().Equal(FilePaths.Normalize(database));
        var history = databases.GetProperty(FilePaths.Normalize(database));
        Names(history).Should().Equal("usedAt", "entries");
        var entry = history.GetProperty("entries")[0];
        Names(entry).Should().Equal("sql", "ranAt", "failed");
        entry.GetProperty("sql").GetString().Should().Be("SELECT 1");
        entry.GetProperty("failed").GetBoolean().Should().BeTrue();
        entry.GetProperty("ranAt").GetDateTimeOffset().Should().Be(Start);
    }

    [Fact]
    public void One_file_spelled_two_ways_is_one_history()
    {
        var store = new QueryHistoryStore(_folder.File("query-history.json"));
        var filename = _folder.File("a.db");
        var otherSpelling = Path.Combine(Path.GetDirectoryName(filename)!, ".", "sub", "..", "a.db");

        store.Add(filename, Entry("SELECT 1", 0));
        store.Add(otherSpelling, Entry("SELECT 2", 1));

        store.Load(filename).Select(entry => entry.Sql).Should().Equal("SELECT 2", "SELECT 1");
    }

    [Fact]
    public void Newest_comes_first_and_a_query_run_again_at_once_is_merged()
    {
        var store = new QueryHistoryStore(_folder.File("query-history.json"));
        var database = _folder.File("a.db");

        store.Add(database, Entry("A", 0));
        store.Add(database, Entry("B", 1, failed: true));
        var again = Entry("B", 2);
        var list = store.Add(database, again);

        list.Should().Equal(again, Entry("A", 0));
        store.Add(database, Entry("A", 3))!.Select(entry => entry.Sql).Should().Equal("A", "B", "A");
    }

    [Fact]
    public void A_database_keeps_its_newest_200_entries()
    {
        var store = new QueryHistoryStore(_folder.File("query-history.json"));
        var database = _folder.File("a.db");

        for (var i = 0; i < QueryHistoryStore.EntriesPerDatabase + 5; i++)
        {
            store.Add(database, Entry($"SELECT {i}", i));
        }

        var list = store.Load(database);
        list.Should().HaveCount(200);
        list[0].Sql.Should().Be("SELECT 204");
        list[^1].Sql.Should().Be("SELECT 5");
    }

    [Fact]
    public void At_most_50_databases_are_kept_and_the_least_recently_used_goes_first()
    {
        var store = new QueryHistoryStore(_folder.File("query-history.json"));
        for (var i = 0; i < QueryHistoryStore.Databases; i++)
        {
            store.Add(_folder.File($"{i}.db"), Entry("SELECT 1", i));
        }

        // Using 0.db again makes 1.db the least recently used.
        store.Add(_folder.File("0.db"), Entry("SELECT 2", 100));
        store.Add(_folder.File("new.db"), Entry("SELECT 1", 101));

        store.Load(_folder.File("1.db")).Should().BeEmpty();
        store.Load(_folder.File("0.db")).Should().HaveCount(2);
        store.Load(_folder.File("2.db")).Should().ContainSingle();
        store.Load(_folder.File("new.db")).Should().ContainSingle();
        using var json = JsonDocument.Parse(File.ReadAllText(store.Path));
        json.RootElement.GetProperty("databases").EnumerateObject().Should().HaveCount(50);
    }

    [Fact]
    public void An_entry_over_64_KB_or_without_sql_is_skipped()
    {
        var store = new QueryHistoryStore(_folder.File("query-history.json"));
        var database = _folder.File("a.db");
        var largest = "-- " + new string('x', QueryHistoryStore.MaxEntryBytes - 3);
        // é takes two bytes in UTF-8, so this is over the limit in fewer characters.
        var tooLarge = new string('é', (QueryHistoryStore.MaxEntryBytes / 2) + 1);

        store.Add(database, Entry(largest, 0));
        store.Add(database, Entry(tooLarge, 1));
        store.Add(database, Entry("  ", 2));

        store.Load(database).Should().ContainSingle().Which.Sql.Should().Be(largest);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("{\"version\": 0, \"databases\": {}}")]
    [InlineData("{\"version\": 1}")]
    [InlineData("{\"version\": 1, \"databases\": {\"a\": {\"entries\": [{\"sql\": 5}]}}}")]
    public void A_damaged_file_reads_as_empty_and_is_kept_as_a_backup_once_by_the_next_write(string content)
    {
        var path = _folder.File("query-history.json");
        File.WriteAllText(path, content);
        var store = new QueryHistoryStore(path);
        var database = _folder.File("a.db");

        store.Load(database).Should().BeEmpty();
        File.ReadAllText(path).Should().Be(content, "reading leaves the file alone");
        File.Exists(store.BackupPath).Should().BeFalse();

        store.Add(database, Entry("SELECT 1", 0));

        File.ReadAllText(store.BackupPath).Should().Be(content);
        new QueryHistoryStore(path).Load(database).Should().ContainSingle();

        store.Add(database, Entry("SELECT 2", 1));
        File.ReadAllText(store.BackupPath).Should().Be(content, "only the damaged file is backed up");
    }

    [Theory]
    [InlineData("REBUILD {password: 'hunter2'}")]
    [InlineData("rebuild { PassWord: \"hunter2\", collation: 'en-US/None' }")]
    [InlineData("SELECT 1;\nREBUILD {collation: 'en-US/None'};\nSELECT 2;")]
    [InlineData("REBUILD {\"PASSWORD\": 'hunter2'}")]
    [InlineData("INSERT INTO users VALUES {name: 'a', password: 'hunter2'}")]
    [InlineData("UPDATE users SET $.Password = 'hunter2'")]
    [InlineData("SELECT $ FROM users WHERE $.['password'] = 'hunter2'")]
    public void Sql_that_may_carry_a_password_is_never_stored_whether_it_ran_or_failed(string sql)
    {
        var path = _folder.File("query-history.json");
        var store = new QueryHistoryStore(path);
        var database = _folder.File("a.db");

        store.Add(database, Entry("SELECT 1", 0));
        store.Add(database, Entry(sql, 1))!.Select(entry => entry.Sql).Should().Equal("SELECT 1");
        store.Add(database, Entry(sql, 2, failed: true))!.Select(entry => entry.Sql).Should().Equal("SELECT 1");

        File.ReadAllText(path).Should().NotContainEquivalentOf("password").And.NotContain("hunter2").And.NotContainEquivalentOf("rebuild");
    }

    [Theory]
    [InlineData("SELECT '<b> & </b>' AS html")]
    [InlineData("SELECT 'café ünïcode 日本'")]
    [InlineData("SELECT \"quoted\" , 'back\\slash' , '\t tab'")]
    [InlineData("SELECT 'bell \u0001 nul \u0000 del \u007f'")]
    [InlineData("SELECT 'lone \ud800 surrogate'")]
    [InlineData("SELECT '\u2028 line separator \u2029'")]
    public void Sql_is_kept_readable_and_the_file_stays_valid_json(string sql)
    {
        var path = _folder.File("query-history.json");
        var database = _folder.File("a.db");

        new QueryHistoryStore(path).Add(database, Entry(sql, 0));

        using (JsonDocument.Parse(File.ReadAllText(path)))
        {
        }

        var read = new QueryHistoryStore(path).Load(database).Should().ContainSingle().Subject.Sql;
        if (!sql.Contains('\ud800', StringComparison.Ordinal))
        {
            read.Should().Be(sql);
        }

        if (sql.Contains("café", StringComparison.Ordinal) || sql.Contains("<b>", StringComparison.Ordinal))
        {
            File.ReadAllText(path).Should().Contain(sql.Split('\'')[1], "the SQL stays readable in the file");
        }
    }

    [Fact]
    public async Task Async_adds_run_off_the_calling_thread_in_the_order_they_were_called()
    {
        var store = new QueryHistoryStore(_folder.File("query-history.json"));
        var database = _folder.File("a.db");

        var adds = Enumerable.Range(0, 30).Select(i => store.AddAsync(database, Entry($"SELECT {i}", i))).ToList();
        await Task.WhenAll(adds);

        (await store.LoadAsync(database)).Select(entry => entry.Sql)
            .Should().Equal(Enumerable.Range(0, 30).Reverse().Select(i => $"SELECT {i}"));
    }

    [Fact]
    public void The_word_password_in_a_comment_only_is_kept()
    {
        var store = new QueryHistoryStore(_folder.File("query-history.json"));
        const string sql = "-- check the password policy\nSELECT $ FROM users";

        store.Add(_folder.File("a.db"), Entry(sql, 0)).Should().ContainSingle().Which.Sql.Should().Be(sql);
    }

    [Fact]
    public void A_stored_entry_with_a_password_is_dropped_on_load_and_from_the_next_write()
    {
        var path = _folder.File("query-history.json");
        var key = FilePaths.Normalize(_folder.File("a.db"));
        var file = new
        {
            version = 1,
            databases = new Dictionary<string, object>
            {
                [key] = new
                {
                    usedAt = Start,
                    entries = new[]
                    {
                        new { sql = "REBUILD {password: 'hunter2'}", ranAt = Start, failed = false },
                        new { sql = "SELECT 1", ranAt = Start, failed = false },
                    },
                },
            },
        };
        File.WriteAllText(path, System.Text.Json.JsonSerializer.Serialize(file));
        var store = new QueryHistoryStore(path);

        store.Load(key).Select(entry => entry.Sql).Should().Equal("SELECT 1");

        store.Add(_folder.File("b.db"), Entry("SELECT 2", 1));
        File.ReadAllText(path).Should().NotContain("hunter2");
        store.Load(key).Select(entry => entry.Sql).Should().Equal("SELECT 1");
    }

    [Fact]
    public void A_newer_version_is_neither_read_nor_replaced()
    {
        var path = _folder.File("query-history.json");
        const string content = "{\"version\": 2, \"databases\": {}, \"tags\": []}";
        File.WriteAllText(path, content);
        var store = new QueryHistoryStore(path);

        store.Load(_folder.File("a.db")).Should().BeEmpty();
        store.Add(_folder.File("a.db"), Entry("SELECT 1", 0)).Should().BeNull();

        File.ReadAllText(path).Should().Be(content);
        File.Exists(store.BackupPath).Should().BeFalse();
    }

    [Fact]
    public void A_database_keeps_at_most_1_MB_of_sql_dropping_the_oldest_first()
    {
        var store = new QueryHistoryStore(_folder.File("query-history.json"));
        var database = _folder.File("a.db");
        var size = 60 * 1024;

        for (var i = 0; i < 20; i++)
        {
            store.Add(database, Entry($"-- {i:D2}" + new string('x', size - 5), i));
        }

        var list = store.Load(database);
        list.Should().HaveCount(QueryHistoryStore.MaxDatabaseBytes / size);
        list[0].Sql.Should().StartWith("-- 19");
        list.Sum(entry => entry.Sql.Length).Should().BeLessThanOrEqualTo(QueryHistoryStore.MaxDatabaseBytes);
    }

    [Fact]
    public void The_file_keeps_within_its_budget_dropping_the_least_recently_used_databases_first()
    {
        var path = _folder.File("query-history.json");
        var store = new QueryHistoryStore(path, maxFileBytes: 64 * 1024);
        var sql = "-- " + new string('x', 20 * 1024);

        for (var i = 0; i < 5; i++)
        {
            store.Add(_folder.File($"{i}.db"), Entry(sql, i));
        }

        new FileInfo(path).Length.Should().BeLessThanOrEqualTo(64 * 1024);
        store.Load(_folder.File("4.db")).Should().ContainSingle();
        store.Load(_folder.File("3.db")).Should().ContainSingle();
        store.Load(_folder.File("0.db")).Should().BeEmpty("the least recently used database went first");
    }

    [Fact]
    public void Entries_that_are_not_usable_are_skipped_on_load()
    {
        var path = _folder.File("query-history.json");
        var key = FilePaths.Normalize(_folder.File("a.db"));
        var file = new
        {
            version = 1,
            databases = new Dictionary<string, object?>
            {
                [key] = new { usedAt = Start, entries = new object?[] { null, new { sql = "" }, new { sql = "SELECT 1", ranAt = Start, failed = false } } },
                ["other"] = null,
            },
        };
        File.WriteAllText(path, System.Text.Json.JsonSerializer.Serialize(file));

        new QueryHistoryStore(path).Load(key).Should().ContainSingle().Which.Sql.Should().Be("SELECT 1");
    }

    [Fact]
    public void A_file_that_cannot_be_read_now_is_never_replaced()
    {
        var path = _folder.File("query-history.json");
        var store = new QueryHistoryStore(path);
        var database = _folder.File("a.db");
        store.Add(database, Entry("SELECT 1", 0));
        var content = File.ReadAllText(path);

        using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            store.Add(database, Entry("SELECT 2", 1)).Should().BeNull("the history isn't known");
        }

        File.ReadAllText(path).Should().Be(content);
        File.Exists(store.BackupPath).Should().BeFalse();
    }

    [Fact]
    public async Task Two_stores_writing_at_once_take_turns_and_leave_valid_json()
    {
        // Two stores on one path stand for two Studio processes: only the lock file is shared.
        var path = _folder.File("query-history.json");
        var database = _folder.File("a.db");

        var stores = new[]
        {
            new QueryHistoryStore(path, lockTimeout: TimeSpan.FromMinutes(1)),
            new QueryHistoryStore(path, lockTimeout: TimeSpan.FromMinutes(1)),
        };
        using var together = new Barrier(stores.Length);

        await Task.WhenAll(stores.Select((store, s) => Task.Run(() =>
        {
            for (var i = 0; i < 40; i++)
            {
                // Both start each change at once, so they meet at the lock file.
                together.SignalAndWait();
                store.Add(database, Entry($"SELECT {s}, {i}", (s * 100) + i));
            }
        })));

        stores.Sum(store => store.LockWaits).Should().BePositive("the stores met at the lock file");

        using var json = JsonDocument.Parse(File.ReadAllText(path));
        json.RootElement.GetProperty("version").GetInt32().Should().Be(1);
        new QueryHistoryStore(path).Load(database).Should().HaveCount(80, "each change read the other's before it wrote");
        Directory.GetFiles(_folder.File(string.Empty), "*.tmp").Should().BeEmpty();
    }

    [Fact]
    public void A_history_that_cannot_be_written_does_not_throw()
    {
        // The parent of the history's folder is a file, so the folder can't be created.
        var blocker = _folder.File("blocker");
        File.WriteAllText(blocker, string.Empty);
        var store = new QueryHistoryStore(Path.Combine(blocker, "query-history.json"));

        store.Add(_folder.File("a.db"), Entry("SELECT 1", 0)).Should().ContainSingle();
        store.Load(_folder.File("a.db")).Should().BeEmpty();
    }

    [Fact]
    public void The_default_path_is_next_to_the_recent_files()
    {
        Path.GetDirectoryName(QueryHistoryStore.DefaultPath).Should().Be(Path.GetDirectoryName(RecentFilesStore.DefaultPath));
        Path.GetFileName(QueryHistoryStore.DefaultPath).Should().Be("query-history.json");
        new QueryHistoryStore().Path.Should().Be(QueryHistoryStore.DefaultPath);
    }

    private static QueryHistoryEntry Entry(string sql, int minutes, bool failed = false) =>
        new(sql, Start.AddMinutes(minutes), failed);

    private static IEnumerable<string> Names(JsonElement element) =>
        element.EnumerateObject().Select(property => property.Name);
}
