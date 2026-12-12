using Avalonia.Controls;
using Avalonia.Input;
using PlainBytes.LiteDB.Studio.Shell;

namespace PlainBytes.LiteDB.Studio;

public partial class MainWindow : Window
{
    private bool _closeConfirmed;
    private bool _closePending;

    public MainWindow() => InitializeComponent();

    /// <summary>
    /// Asks the documents that guard their closing first. The close is cancelled while they answer,
    /// and repeated once all of them agree. Closing again while they answer doesn't ask twice.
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
            e.Cancel = true;
            return;
        }

        if (DataContext is not MainWindowViewModel shell || !shell.Documents.OfType<ICloseGuard>().Any())
        {
            return;
        }

        e.Cancel = true;
        _closePending = true;
        _ = ConfirmCloseAsync(shell);
    }

    private async Task ConfirmCloseAsync(MainWindowViewModel shell)
    {
        bool canClose;
        try
        {
            canClose = await shell.DocumentHost.CanCloseAllAsync();
        }
        finally
        {
            _closePending = false;
        }

        if (!canClose)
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
