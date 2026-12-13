using System.Text.RegularExpressions;
using Avalonia.Controls;
using Avalonia.Media;
using AvaloniaEdit.Highlighting;
using AvaloniaEdit.Rendering;

namespace PlainBytes.LiteDB.Studio.Features.SqlEditor;

/// <summary>
/// LiteDB SQL highlighting, built in code from <see cref="SqlLanguage"/>: keywords, strings,
/// numbers, <c>@</c> parameters and <c>--</c> comments. The colours are the style tokens, looked
/// up on the editor, so they follow the theme. Strings are the one magenta accent; numbers stay ink.
/// </summary>
public sealed class SqlHighlighting : IHighlightingDefinition
{
    public const string KeywordColor = "Keyword";
    public const string StringColor = "String";
    public const string NumberColor = "Number";
    public const string ParameterColor = "Parameter";
    public const string CommentColor = "Comment";

    private readonly Dictionary<string, HighlightingColor> _colors;

    private SqlHighlighting()
    {
        var keyword = Color(KeywordColor, "IndigoBrush");
        var text = Color(StringColor, "MagentaBrush");
        var number = Color(NumberColor, "InkBrush");
        var parameter = Color(ParameterColor, "IndigoBrush");
        var comment = Color(CommentColor, "InkMutedBrush");
        _colors = new[] { keyword, text, number, parameter, comment }.ToDictionary(color => color.Name, StringComparer.Ordinal);

        MainRuleSet = new HighlightingRuleSet { Name = "SQL" };
        // Spans, not rules: rules only apply between spans, so a -- inside a string stays a string.
        MainRuleSet.Spans.Add(Span(new Regex("--"), new Regex("$"), comment));
        // A backslash escapes the next character in a string, as LiteDB reads it: a span of its own,
        // so the escaped quote can't end the string.
        var inString = new HighlightingRuleSet { Name = "String" };
        inString.Spans.Add(Span(new Regex(@"\\"), new Regex("."), text));
        MainRuleSet.Spans.Add(Span(new Regex("'"), new Regex("'"), text, inString));
        MainRuleSet.Spans.Add(Span(new Regex("\""), new Regex("\""), text, inString));
        MainRuleSet.Rules.Add(new HighlightingRule { Regex = new Regex("@" + SqlLanguage.WordPartClass + "*"), Color = parameter });
        MainRuleSet.Rules.Add(new HighlightingRule { Regex = Words(SqlLanguage.Keywords), Color = keyword });
        MainRuleSet.Rules.Add(new HighlightingRule
        {
            Regex = new Regex(@"(?<![" + SqlLanguage.WordPartChars + @".])\d+(\.\d+)?([eE][+-]?\d+)?(?!" + SqlLanguage.WordPartClass + ")"),
            Color = number,
        });
    }

    /// <summary>The one definition, shared by every editor.</summary>
    public static SqlHighlighting Instance { get; } = new();

    public string Name => "LiteDB SQL";

    public HighlightingRuleSet MainRuleSet { get; }

    public IEnumerable<HighlightingColor> NamedHighlightingColors => _colors.Values;

    public IDictionary<string, string> Properties { get; } = new Dictionary<string, string>(StringComparer.Ordinal);

    public HighlightingRuleSet? GetNamedRuleSet(string name) =>
        string.IsNullOrEmpty(name) || name == MainRuleSet.Name ? MainRuleSet : null;

    public HighlightingColor? GetNamedColor(string name) => _colors.GetValueOrDefault(name);

    /// <summary>Matches any of the words, in any case, but not inside a longer word or a path such as <c>$.from</c>.</summary>
    private static Regex Words(IEnumerable<string> words) =>
        new(
            "(?<![" + SqlLanguage.WordPartChars + ".])(?:" + string.Join('|', words.OrderByDescending(word => word.Length).Select(Regex.Escape)) + ")(?!" + SqlLanguage.WordPartClass + ")",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static HighlightingColor Color(string name, string brushKey) =>
        new() { Name = name, Foreground = new ResourceBrush(brushKey) };

    private static HighlightingSpan Span(Regex start, Regex end, HighlightingColor color, HighlightingRuleSet? ruleSet = null) =>
        new()
        {
            StartExpression = start,
            EndExpression = end,
            SpanColor = color,
            SpanColorIncludesStart = true,
            SpanColorIncludesEnd = true,
            RuleSet = ruleSet,
        };

    /// <summary>A brush from a resource, looked up on the editor's text view in its current theme.</summary>
    private sealed class ResourceBrush(string key) : HighlightingBrush
    {
        public override IBrush? GetBrush(ITextRunConstructionContext context)
        {
            var view = context.TextView;
            return view.TryFindResource(key, view.ActualThemeVariant, out var value) ? value as IBrush : null;
        }

        public override string ToString() => key;
    }
}
