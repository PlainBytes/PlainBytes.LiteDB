using AwesomeAssertions;
using PlainBytes.LiteDB.Studio.Services;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Services;

public sealed class DatabaseWorkerTests : IDisposable
{
    private readonly TempFolder _folder = new();
    private readonly LiteDatabase _database;

    public DatabaseWorkerTests() => _database = new LiteDatabase(_folder.File("worker.db"));

    public void Dispose()
    {
        _database.Dispose();
        _folder.Dispose();
    }

    [Fact]
    public async Task Work_runs_on_the_worker_thread_not_the_calling_thread()
    {
        using var worker = new DatabaseWorker("test", () => _database);

        var threadId = await worker.RunAsync(() => Environment.CurrentManagedThreadId);

        threadId.Should().Be(worker.ManagedThreadId);
        threadId.Should().NotBe(Environment.CurrentManagedThreadId);
    }

    [Fact]
    public async Task Work_runs_in_order_on_one_thread()
    {
        using var worker = new DatabaseWorker("test", () => _database);
        var seen = new List<(int Item, int Thread)>();

        var tasks = Enumerable.Range(0, 20)
            .Select(i => worker.RunAsync(() => seen.Add((i, Environment.CurrentManagedThreadId))))
            .ToArray();
        await Task.WhenAll(tasks);

        seen.Select(s => s.Item).Should().Equal(Enumerable.Range(0, 20));
        seen.Select(s => s.Thread).Distinct().Should().Equal(worker.ManagedThreadId);
    }

    [Fact]
    public async Task A_transaction_inside_one_work_item_stays_on_the_worker_thread()
    {
        using var worker = new DatabaseWorker("test", () => _database);

        var threads = await worker.RunAsync(database =>
        {
            var ids = new List<int>();
            database.BeginTrans().Should().BeTrue();
            ids.Add(Environment.CurrentManagedThreadId);
            database.GetCollection("items").Insert(new BsonDocument { ["n"] = 1 });
            ids.Add(Environment.CurrentManagedThreadId);
            database.Commit().Should().BeTrue();
            ids.Add(Environment.CurrentManagedThreadId);
            return ids;
        });

        threads.Should().AllBeEquivalentTo(worker.ManagedThreadId);
        (await worker.RunAsync(database => database.GetCollection("items").Count())).Should().Be(1);
    }

    [Fact]
    public async Task An_exception_faults_the_task_and_the_worker_keeps_running()
    {
        using var worker = new DatabaseWorker("test", () => _database);

        var failing = () => worker.RunAsync(new Action<LiteDatabase>(_ => throw new InvalidOperationException("boom")));

        await failing.Should().ThrowAsync<InvalidOperationException>().WithMessage("boom");
        (await worker.RunAsync(() => 42)).Should().Be(42);
        worker.IsRunning.Should().BeTrue();
    }

    [Fact]
    public async Task Dispose_finishes_queued_work_and_ends_the_thread()
    {
        var worker = new DatabaseWorker("test", () => _database);
        using var gate = new ManualResetEventSlim();
        var blocked = worker.RunAsync(() => gate.Wait());
        var queued = worker.RunAsync(() => 7);

        gate.Set();
        worker.Dispose();

        worker.IsRunning.Should().BeFalse();
        await blocked;
        (await queued).Should().Be(7);
    }

    [Fact]
    public async Task Work_after_dispose_faults_with_ObjectDisposedException()
    {
        var worker = new DatabaseWorker("test", () => _database);
        worker.Dispose();

        var late = () => worker.RunAsync(() => 1);

        await late.Should().ThrowAsync<ObjectDisposedException>();
    }
}
