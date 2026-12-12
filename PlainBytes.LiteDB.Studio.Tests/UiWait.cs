using Avalonia.Threading;

namespace PlainBytes.LiteDB.Studio.Tests;

internal static class UiWait
{
    /// <summary>Runs the UI jobs until the condition holds, for work that finishes on other threads.</summary>
    public static async Task UntilAsync(Func<bool> condition, int timeoutMilliseconds = 10_000)
    {
        var deadline = Environment.TickCount64 + timeoutMilliseconds;
        while (!condition())
        {
            if (Environment.TickCount64 > deadline)
            {
                throw new TimeoutException("The condition did not hold in time.");
            }

            Dispatcher.UIThread.RunJobs();
            await Task.Delay(10);
        }

        Dispatcher.UIThread.RunJobs();
    }
}
