using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace PlainBytes.LiteDB.Studio.Features.SystemCollections;

/// <summary>The system collection tab. Shown for a <see cref="SystemCollectionViewModel"/> by the view locator.</summary>
public partial class SystemCollectionView : UserControl
{
    public SystemCollectionView()
    {
        InitializeComponent();
        ParameterBox.AddHandler(KeyDownEvent, OnParameterKeyDown, RoutingStrategies.Tunnel);
    }

    /// <summary>Enter in the parameter field loads.</summary>
    private void OnParameterKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || e.KeyModifiers != KeyModifiers.None || DataContext is not SystemCollectionViewModel tab)
        {
            return;
        }

        e.Handled = true;
        tab.LoadCommand.Execute(null);
    }
}
