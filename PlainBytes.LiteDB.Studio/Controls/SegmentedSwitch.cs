using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;

namespace PlainBytes.LiteDB.Studio.Controls;

/// <summary>
/// The segmented <see cref="TabStrip"/> of PlainBytesTheme, bound to a value of the view model:
/// each <see cref="TabStripItem"/> has the value it stands for as its <c>Tag</c>. A plain strip
/// always selects an item and writes it back, which would choose the first view when the strip
/// loads or its data context changes. This one shows none when none matches, as Grid and JSON
/// while Text shows, and writes only what the user chooses.
/// </summary>
public sealed class SegmentedSwitch : TabStrip
{
    /// <summary>The value chosen.</summary>
    public static readonly StyledProperty<object?> ValueProperty =
        AvaloniaProperty.Register<SegmentedSwitch, object?>(nameof(Value), defaultBindingMode: BindingMode.TwoWay);

    private bool _showing;

    public SegmentedSwitch()
    {
        Classes.Add("segmented");
        SelectionMode = SelectionMode.Single;
        SelectionChanged += (_, _) => Choose();
    }

    /// <inheritdoc cref="ValueProperty"/>
    public object? Value
    {
        get => GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    protected override Type StyleKeyOverride => typeof(TabStrip);

    protected override void OnInitialized()
    {
        base.OnInitialized();
        ShowValue();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ValueProperty)
        {
            ShowValue();
        }
    }

    /// <summary>
    /// Takes the user's choice, then shows what the view model made of it, which the binding reads
    /// back. A Ctrl+click on the chosen item deselects it, which chooses nothing, so it is shown
    /// again.
    /// </summary>
    private void Choose()
    {
        if (_showing)
        {
            return;
        }

        if (SelectedItem is TabStripItem { Tag: { } value })
        {
            SetCurrentValue(ValueProperty, value);
        }

        ShowValue();
    }

    private void ShowValue()
    {
        _showing = true;
        try
        {
            SelectedItem = Value is { } value ? Items.OfType<TabStripItem>().FirstOrDefault(item => value.Equals(item.Tag)) : null;
        }
        finally
        {
            _showing = false;
        }
    }
}
