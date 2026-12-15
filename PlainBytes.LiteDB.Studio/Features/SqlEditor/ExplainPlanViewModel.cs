using Avalonia;

namespace PlainBytes.LiteDB.Studio.Features.SqlEditor;

/// <summary>
/// One line of a query plan: a key of the plan document with its value, or one item of a list,
/// indented by its depth.
/// </summary>
/// <param name="Depth">How deep it sits, from 0 for the plan's own keys.</param>
/// <param name="Name">The key, such as <c>index</c>, or empty for an item of a list.</param>
/// <param name="Value">The value as text, strings without quotes, or empty when its keys or items follow on their own lines.</param>
public sealed record ExplainPlanLine(int Depth, string Name, string Value)
{
    /// <summary>The indent of one level.</summary>
    public const double IndentWidth = 16;

    /// <summary>The line's left margin.</summary>
    public Thickness Indent => new(Depth * IndentWidth, 0, 0, 0);

    public bool HasName => Name.Length > 0;
}

/// <summary>
/// The plan of an EXPLAIN statement as an indented tree, a line per key: the collection, the
/// index LiteDB picked and its cost, the filters, the order, the fields it loads and the select.
/// LiteDB returns the plan as one document; see <c>QueryPlan.GetExecutionPlan</c>. Its
/// <c>snaphost</c> key, so spelled by the engine, shows as <see cref="SnapshotName"/>. Shown by
/// <see cref="ExplainPlanView"/>.
/// </summary>
public sealed class ExplainPlanViewModel
{
    /// <summary>How the plan's <c>snaphost</c> key shows: whether the query reads or writes.</summary>
    public const string SnapshotName = "snapshot";

    /// <summary>The engine's own spelling of the key, kept so the file format and the engine stay as they are.</summary>
    private const string EngineSnapshotName = "snaphost";

    /// <param name="plans">The documents the EXPLAIN returned, one plan each.</param>
    public ExplainPlanViewModel(IReadOnlyList<BsonDocument> plans)
    {
        ArgumentNullException.ThrowIfNull(plans);

        var lines = new List<ExplainPlanLine>();
        for (var index = 0; index < plans.Count; index++)
        {
            if (plans.Count == 1)
            {
                AddPlanKeys(lines, plans[index], 0);
                continue;
            }

            lines.Add(new ExplainPlanLine(0, $"Plan {index + 1}", string.Empty));
            AddPlanKeys(lines, plans[index], 1);
        }

        Lines = lines;
    }

    /// <summary>The tree's lines, top to bottom.</summary>
    public IReadOnlyList<ExplainPlanLine> Lines { get; }

    /// <summary>
    /// A plan for the values when the statement is an EXPLAIN that returned documents, otherwise
    /// null, as for a result where the Plan view does not apply.
    /// </summary>
    public static ExplainPlanViewModel? For(StatementResult? result) =>
        result is { Statement.Command: SqlCommand.Explain, Kind: StatementResultKind.Documents, Values.Count: > 0 }
            ? new ExplainPlanViewModel(result.Values.Select(value => value.AsDocument).ToList())
            : null;

    /// <summary>The plan's own keys, with the engine's misspelt one spelt right.</summary>
    private static void AddPlanKeys(List<ExplainPlanLine> lines, BsonDocument plan, int depth)
    {
        foreach (var (key, value) in plan)
        {
            Add(lines, key == EngineSnapshotName ? SnapshotName : key, value, depth);
        }
    }

    private static void AddKeys(List<ExplainPlanLine> lines, BsonDocument document, int depth)
    {
        foreach (var (key, value) in document)
        {
            Add(lines, key, value, depth);
        }
    }

    private static void Add(List<ExplainPlanLine> lines, string name, BsonValue value, int depth)
    {
        switch (value)
        {
            case { IsDocument: true } when value.AsDocument.Count > 0:
                lines.Add(new ExplainPlanLine(depth, name, string.Empty));
                AddKeys(lines, value.AsDocument, depth + 1);
                break;
            case { IsArray: true } when value.AsArray.Count > 0:
                lines.Add(new ExplainPlanLine(depth, name, string.Empty));
                foreach (var item in value.AsArray)
                {
                    Add(lines, string.Empty, item, depth + 1);
                }

                break;
            default:
                lines.Add(new ExplainPlanLine(depth, name, Text(value)));
                break;
        }
    }

    private static string Text(BsonValue value) => value is { IsString: true } ? value.AsString : JsonSerializer.Serialize(value ?? BsonValue.Null);
}
