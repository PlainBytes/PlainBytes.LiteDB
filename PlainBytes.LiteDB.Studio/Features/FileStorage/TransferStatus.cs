using System.Globalization;

namespace PlainBytes.LiteDB.Studio.Features.FileStorage;

/// <summary>One part of a <see cref="TransferStatus"/>: words, or a number to show in mono type.</summary>
public readonly record struct TransferStatusPart(string Text, bool IsNumber);

/// <summary>
/// A running upload or download in words, such as "Uploading report.pdf: 12.4 MB of 80.0 MB (15%)".
/// While the total is not known it shows only the bytes done, such as "Uploading report.pdf: 12.4 MB".
/// </summary>
/// <param name="Verb">What runs, such as "Uploading".</param>
/// <param name="FileName">The file being transferred.</param>
/// <param name="Progress">How far it has got.</param>
public sealed record TransferStatus(string Verb, string FileName, TransferProgress Progress)
{
    /// <summary>The words and numbers in order; the numbers show in mono type.</summary>
    public IReadOnlyList<TransferStatusPart> Parts
    {
        get
        {
            List<TransferStatusPart> parts =
            [
                new($"{Verb} {FileName}: ", false),
                new(FileStorageViewModel.FormatSize(Progress.BytesDone), true),
            ];

            if (Progress.Fraction is { } fraction)
            {
                // Down, so 100% shows only when every byte is done.
                var percent = (int)Math.Floor(fraction * 100);
                parts.Add(new(" of ", false));
                parts.Add(new(FileStorageViewModel.FormatSize(Progress.BytesTotal), true));
                parts.Add(new(" (", false));
                parts.Add(new(string.Create(CultureInfo.InvariantCulture, $"{percent}%"), true));
                parts.Add(new(")", false));
            }

            return parts;
        }
    }

    /// <summary>The whole status as one line of text.</summary>
    public string Text => string.Concat(Parts.Select(part => part.Text));
}
