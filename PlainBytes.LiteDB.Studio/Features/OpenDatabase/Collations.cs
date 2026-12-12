using System.Globalization;

namespace PlainBytes.LiteDB.Studio.Features.OpenDatabase;

/// <summary>The cultures a new database can use for its collation.</summary>
public static class Collations
{
    private static readonly Lazy<IReadOnlyList<string>> CultureNames = new(FindCultures);

    /// <summary>The culture names the engine accepts, sorted.</summary>
    public static IReadOnlyList<string> Cultures => CultureNames.Value;

    /// <summary>Whether the engine accepts a collation for this culture.</summary>
    public static bool IsKnownCulture(string culture)
    {
        if (string.IsNullOrWhiteSpace(culture) || culture.Contains('/', StringComparison.Ordinal))
        {
            return false;
        }

        try
        {
            _ = new Collation(culture + "/" + CompareOptions.None);
            return true;
        }
        catch (Exception ex) when (ex is LiteException or ArgumentException)
        {
            return false;
        }
    }

    private static IReadOnlyList<string> FindCultures() =>
        CultureInfo.GetCultures(CultureTypes.AllCultures)
            .Select(culture => culture.Name)
            .Where(name => name.Length > 0 && IsKnownCulture(name))
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToList();
}
