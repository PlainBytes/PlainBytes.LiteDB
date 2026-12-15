using AwesomeAssertions;
using PlainBytes.LiteDB.Studio.Services;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Services;

public sealed class DatabaseServiceTests : IDisposable
{
    private static readonly string[] SystemCollections = ["$database", "$cols", "$indexes", "$transactions"];

    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [Theory]
    [InlineData(ConnectionType.Direct)]
    [InlineData(ConnectionType.Shared)]
    public async Task A_plain_file_opens_and_lists_its_collections(ConnectionType connection)
    {
        var filename = _folder.CreateDatabase("plain.db", null, "orders", "customers");
        await using var service = new DatabaseService(new ConnectionOptions(filename) { Connection = connection });

        await service.OpenAsync();
        var collections = await service.GetCollectionsAsync();

        service.IsOpen.Should().BeTrue();
        collections.User.Should().Equal("customers", "orders");
        collections.System.Should().Contain(SystemCollections);
        collections.System.Should().OnlyContain(name => name.StartsWith('$'));
    }

    [Fact]
    public async Task An_encrypted_file_opens_with_its_password()
    {
        var filename = _folder.CreateDatabase("secret.db", "s3cret", "notes");
        await using var service = new DatabaseService(new ConnectionOptions(filename) { Password = "s3cret" });

        await service.OpenAsync();

        (await service.GetCollectionsAsync()).User.Should().Equal("notes");
    }

    [Fact]
    public async Task A_read_only_file_opens_and_refuses_writes()
    {
        var filename = _folder.CreateDatabase("readonly.db", null, "items");
        await using var service = new DatabaseService(new ConnectionOptions(filename) { ReadOnly = true });

        await service.OpenAsync();
        var write = () => service.Worker.RunAsync(database => database.GetCollection("items").Insert(new BsonDocument()));

        (await service.GetCollectionsAsync()).User.Should().Equal("items");
        await write.Should().ThrowAsync<Exception>();
    }

    [Fact]
    public async Task A_new_file_is_created_with_the_creation_options()
    {
        var filename = _folder.File("new.db");
        var options = new ConnectionOptions(filename) { Collation = "en-US/IgnoreCase", InitialSize = 8192 * 10 };
        await using var service = new DatabaseService(options);

        await service.OpenAsync();
        var collation = await service.Worker.RunAsync(database => database.Collation.ToString());

        collation.Should().Be("en-US/IgnoreCase");
        File.Exists(filename).Should().BeTrue();
    }

    [Fact]
    public async Task A_wrong_password_throws_a_readable_error_and_releases_everything()
    {
        var filename = _folder.CreateDatabase("secret.db", "s3cret", "notes");
        var service = new DatabaseService(new ConnectionOptions(filename) { Password = "wrong" });

        var open = () => service.OpenAsync();

        var error = (await open.Should().ThrowAsync<DatabaseOpenException>()).Which;
        error.Error.Should().Be(DatabaseOpenError.WrongPassword);
        error.Message.Should().Be("The password is wrong.");
        error.Filename.Should().Be(filename);
        service.IsOpen.Should().BeFalse();
        service.Worker.IsRunning.Should().BeFalse();

        using (var reopened = new LiteDatabase(new ConnectionString { Filename = filename, Password = "s3cret" }))
        {
            reopened.GetCollection("notes").Insert(new BsonDocument { ["n"] = 2 });
        }

        await service.DisposeAsync();
    }

    [Theory]
    [InlineData(ConnectionType.Direct)]
    [InlineData(ConnectionType.Shared)]
    public async Task A_wrong_password_throws_in_every_connection_mode(ConnectionType connection)
    {
        var filename = _folder.CreateDatabase("secret.db", "s3cret", "notes");
        await using var service = new DatabaseService(new ConnectionOptions(filename) { Password = "wrong", Connection = connection });

        var open = () => service.OpenAsync();

        (await open.Should().ThrowAsync<DatabaseOpenException>()).Which.Error.Should().Be(DatabaseOpenError.WrongPassword);
    }

    [Fact]
    public async Task A_missing_password_asks_for_one()
    {
        var filename = _folder.CreateDatabase("secret.db", "s3cret", "notes");

        var error = await OpenFailure(new ConnectionOptions(filename));

        error.Error.Should().Be(DatabaseOpenError.PasswordRequired);
        error.Message.Should().Contain("encrypted");
    }

    [Fact]
    public async Task A_password_on_a_plain_file_says_it_is_not_encrypted()
    {
        var filename = _folder.CreateDatabase("plain.db", null, "items");

        var error = await OpenFailure(new ConnectionOptions(filename) { Password = "x" });

        error.Error.Should().Be(DatabaseOpenError.NotEncrypted);
    }

    [Fact]
    public async Task A_file_that_is_not_a_database_says_so()
    {
        var filename = _folder.File("junk.db");
        await File.WriteAllBytesAsync(filename, Enumerable.Repeat((byte)7, 8192 * 2).ToArray(), TestContext.Current.CancellationToken);

        var error = await OpenFailure(new ConnectionOptions(filename));

        error.Error.Should().Be(DatabaseOpenError.NotADatabase);
    }

    [Fact]
    public async Task A_read_only_connection_to_a_missing_file_says_it_cannot_create_it()
    {
        var error = await OpenFailure(new ConnectionOptions(_folder.File("missing.db")) { ReadOnly = true });

        error.Error.Should().Be(DatabaseOpenError.FileNotFound);
        error.Message.Should().Contain("read-only");
    }

    [Fact]
    public async Task A_missing_folder_says_so()
    {
        var error = await OpenFailure(new ConnectionOptions(Path.Combine(_folder.File("nowhere"), "x.db")));

        error.Error.Should().Be(DatabaseOpenError.FolderNotFound);
    }

    [Fact]
    public async Task Two_databases_work_at_the_same_time()
    {
        var first = _folder.CreateDatabase("first.db", null, "a");
        var second = _folder.CreateDatabase("second.db", "pw", "b");
        await using var one = new DatabaseService(new ConnectionOptions(first));
        await using var two = new DatabaseService(new ConnectionOptions(second) { Password = "pw" });
        await Task.WhenAll(one.OpenAsync(), two.OpenAsync());

        await Task.WhenAll(
            one.Worker.RunAsync(database => InsertMany(database, "a", 200)),
            two.Worker.RunAsync(database => InsertMany(database, "b", 200)));

        one.Worker.ManagedThreadId.Should().NotBe(two.Worker.ManagedThreadId);
        (await one.Worker.RunAsync(database => database.GetCollection("a").Count())).Should().Be(201);
        (await two.Worker.RunAsync(database => database.GetCollection("b").Count())).Should().Be(201);
        (await one.GetCollectionsAsync()).User.Should().Equal("a");
        (await two.GetCollectionsAsync()).User.Should().Equal("b");
    }

    [Fact]
    public async Task A_created_worker_runs_on_its_own_thread_and_sees_committed_data()
    {
        var filename = _folder.CreateDatabase("workers.db", null, "items");
        await using var service = new DatabaseService(new ConnectionOptions(filename));
        await service.OpenAsync();
        var worker = service.CreateWorker();

        var committedOn = await worker.RunAsync(database =>
        {
            database.BeginTrans();
            database.GetCollection("items").Insert(new BsonDocument { ["n"] = 2 });
            database.Commit();
            return Environment.CurrentManagedThreadId;
        });
        var count = await service.Worker.RunAsync(database => database.GetCollection("items").Count());

        committedOn.Should().Be(worker.ManagedThreadId);
        worker.ManagedThreadId.Should().NotBe(service.Worker.ManagedThreadId);
        worker.ManagedThreadId.Should().NotBe(Environment.CurrentManagedThreadId);
        count.Should().Be(2);
    }

    [Fact]
    public async Task Dispose_ends_every_thread_and_releases_the_file()
    {
        var filename = _folder.CreateDatabase("close.db", null, "items");
        var service = new DatabaseService(new ConnectionOptions(filename));
        await service.OpenAsync();
        var first = service.CreateWorker();
        var second = service.CreateWorker();
        await second.RunAsync(database => database.BeginTrans());

        await service.DisposeAsync();

        service.IsOpen.Should().BeFalse();
        service.Worker.IsRunning.Should().BeFalse();
        first.IsRunning.Should().BeFalse();
        second.IsRunning.Should().BeFalse();
        var createWorker = () => service.CreateWorker();
        createWorker.Should().Throw<ObjectDisposedException>();

        await using var reopened = new DatabaseService(new ConnectionOptions(filename));
        await reopened.OpenAsync();
        (await reopened.GetCollectionsAsync()).User.Should().Equal("items");
    }

    [Fact]
    public async Task Close_does_not_wait_for_a_worker_queued_behind_a_later_workers_transaction()
    {
        var filename = _folder.CreateDatabase("blocked.db", null, "items");
        var service = new DatabaseService(new ConnectionOptions(filename));
        await service.OpenAsync();
        var waiting = service.CreateWorker();
        var holding = service.CreateWorker();
        await holding.RunAsync(database =>
        {
            database.BeginTrans();
            database.GetCollection("items").Insert(new BsonDocument { ["n"] = "uncommitted" });
        });

        // The earlier worker's write waits for the collection lock the later worker's transaction holds.
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var write = waiting.RunAsync(database =>
        {
            started.SetResult();
            database.GetCollection("items").Insert(new BsonDocument { ["n"] = "committed" });
        });
        await started.Task;
        await Task.Delay(300, TestContext.Current.CancellationToken);
        write.IsCompleted.Should().BeFalse("the write waits for the lock");

        // The engine's lock wait lasts a minute; a close that joins the waiting worker first waits that long.
        var close = service.CloseAsync();
        try
        {
            var finished = await Task.WhenAny(close, Task.Delay(TimeSpan.FromSeconds(15), TestContext.Current.CancellationToken));

            finished.Should().BeSameAs(close, "every transaction is rolled back before any worker is waited for");
            await close;
            await write;
            waiting.IsRunning.Should().BeFalse();
            holding.IsRunning.Should().BeFalse();
            service.Worker.IsRunning.Should().BeFalse();
        }
        finally
        {
            // A failure above must not leave the close running, the file registered or the folder held.
            await close.WaitAsync(TimeSpan.FromSeconds(90), CancellationToken.None);
        }

        await using var reopened = new DatabaseService(new ConnectionOptions(filename));
        await reopened.OpenAsync();
        var names = await reopened.Worker.RunAsync(database =>
            database.GetCollection("items").FindAll().Select(document => document["n"]).Where(n => n.IsString).Select(n => n.AsString).ToList());
        names.Should().Equal("committed");
    }

    [Fact]
    public async Task A_transaction_left_open_on_an_ended_worker_is_rolled_back()
    {
        var filename = _folder.CreateDatabase("abandoned.db", null, "items");
        await using var service = new DatabaseService(new ConnectionOptions(filename));
        await service.OpenAsync();
        var worker = service.CreateWorker();
        await worker.RunAsync(database =>
        {
            database.BeginTrans();
            database.GetCollection("items").Insert(new BsonDocument { ["n"] = "abandoned" });
        });

        worker.Dispose();
        await service.Worker.RunAsync(database => database.GetCollection("items").Insert(new BsonDocument { ["n"] = "after" }));

        worker.IsRunning.Should().BeFalse();
        (await service.Worker.RunAsync(database => database.GetCollection("items").Count())).Should().Be(2);
    }

    [Fact]
    public async Task A_shared_connection_runs_everything_on_the_default_worker()
    {
        var filename = _folder.CreateDatabase("shared.db", null, "items");
        await using var service = new DatabaseService(new ConnectionOptions(filename) { Connection = ConnectionType.Shared });
        await service.OpenAsync();

        var createWorker = () => service.CreateWorker();

        createWorker.Should().Throw<NotSupportedException>().WithMessage("*default worker*");
    }

    [Fact]
    public async Task Closing_while_opening_closes_the_file_and_releases_it()
    {
        var filename = _folder.CreateDatabase("race.db", null, "items");
        var service = new DatabaseService(new ConnectionOptions(filename));
        using var gate = new ManualResetEventSlim();
        var blocked = service.Worker.RunAsync(() => gate.Wait());

        var open = service.OpenAsync();
        var close = service.CloseAsync();
        gate.Set();
        await blocked;
        await close;

        var opening = () => open;
        await opening.Should().ThrowAsync<ObjectDisposedException>();
        service.IsOpen.Should().BeFalse();
        service.Worker.IsRunning.Should().BeFalse();

        await using var reopened = new DatabaseService(new ConnectionOptions(filename));
        await reopened.OpenAsync();
        await reopened.Worker.RunAsync(database => database.GetCollection("items").Insert(new BsonDocument()));
    }

    [Fact]
    public async Task The_same_file_cannot_be_open_twice()
    {
        var filename = _folder.CreateDatabase("twice.db", null, "items");
        await using var first = new DatabaseService(new ConnectionOptions(filename));
        await first.OpenAsync();
        var sameFileOtherSpelling = Path.Combine(Path.GetDirectoryName(filename)!, ".", "twice.db");

        var error = await OpenFailure(new ConnectionOptions(sameFileOtherSpelling) { ReadOnly = true });

        error.Error.Should().Be(DatabaseOpenError.AlreadyOpen);
        error.Message.Should().Be("This file is already open in the Studio.");
        first.IsOpen.Should().BeTrue();
    }

    [Fact]
    public async Task The_same_file_through_a_symbolic_link_cannot_be_open_twice()
    {
        var filename = _folder.CreateDatabase("target.db", null, "items");
        var link = _folder.File("link.db");
        try
        {
            File.CreateSymbolicLink(link, filename);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Assert.Skip("Creating symbolic links is not allowed here.");
        }

        await using var first = new DatabaseService(new ConnectionOptions(filename));
        await first.OpenAsync();

        (await OpenFailure(new ConnectionOptions(link))).Error.Should().Be(DatabaseOpenError.AlreadyOpen);
    }

    [Fact]
    public async Task A_closed_or_failed_open_releases_the_file_for_the_next_open()
    {
        var filename = _folder.CreateDatabase("release.db", "pw", "items");
        (await OpenFailure(new ConnectionOptions(filename) { Password = "wrong" })).Error.Should().Be(DatabaseOpenError.WrongPassword);

        var first = new DatabaseService(new ConnectionOptions(filename) { Password = "pw" });
        await first.OpenAsync();
        await first.DisposeAsync();

        await using var second = new DatabaseService(new ConnectionOptions(filename) { Password = "pw" });
        await second.OpenAsync();
        second.IsOpen.Should().BeTrue();
    }

    private static void InsertMany(LiteDatabase database, string collection, int count)
    {
        var documents = database.GetCollection(collection);
        for (var i = 0; i < count; i++)
        {
            documents.Insert(new BsonDocument { ["n"] = i });
        }
    }

    private static async Task<DatabaseOpenException> OpenFailure(ConnectionOptions options)
    {
        var service = new DatabaseService(options);
        var open = () => service.OpenAsync();

        var error = (await open.Should().ThrowAsync<DatabaseOpenException>()).Which;
        error.Message.Should().NotBeNullOrWhiteSpace();
        service.Worker.IsRunning.Should().BeFalse();
        await service.DisposeAsync();
        return error;
    }
}
