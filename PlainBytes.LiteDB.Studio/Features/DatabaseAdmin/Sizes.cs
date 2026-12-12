using System.Globalization;

namespace PlainBytes.LiteDB.Studio.Features.DatabaseAdmin;

/// <summary>Sizes in words, for the database admin views.</summary>
internal static class Sizes
{
    private static readonly string[] Units = ["KB", "MB", "GB", "TB", "PB"];

    /// <summary>A size in bytes in words, such as "512 B" or "12.4 MB", in units of 1,024.</summary>
    public static string Format(long bytes)
    {
        if (bytes < 1024)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{bytes} B");
        }

        // The unit is chosen after rounding, so 1,048,575 bytes shows as 1.0 MB, not 1024.0 KB.
        var size = bytes / 1024.0;
        var unit = 0;
        while (Math.Round(size, 1, MidpointRounding.AwayFromZero) >= 1024 && unit < Units.Length - 1)
        {
            size /= 1024;
            unit++;
        }

        var rounded = Math.Round(size, 1, MidpointRounding.AwayFromZero);
        return string.Create(CultureInfo.InvariantCulture, $"{rounded:0.0} {Units[unit]}");
    }
}
