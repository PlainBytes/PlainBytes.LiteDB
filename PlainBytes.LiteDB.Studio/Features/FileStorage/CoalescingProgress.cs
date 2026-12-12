namespace PlainBytes.LiteDB.Studio.Features.FileStorage;

/// <summary>
/// Shows progress reported from any thread on the thread that created it, as
/// <see cref="Progress{T}"/> does, but keeps at most one report queued: a report made while the
/// previous one still waits replaces it, so a fast transfer doesn't flood the UI thread. The last
/// report is always shown.
/// </summary>
public sealed class CoalescingProgress<T> : IProgress<T>
{
    private readonly Action<T> _show;
    private readonly SynchronizationContext _context;
    private readonly Lock _gate = new();
    private T _latest = default!;
    private bool _queued;

    /// <param name="show">Shows a report, on the creating thread's synchronization context.</param>
    public CoalescingProgress(Action<T> show)
    {
        ArgumentNullException.ThrowIfNull(show);

        _show = show;
        _context = SynchronizationContext.Current ?? new SynchronizationContext();
    }

    public void Report(T value)
    {
        lock (_gate)
        {
            _latest = value;
            if (_queued)
            {
                return;
            }

            _queued = true;
        }

        _context.Post(static state => ((CoalescingProgress<T>)state!).ShowLatest(), this);
    }

    private void ShowLatest()
    {
        T latest;
        lock (_gate)
        {
            // Cleared together with the read, so a later report queues again and is shown too.
            latest = _latest;
            _queued = false;
        }

        _show(latest);
    }
}
