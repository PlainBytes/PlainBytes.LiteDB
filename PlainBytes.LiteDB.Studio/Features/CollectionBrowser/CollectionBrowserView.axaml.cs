using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace PlainBytes.LiteDB.Studio.Features.CollectionBrowser;

public partial class CollectionBrowserView : UserControl
{
    public CollectionBrowserView()
    {
        InitializeComponent();
        FilterBox.AddHandler(KeyDownEvent, OnExpressionKeyDown, RoutingStrategies.Tunnel);
        SortBox.AddHandler(KeyDownEvent, OnExpressionKeyDown, RoutingStrategies.Tunnel);
    }

    /// <summary>Enter in the filter or sort box applies them.</summary>
    private void OnExpressionKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || e.KeyModifiers != KeyModifiers.None || DataContext is not CollectionBrowserViewModel browser)
        {
            return;
        }

        e.Handled = true;
        browser.ApplyCommand.Execute(null);
    }
}
