using AwesomeAssertions;
using PlainBytes.LiteDB.Studio.Services;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Services;

public sealed class RecentFilesStoreTests : IDisposable
{
    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void A_missing_file_reads_as_an_empty_list()
    {
        var store = new RecentFilesStore(_folder.File("missing/recent-files.json"));

        store.Load().Should().BeEmpty();
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("{\"filename\": 1}")]
    [InlineData("[{\"Filename\": 42}]")]
    [InlineData("[{\"Filename\": \"a.db\", \"Connection\": \"Teleport\"}]")]
    public void A_damaged_file_reads_as_an_empty_list_and_is_replaced_on_add(string content)
    {
        var path = _folder.File("recent-files.json");
        File.WriteAllText(path, content);
        var store = new RecentFilesStore(path);

        store.Load().Should().BeEmpty();

        store.Add(new ConnectionOptions(_folder.File("a.db")));
        new RecentFilesStore(path).Load().Should().ContainSingle();
    }

    [Fact]
    public void Entries_without_a_file_name_are_skipped()
    {
        var path = _folder.File("recent-files.json");
        File.WriteAllText(path, $"[null, {{\"Filename\": \"\"}}, {{\"Filename\": {System.Text.Json.JsonSerializer.Serialize(_folder.File("a.db"))}}}]");

        new RecentFilesStore(path).Load().Should().ContainSingle()
            .Which.Filename.Should().Be(_folder.File("a.db"));
    }

    [Fact]
    public void The_non_secret_options_survive_a_restart()
    {
        var path = _folder.File("recent-files.json");
        var options = new ConnectionOptions(_folder.File("app.db"))
        {
            ReadOnly = true,
            Connection = ConnectionType.Shared,
            Collation = "en-US/IgnoreCase",
            Upgrade = true,
            InitialSize = 8192 * 4,
            AutoRebuild = true,
        };

        new RecentFilesStore(path).Add(options);

        new RecentFilesStore(path).Load().Should().Equal(options);
    }

    [Fact]
    public void A_password_is_never_stored()
    {
        var path = _folder.File("recent-files.json");
        var store = new RecentFilesStore(path);

        store.Add(new ConnectionOptions(_folder.File("secret.db")) { Password = "s3cret-pa55" });

        File.ReadAllText(path).Should().NotContain("s3cret-pa55").And.NotContain("Password");
        new RecentFilesStore(path).Load().Should().ContainSingle().Which.Password.Should().BeNull();
    }

    [Fact]
    public void The_most_recent_file_comes_first()
    {
        var store = new RecentFilesStore(_folder.File("recent-files.json"));

        store.Add(new ConnectionOptions(_folder.File("a.db")));
        store.Add(new ConnectionOptions(_folder.File("b.db")));
        store.Add(new ConnectionOptions(_folder.File("a.db")) { ReadOnly = true });

        var list = store.Load();
        list.Select(options => Path.GetFileName(options.Filename)).Should().Equal("a.db", "b.db");
        list[0].ReadOnly.Should().BeTrue();
    }

    [Fact]
    public void One_file_spelled_two_ways_is_one_entry()
    {
        var store = new RecentFilesStore(_folder.File("recent-files.json"));
        var filename = _folder.File("a.db");
        var otherSpelling = Path.Combine(Path.GetDirectoryName(filename)!, ".", "sub", "..", "a.db");

        store.Add(new ConnectionOptions(filename));
        store.Add(new ConnectionOptions(otherSpelling));

        store.Load().Should().ContainSingle().Which.Filename.Should().Be(FilePaths.Normalize(filename));
    }

    [Fact]
    public void The_list_keeps_the_newest_ten()
    {
        var store = new RecentFilesStore(_folder.File("recent-files.json"));

        for (var i = 0; i < 12; i++)
        {
            store.Add(new ConnectionOptions(_folder.File($"{i}.db")));
        }

        var names = store.Load().Select(options => Path.GetFileName(options.Filename)).ToList();
        names.Should().HaveCount(RecentFilesStore.Capacity);
        names.Should().Equal(Enumerable.Range(2, 10).Reverse().Select(i => $"{i}.db"));
    }

    [Fact]
    public void A_long_hand_edited_list_is_cut_to_ten_on_load()
    {
        var path = _folder.File("recent-files.json");
        var entries = Enumerable.Range(0, 15).Select(i => new { Filename = _folder.File($"{i}.db") });
        File.WriteAllText(path, System.Text.Json.JsonSerializer.Serialize(entries));

        new RecentFilesStore(path).Load().Should().HaveCount(RecentFilesStore.Capacity);
    }

    [Fact]
    public void Remove_takes_the_file_out()
    {
        var store = new RecentFilesStore(_folder.File("recent-files.json"));
        store.Add(new ConnectionOptions(_folder.File("a.db")));
        store.Add(new ConnectionOptions(_folder.File("b.db")));

        store.Remove(_folder.File("a.db"));

        store.Load().Should().ContainSingle().Which.Filename.Should().EndWith("b.db");
    }

    [Fact]
    public void A_list_that_cannot_be_written_does_not_throw()
    {
        // The parent of the list's folder is a file, so the folder can't be created.
        var blocker = _folder.File("blocker");
        File.WriteAllText(blocker, string.Empty);
        var store = new RecentFilesStore(Path.Combine(blocker, "recent-files.json"));

        var list = store.Add(new ConnectionOptions(_folder.File("a.db")));

        list.Should().ContainSingle();
        store.Load().Should().BeEmpty();
    }

    [Fact]
    public void A_path_that_cannot_be_resolved_leaves_the_list_as_it_is()
    {
        var store = new RecentFilesStore(_folder.File("recent-files.json"));
        store.Add(new ConnectionOptions(_folder.File("a.db")));
        var loop = _folder.File("loop");
        try
        {
            File.CreateSymbolicLink(loop, loop);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Windows needs developer mode or elevation to create a symbolic link.
            Assert.Skip($"Symbolic links can't be created here: {ex.Message}");
        }

        var inLoop = Path.Combine(loop, "b.db");
        Action resolve = () => FilePaths.Normalize(inLoop);
        resolve.Should().Throw<IOException>();

        var added = store.Add(new ConnectionOptions(inLoop));
        var removed = store.Remove(inLoop);

        added.Should().ContainSingle().Which.Filename.Should().EndWith("a.db");
        removed.Should().ContainSingle();
        store.Load().Should().ContainSingle();
    }

    [Fact]
    public void Writing_leaves_no_temporary_files()
    {
        var store = new RecentFilesStore(_folder.File("recent-files.json"));

        store.Add(new ConnectionOptions(_folder.File("a.db")));
        store.Add(new ConnectionOptions(_folder.File("b.db")));

        Directory.GetFiles(Path.GetDirectoryName(store.Path)!, "*.tmp").Should().BeEmpty();
    }

    [Fact]
    public void The_default_path_is_in_the_app_data_folder()
    {
        RecentFilesStore.DefaultPath.Should().StartWith(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.DoNotVerify));
        new RecentFilesStore().Path.Should().Be(RecentFilesStore.DefaultPath);
    }
}
