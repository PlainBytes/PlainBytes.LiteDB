using AwesomeAssertions;
using PlainBytes.LiteDB.Studio.Services;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Services;

public sealed class FilePathsTests : IDisposable
{
    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void The_database_and_its_log_and_temp_files_are_the_database_however_they_are_spelled()
    {
        var database = _folder.CreateDatabase("data.db");
        var folder = Path.GetDirectoryName(database)!;
        var relative = Path.GetRelativePath(Environment.CurrentDirectory, database);

        FilePaths.IsDatabaseFile(database, database).Should().BeTrue();
        FilePaths.IsDatabaseFile(relative, database).Should().BeTrue();
        FilePaths.IsDatabaseFile(database + Path.DirectorySeparatorChar, database).Should().BeTrue();
        FilePaths.IsDatabaseFile(Path.Combine(folder, "x", "..", ".", "data.db"), database).Should().BeTrue();
        FilePaths.IsDatabaseFile(Path.Combine(folder, "data-log.db"), database).Should().BeTrue();
        FilePaths.IsDatabaseFile(Path.Combine(folder, "data-tmp.db"), database).Should().BeTrue();
        FilePaths.IsDatabaseFile(database, relative).Should().BeTrue();

        FilePaths.IsDatabaseFile(Path.Combine(folder, "data.json"), database).Should().BeFalse();
        FilePaths.IsDatabaseFile(Path.Combine(folder, "data-backup.db"), database).Should().BeFalse();
        FilePaths.IsDatabaseFile(Path.Combine(folder, "other", "data.db"), database).Should().BeFalse();
    }

    [Fact]
    public async Task An_open_database_and_its_files_are_refused_until_it_is_closed()
    {
        var database = _folder.CreateDatabase("data.db");
        var log = _folder.File("data-log.db");

        FilePaths.IsOpenDatabaseFile(database).Should().BeFalse();
        await using (var service = new DatabaseService(new ConnectionOptions(database)))
        {
            await service.OpenAsync();

            DatabaseService.OpenFilenames.Should().Contain(Path.GetFullPath(database));
            FilePaths.IsOpenDatabaseFile(database).Should().BeTrue();
            FilePaths.IsOpenDatabaseFile(log).Should().BeTrue();
            FilePaths.IsOpenDatabaseFile(_folder.File("data.json")).Should().BeFalse();
        }

        DatabaseService.OpenFilenames.Should().NotContain(Path.GetFullPath(database));
        FilePaths.IsOpenDatabaseFile(database).Should().BeFalse();
        FilePaths.IsOpenDatabaseFile(log).Should().BeFalse();
    }

    [Fact]
    public void Case_counts_only_where_the_file_system_ignores_it()
    {
        var database = _folder.CreateDatabase("data.db");
        var upper = Path.Combine(Path.GetDirectoryName(database)!, "DATA.DB");

        FilePaths.IsDatabaseFile(upper, database).Should().Be(OperatingSystem.IsWindows() || OperatingSystem.IsMacOS());
    }

    [Fact]
    public void A_symbolic_link_to_the_database_or_to_its_folder_is_the_database()
    {
        var database = _folder.CreateDatabase("data.db");
        var link = _folder.File("alias.db");
        var folderLink = _folder.File("folder-link");
        try
        {
            File.CreateSymbolicLink(link, database);
            Directory.CreateSymbolicLink(folderLink, Path.GetDirectoryName(database)!);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Windows needs developer mode or elevation to create a symbolic link.
            Assert.Skip($"Symbolic links can't be created here: {ex.Message}");
        }

        FilePaths.IsDatabaseFile(link, database).Should().BeTrue();
        FilePaths.IsDatabaseFile(database, link).Should().BeTrue("the database may be opened through the link");
        FilePaths.IsDatabaseFile(Path.Combine(folderLink, "data.db"), database).Should().BeTrue();

        // A file that does not exist yet is resolved through its folder.
        FilePaths.IsDatabaseFile(Path.Combine(folderLink, "data-log.db"), database).Should().BeTrue();
        FilePaths.IsDatabaseFile(Path.Combine(folderLink, "new.json"), database).Should().BeFalse();

        // Opened through the link, the engine names its log file after the link.
        FilePaths.IsDatabaseFile(_folder.File("alias-log.db"), link).Should().BeTrue();
    }
}
