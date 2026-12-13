using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Interactivity;

namespace PlainBytes.LiteDB.Studio.Features.SqlEditor;

/// <summary>What to do with a tab's unsaved changes when it closes.</summary>
public enum UnsavedChoice
{
    /// <summary>Keep the tab open.</summary>
    Cancel,

    /// <summary>Save the text, then close.</summary>
    Save,

    /// <summary>Close without saving.</summary>
    DontSave,
}

/// <summary>
/// Asks whether to save a tab's changes before it closes. Closing the dialog any other way than
/// Save or Don't save, Escape among them, is Cancel and keeps the tab.
/// </summary>
public partial class ConfirmSaveDialog : Window
{
    private readonly TaskCompletionSource<UnsavedChoice> _result = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public ConfirmSaveDialog()
        : this("This tab")
    {
    }

    /// <param name="documentName">The tab's name, without the unsaved mark, named in the message.</param>
    public ConfirmSaveDialog(string documentName)
    {
        ArgumentNullException.ThrowIfNull(documentName);

        InitializeComponent();
        MessageText.Text = $"{documentName} has changes that are not saved. Closing without saving loses them.";
    }

    /// <summary>The choice, once the dialog closes.</summary>
    public Task<UnsavedChoice> Result => _result.Task;

    /// <summary>
    /// Shows the dialog for the tab over the main window, or on its own without one, and returns
    /// the choice. The default <see cref="SqlEditorViewModel"/> unsaved-changes prompt.
    /// </summary>
    public static async Task<UnsavedChoice> ShowAsync(SqlEditorViewModel query)
    {
        ArgumentNullException.ThrowIfNull(query);

        var dialog = new ConfirmSaveDialog(query.Name);
        if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime { MainWindow: { IsVisible: true } owner })
        {
            await dialog.ShowDialog(owner);
        }
        else
        {
            dialog.Show();
        }

        return await dialog.Result;
    }

    protected override void OnClosed(EventArgs e)
    {
        _result.TrySetResult(UnsavedChoice.Cancel);
        base.OnClosed(e);
    }

    private void OnSave(object? sender, RoutedEventArgs e) => Choose(UnsavedChoice.Save);

    private void OnDontSave(object? sender, RoutedEventArgs e) => Choose(UnsavedChoice.DontSave);

    private void OnCancel(object? sender, RoutedEventArgs e) => Close();

    private void Choose(UnsavedChoice choice)
    {
        _result.TrySetResult(choice);
        Close();
    }
}
