using CommunityToolkit.Mvvm.ComponentModel;

namespace PlainBytes.LiteDB.Studio.Features.SqlEditor;

/// <summary>How a statement's documents or values show.</summary>
public enum ResultView
{
    /// <summary>A grid, the results view's own <c>Grid</c> mode.</summary>
    Grid,

    /// <summary>A JSON list, the results view's own <c>JSON</c> mode.</summary>
    Json,

    /// <summary>JSON text in code type, one value per line or indented.</summary>
    Text,

    /// <summary>The query plan of an EXPLAIN as an indented tree.</summary>
    Plan,
}

/// <summary>
/// The choice of a SQL tab's <see cref="ResultView"/>. It sits in the results view's toolbar as
/// its <c>ToolbarContent</c>, drawn by a data template in <see cref="SqlEditorView"/> as Text and
/// Plan beside the results view's own Grid and JSON. The name has no <c>ViewModel</c> suffix, so
/// the view locator does not take it.
/// </summary>
public sealed partial class ResultViewSwitch : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsGrid), nameof(IsJson), nameof(IsText), nameof(IsPlan))]
    public partial ResultView View { get; set; }

    /// <summary>Whether the Plan view applies, as for an EXPLAIN. The tab sets it with the selected result.</summary>
    [ObservableProperty]
    public partial bool HasPlan { get; set; }

    /// <summary>Whether the grid shows. Setting it true switches to the grid; false is ignored, as radio buttons send it.</summary>
    public bool IsGrid
    {
        get => View == ResultView.Grid;
        set => Choose(value, ResultView.Grid);
    }

    public bool IsJson
    {
        get => View == ResultView.Json;
        set => Choose(value, ResultView.Json);
    }

    public bool IsText
    {
        get => View == ResultView.Text;
        set => Choose(value, ResultView.Text);
    }

    public bool IsPlan
    {
        get => View == ResultView.Plan;
        set => Choose(value, ResultView.Plan);
    }

    private void Choose(bool chosen, ResultView view)
    {
        if (chosen)
        {
            View = view;
        }
    }
}
