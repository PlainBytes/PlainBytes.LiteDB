using Avalonia.Controls;
using Avalonia.Interactivity;

namespace PlainBytes.LiteDB.Studio.Features.ImportExport;

/// <summary>Asks a question from a <see cref="ConfirmRequest"/>. Closes with true when confirmed and false otherwise.</summary>
public partial class ConfirmReplaceDialog : Window
{
    public ConfirmReplaceDialog() => InitializeComponent();

    /// <summary>Whether the user confirmed. False until then, and when the window closes any other way.</summary>
    public bool Confirmed { get; private set; }

    private void OnConfirm(object? sender, RoutedEventArgs e)
    {
        Confirmed = true;
        Close(true);
    }

    private void OnCancel(object? sender, RoutedEventArgs e) => Close(false);
}
