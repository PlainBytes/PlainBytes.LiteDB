using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Interactivity;

namespace PlainBytes.LiteDB.Studio.Features.SqlEditor;

/// <summary>
/// Asks whether to roll back a tab's open transaction and close the tab. Closing the dialog any
/// other way than "Roll back and close" keeps the tab and its transaction.
/// </summary>
public partial class ConfirmCloseDialog : Window
{
    private readonly TaskCompletionSource<bool> _result = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public ConfirmCloseDialog()
        : this("This tab")
    {
    }

    /// <param name="documentTitle">The tab's title, named in the message.</param>
    public ConfirmCloseDialog(string documentTitle)
    {
        ArgumentNullException.ThrowIfNull(documentTitle);

        InitializeComponent();
        MessageText.Text = $"{documentTitle} has an open transaction. Closing rolls back its changes.";
    }

    /// <summary>True once "Roll back and close" is chosen; false when the dialog closes any other way.</summary>
    public Task<bool> Result => _result.Task;

    /// <summary>
    /// Shows the dialog for the tab over the main window, or on its own without one, and returns
    /// whether to roll back and close. The default <see cref="SqlEditorViewModel"/> close prompt.
    /// </summary>
    public static async Task<bool> ShowAsync(SqlEditorViewModel query)
    {
        ArgumentNullException.ThrowIfNull(query);

        var dialog = new ConfirmCloseDialog(query.Title);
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
        _result.TrySetResult(false);
        base.OnClosed(e);
    }

    private void OnRollBack(object? sender, RoutedEventArgs e)
    {
        _result.TrySetResult(true);
        Close();
    }

    private void OnCancel(object? sender, RoutedEventArgs e) => Close();
}
