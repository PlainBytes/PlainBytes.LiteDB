using System.Collections.Concurrent;

namespace PlainBytes.LiteDB.Studio.Services;

/// <summary>
/// One long-lived background thread that runs database work one item at a time, in order.
/// LiteDB binds a transaction to the thread that started it, so work that shares a
/// transaction must run on the same worker. Never runs anything on the calling thread.
/// </summary>
public sealed class DatabaseWorker : IDisposable
{
    private readonly BlockingCollection<Action> _queue = new();
    private readonly Func<LiteDatabase> _database;
    private readonly Action<LiteDatabase>? _onStop;
    private readonly Thread _thread;
    private int _stopping;
    private int _disposed;

    /// <param name="name">The thread name, shown in debuggers.</param>
    /// <param name="database">Returns the database the work runs against, called on the worker thread.</param>
    /// <param name="onStop">
    /// Runs on the worker thread after the queued work is done and before the thread ends, for example
    /// to roll back a transaction left open on this thread. Its errors are ignored.
    /// </param>
    public DatabaseWorker(string name, Func<LiteDatabase> database, Action<LiteDatabase>? onStop = null)
    {
        ArgumentNullException.ThrowIfNull(database);

        _database = database;
        _onStop = onStop;
        _thread = new Thread(Drain) { IsBackground = true, Name = name };
        _thread.Start();
    }

    /// <summary>The managed thread id of the worker thread.</summary>
    public int ManagedThreadId => _thread.ManagedThreadId;

    /// <summary>Whether the worker thread is still alive.</summary>
    public bool IsRunning => _thread.IsAlive;

    /// <summary>Runs <paramref name="work"/> against the database on the worker thread.</summary>
    public Task<T> RunAsync<T>(Func<LiteDatabase, T> work)
    {
        ArgumentNullException.ThrowIfNull(work);
        return RunAsync(() => work(_database()));
    }

    /// <summary>Runs <paramref name="work"/> against the database on the worker thread.</summary>
    public Task RunAsync(Action<LiteDatabase> work)
    {
        ArgumentNullException.ThrowIfNull(work);
        return RunAsync(() => work(_database()));
    }

    /// <summary>Runs <paramref name="work"/> on the worker thread.</summary>
    public Task<T> RunAsync<T>(Func<T> work)
    {
        ArgumentNullException.ThrowIfNull(work);

        var completion = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);

        void Run()
        {
            try
            {
                completion.SetResult(work());
            }
            catch (Exception ex)
            {
                completion.SetException(ex);
            }
        }

        try
        {
            _queue.Add(Run);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ObjectDisposedException)
        {
            return Task.FromException<T>(new ObjectDisposedException(nameof(DatabaseWorker)));
        }

        return completion.Task;
    }

    /// <summary>Runs <paramref name="work"/> on the worker thread.</summary>
    public Task RunAsync(Action work)
    {
        ArgumentNullException.ThrowIfNull(work);
        return RunAsync(() =>
        {
            work();
            return true;
        });
    }

    /// <summary>
    /// Stops taking work without waiting: the queued work still runs, then the stop action, and
    /// the thread ends. Stopping several workers before waiting for any lets each one roll back
    /// its transaction, so a worker waiting for another one's lock can go on.
    /// </summary>
    public void Stop()
    {
        if (Interlocked.Exchange(ref _stopping, 1) == 0)
        {
            _queue.CompleteAdding();
        }
    }

    /// <summary>
    /// Stops taking work, lets the queued work finish, runs the stop action and waits for the thread to end.
    /// Every caller waits, even when another one is already disposing it, so a return always means
    /// the thread has ended. Called from the worker thread itself, it does not wait.
    /// </summary>
    public void Dispose()
    {
        Stop();

        if (Thread.CurrentThread == _thread)
        {
            return;
        }

        _thread.Join();
        if (Interlocked.Exchange(ref _disposed, 1) == 0)
        {
            _queue.Dispose();
        }
    }

    private void Drain()
    {
        foreach (var work in _queue.GetConsumingEnumerable())
        {
            work();
        }

        if (_onStop is null)
        {
            return;
        }

        try
        {
            _onStop(_database());
        }
        catch (Exception)
        {
            // Best effort: the database may already be closed.
        }
    }
}
