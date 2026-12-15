using Avalonia.Controls;
using Avalonia.Interactivity;

namespace PlainBytes.LiteDB.Studio.Features.CollectionBrowser;

/// <summary>Asks a <see cref="ConfirmRequest"/>; <see cref="Confirmed"/> holds the answer once it closes.</summary>
public partial class ConfirmDialog : Window
{
    public ConfirmDialog()
    {
        InitializeComponent();
        Opened += (_, _) => CancelButton.Focus();
    }

    /// <summary>Whether the user chose the confirm button.</summary>
    public bool Confirmed { get; private set; }

    private void OnConfirm(object? sender, RoutedEventArgs e)
    {
        Confirmed = true;
        Close();
    }

    private void OnCancel(object? sender, RoutedEventArgs e) => Close();
}
