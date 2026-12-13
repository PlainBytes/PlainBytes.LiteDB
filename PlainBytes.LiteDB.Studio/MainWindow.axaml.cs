using Avalonia.Controls;
using Avalonia.Input;
using PlainBytes.LiteDB.Studio.Shell;

namespace PlainBytes.LiteDB.Studio;

public partial class MainWindow : Window
{
    /// <summary>Shown when the shutdown takes longer than <see cref="ShutdownNoticeDelay"/>.</summary>
    public const string SlowShutdownMessage = "Waiting for running queries to finish. Close the window again to quit now.";

    /// <summary>How long the shutdown runs before the window offers to quit at once.</summary>
    public static readonly TimeSpan ShutdownNoticeDelay = TimeSpan.FromSeconds(2);

    private bool _closeConfirmed;
    private bool _closePending;
    private bool _shutdownSlow;
    private bool _closed;

    public MainWindow() => InitializeComponent();

    /// <summary>
    /// Asks the documents that guard their closing first, again after any of them waited, until
    /// nothing changed or opened meanwhile (see <see cref="DocumentHostViewModel.CanCloseAllAsync"/>),
    /// then closes every document and database off the UI thread. The close is cancelled while that runs, and repeated once it is done.
    /// Closing again meanwhile doesn't ask twice; once the shutdown has run past
    /// <see cref="ShutdownNoticeDelay"/>, closing again quits at once. The worker threads are
    /// background threads and LiteDB recovers its log on the next open. When nothing needs waiting
    /// for, the window closes at once.
    /// </summary>
    protected override void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);

        if (e.Cancel || _closeConfirmed)
        {
            return;
        }

        if (_closePending)
        {
            e.Cancel = !_shutdownSlow;
            return;
        }

        if (DataContext is not MainWindowViewModel shell)
        {
            return;
        }

        Task? shutdown = null;
        if (!shell.Documents.OfType<ICloseGuard>().Any())
        {
            shutdown = shell.ShutdownAsync();
            if (shutdown.IsCompletedSuccessfully)
            {
                return;
            }
        }

        e.Cancel = true;
        _closePending = true;
        _ = ConfirmCloseAsync(shell, shutdown);
    }

    protected override void OnClosed(EventArgs e)
    {
        _closed = true;
        base.OnClosed(e);
    }

    /// <summary>
    /// Waits for the close guards and the shutdown, then closes the window. What they throw shows
    /// in the error banner and the window stays open.
    /// </summary>
    private async Task ConfirmCloseAsync(MainWindowViewModel shell, Task? shutdown)
    {
        try
        {
            if (shutdown is null)
            {
                if (!await shell.DocumentHost.CanCloseAllAsync())
                {
                    return;
                }

                shutdown = shell.ShutdownAsync();
            }

            if (!shutdown.IsCompleted && await Task.WhenAny(shutdown, Task.Delay(ShutdownNoticeDelay)) != shutdown)
            {
                _shutdownSlow = true;
                shell.ShowError(SlowShutdownMessage);
            }

            await shutdown;
        }
        catch (Exception ex)
        {
            if (!_closed)
            {
                shell.ShowError($"The Studio could not close. {ex.Message}");
            }

            return;
        }
        finally
        {
            _closePending = false;
            _shutdownSlow = false;
        }

        // Not from inside OnClosing, when everything finished at once.
        await Task.Yield();
        if (_closed)
        {
            return;
        }

        _closeConfirmed = true;
        Close();
        // If another handler cancelled the close, the window stays open and the next close asks again.
        _closeConfirmed = false;
    }

    /// <summary>Binds the shortcuts of the registered menu items, which the menu only displays.</summary>
    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);

        KeyBindings.Clear();
        if (DataContext is not MainWindowViewModel shell)
        {
            return;
        }

        foreach (var item in shell.Menus.SelectMany(menu => menu.Items))
        {
            if (item is { Gesture: { } gesture, Command: { } command })
            {
                KeyBindings.Add(new KeyBinding { Gesture = gesture, Command = command });
            }
        }
    }
}
