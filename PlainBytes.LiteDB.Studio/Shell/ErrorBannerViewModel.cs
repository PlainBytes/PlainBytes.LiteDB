using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace PlainBytes.LiteDB.Studio.Shell;

/// <summary>The error banner under the menu: the last error, until the user dismisses it.</summary>
public sealed partial class ErrorBannerViewModel : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsVisible))]
    public partial string? Message { get; private set; }

    public bool IsVisible => Message is not null;

    /// <summary>Shows the message, replacing the one shown.</summary>
    public void Show(string message)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(message);

        Message = message;
    }

    [RelayCommand]
    private void Dismiss() => Message = null;
}
