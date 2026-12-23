using System.Text;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using SkiaSharp;

namespace PlainBytes.LiteDB.Studio.Features.FileStorage;

/// <summary>What the preview pane shows.</summary>
public enum FilePreviewKind
{
    /// <summary>A message in words, such as "No preview for application/pdf".</summary>
    Message,

    /// <summary>The start of a text file, in mono.</summary>
    Text,

    /// <summary>A whole image.</summary>
    Image,
}

/// <summary>
/// Previews the selected file in a side pane. Text files show their first
/// <see cref="TextLimit"/> bytes as mono text, images up to <see cref="ImageLimit"/> show whole,
/// decoded at most <see cref="ImageWidth"/> pixels wide, and any other file says there is no
/// preview. Reading runs on the database's worker and decoding off the UI thread; when the
/// selection changes during a read, only the newest file shows. Use it on the UI thread, and
/// dispose it to release the image shown.
/// </summary>
/// <remarks>
/// Text is a file whose MIME type is <c>text/*</c>, JSON or XML, or, since the engine stores
/// <c>.json</c> files as <c>application/octet-stream</c>, whose name ends in <c>.json</c> or
/// <c>.xml</c>. It decodes as UTF-8, or as UTF-16 when it starts with a UTF-16 byte order mark; a
/// UTF-8 byte order mark is dropped. Bytes that aren't valid text in that encoding, or that hold
/// a NUL, show as no preview rather than as garbage.
/// </remarks>
public sealed partial class FilePreviewViewModel : ObservableObject, IDisposable
{
    /// <summary>The most bytes of a text file shown.</summary>
    public const int TextLimit = 64 * 1024;

    /// <summary>The largest image file shown.</summary>
    public const long ImageLimit = 16L * 1024 * 1024;

    /// <summary>The widest an image is decoded; a wider one is scaled down as it decodes.</summary>
    public const int ImageWidth = 1024;

    /// <summary>
    /// The most pixels an image may have. Some formats, such as PNG, decode at full size before
    /// they scale down, so a small file with huge dimensions would need gigabytes; such an image
    /// shows as no preview.
    /// </summary>
    public const long ImagePixelLimit = 50_000_000;

    /// <summary>Shown while nothing, or more than one file, is selected.</summary>
    public const string NoSelectionText = "No preview";

    /// <summary>What to do under <see cref="NoSelectionText"/>.</summary>
    public const string NoSelectionHint = "Select a file to preview it.";

    /// <summary>What to do with a file that has no preview.</summary>
    public const string NoPreviewHint = "Download the file to open it in another program.";

    /// <summary>Shown while the preview is read.</summary>
    public const string LoadingText = "Loading the preview";

    private static readonly string[] ImageTypes = ["image/png", "image/jpeg", "image/gif", "image/bmp", "image/webp"];

    private readonly Func<BsonValue, int, Task<byte[]>> _readHead;

    /// <summary>The file shown, or being read; a read that finishes for another file is dropped.</summary>
    private LiteFileInfo<BsonValue>? _file;

    private bool _isDisposed;

    /// <param name="readHead">Reads up to a number of bytes from the start of a file, off the UI thread.</param>
    public FilePreviewViewModel(Func<BsonValue, int, Task<byte[]>> readHead)
    {
        ArgumentNullException.ThrowIfNull(readHead);

        _readHead = readHead;
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsMessage), nameof(IsText), nameof(IsImage), nameof(IsEmpty))]
    public partial FilePreviewKind Kind { get; private set; }

    public bool IsMessage => Kind == FilePreviewKind.Message;

    public bool IsText => Kind == FilePreviewKind.Text;

    public bool IsImage => Kind == FilePreviewKind.Image;

    /// <summary>The file's name, or null when no file is shown.</summary>
    [ObservableProperty]
    public partial string? FileName { get; private set; }

    /// <summary>The message in words while <see cref="IsMessage"/>.</summary>
    [ObservableProperty]
    public partial string? Message { get; private set; } = NoSelectionText;

    /// <summary>The sentence under the <see cref="Message"/> while <see cref="IsEmpty"/>.</summary>
    [ObservableProperty]
    public partial string? Hint { get; private set; } = NoSelectionHint;

    /// <summary>Whether <see cref="Message"/> tells why the preview could not be read.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    public partial bool IsError { get; private set; }

    /// <summary>Whether <see cref="Message"/> tells that the preview is being read.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    public partial bool IsLoading { get; private set; }

    /// <summary>Whether there is nothing to preview: no file, or one without a preview.</summary>
    public bool IsEmpty => IsMessage && !IsLoading && !IsError;

    /// <summary>The text while <see cref="IsText"/>.</summary>
    [ObservableProperty]
    public partial string? Text { get; private set; }

    /// <summary>Under a shortened text, such as "First 64 KB of 1.2 MB"; null when the whole file shows.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNote))]
    public partial string? Note { get; private set; }

    public bool HasNote => Note is not null;

    /// <summary>The image while <see cref="IsImage"/>.</summary>
    [ObservableProperty]
    public partial Bitmap? Image { get; private set; }

    /// <summary>
    /// Shows <paramref name="file"/>, or the no-selection message for null. Showing the file
    /// already shown does nothing. Completes when this file shows or a newer one replaced it.
    /// </summary>
    public async Task ShowAsync(LiteFileInfo<BsonValue>? file)
    {
        if (_isDisposed || ReferenceEquals(file, _file))
        {
            return;
        }

        _file = file;
        if (file is null)
        {
            ShowMessage(null, NoSelectionText, NoSelectionHint);
            return;
        }

        var kind = KindOf(file);
        if (kind == FilePreviewKind.Message)
        {
            ShowNoPreview(file);
            return;
        }

        ShowMessage(file.Filename, LoadingText);
        IsLoading = true;
        try
        {
            if (kind == FilePreviewKind.Text)
            {
                var head = await _readHead(file.Id, TextLimit);
                var text = await Task.Run(() => Decode(head, file.Length > head.Length));
                if (!ReferenceEquals(_file, file))
                {
                    return;
                }

                if (text is null)
                {
                    ShowNoPreview(file);
                    return;
                }

                Clear();
                Text = text;
                Note = file.Length > head.Length
                    ? $"First 64 KB of {FileStorageViewModel.FormatSize(file.Length)}"
                    : null;
                Kind = FilePreviewKind.Text;
            }
            else
            {
                var bytes = await _readHead(file.Id, (int)file.Length);
                var image = await Task.Run(() => DecodeImage(bytes));
                if (!ReferenceEquals(_file, file))
                {
                    image?.Dispose();
                    return;
                }

                if (image is null)
                {
                    ShowNoPreview(file);
                    return;
                }

                Clear();
                Image = image;
                Kind = FilePreviewKind.Image;
            }
        }
        catch (Exception ex)
        {
            if (ReferenceEquals(_file, file))
            {
                ShowMessage(file.Filename, $"The preview of {file.Filename} could not be read. {ex.Message}");
                IsError = true;
            }
        }
    }

    /// <summary>Releases the image shown. A read still running is dropped when it finishes.</summary>
    public void Dispose()
    {
        _isDisposed = true;
        _file = null;
        ShowMessage(null, NoSelectionText, NoSelectionHint);
    }

    /// <summary>How the file previews, from its MIME type, name and size.</summary>
    public static FilePreviewKind KindOf(LiteFileInfo<BsonValue> file)
    {
        ArgumentNullException.ThrowIfNull(file);

        var mime = file.MimeType ?? string.Empty;
        if (ImageTypes.Contains(mime, StringComparer.OrdinalIgnoreCase))
        {
            return file.Length <= ImageLimit ? FilePreviewKind.Image : FilePreviewKind.Message;
        }

        return IsTextType(mime) || HasTextExtension(file.Filename) ? FilePreviewKind.Text : FilePreviewKind.Message;
    }

    /// <summary>
    /// Decodes the start of a file as text, or returns null if it isn't valid text. When
    /// <paramref name="isCut"/>, a character cut off at the end is dropped rather than refused.
    /// </summary>
    public static string? Decode(ReadOnlySpan<byte> bytes, bool isCut)
    {
        Encoding encoding;
        if (bytes.StartsWith((ReadOnlySpan<byte>)[0xEF, 0xBB, 0xBF]))
        {
            encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
            bytes = bytes[3..];
        }
        else if (bytes.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xFE]))
        {
            encoding = new UnicodeEncoding(bigEndian: false, byteOrderMark: false, throwOnInvalidBytes: true);
            bytes = bytes[2..];
        }
        else if (bytes.StartsWith((ReadOnlySpan<byte>)[0xFE, 0xFF]))
        {
            encoding = new UnicodeEncoding(bigEndian: true, byteOrderMark: false, throwOnInvalidBytes: true);
            bytes = bytes[2..];
        }
        else
        {
            encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
        }

        try
        {
            // Without a flush, the decoder keeps a cut-off character back instead of refusing it.
            var decoder = encoding.GetDecoder();
            var chars = new char[encoding.GetMaxCharCount(bytes.Length)];
            var count = decoder.GetChars(bytes, chars, flush: !isCut);
            var text = new string(chars, 0, count);
            return text.Contains('\0', StringComparison.Ordinal) ? null : text;
        }
        catch (DecoderFallbackException)
        {
            return null;
        }
    }

    private static bool IsTextType(string mime) =>
        mime.StartsWith("text/", StringComparison.OrdinalIgnoreCase)
        || mime.Equals("application/json", StringComparison.OrdinalIgnoreCase)
        || mime.Equals("application/xml", StringComparison.OrdinalIgnoreCase)
        || mime.EndsWith("+json", StringComparison.OrdinalIgnoreCase)
        || mime.EndsWith("+xml", StringComparison.OrdinalIgnoreCase);

    private static bool HasTextExtension(string? name) =>
        Path.GetExtension(name ?? string.Empty) is var extension
        && (extension.Equals(".json", StringComparison.OrdinalIgnoreCase) || extension.Equals(".xml", StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Decodes an image at most <see cref="ImageWidth"/> wide, or returns null if it doesn't decode
    /// or has more than <see cref="ImagePixelLimit"/> pixels. Its size is read from its header first.
    /// </summary>
    public static Bitmap? DecodeImage(byte[] bytes)
    {
        ArgumentNullException.ThrowIfNull(bytes);

        try
        {
            int width;
            using (var data = SKData.CreateCopy(bytes))
            using (var codec = SKCodec.Create(data))
            {
                if (codec is null || (long)codec.Info.Width * codec.Info.Height > ImagePixelLimit)
                {
                    return null;
                }

                width = codec.Info.Width;
            }

            using var stream = new MemoryStream(bytes, writable: false);
            return width > ImageWidth
                ? Bitmap.DecodeToWidth(stream, ImageWidth, BitmapInterpolationMode.HighQuality)
                : new Bitmap(stream);
        }
        catch (Exception)
        {
            // Bytes that don't decode show as no preview, as text that doesn't decode does.
            return null;
        }
    }

    private static string NoPreview(LiteFileInfo<BsonValue> file) =>
        $"No preview for {(string.IsNullOrEmpty(file.MimeType) ? "this file" : file.MimeType)}";

    private void ShowNoPreview(LiteFileInfo<BsonValue> file) => ShowMessage(file.Filename, NoPreview(file), NoPreviewHint);

    private void ShowMessage(string? fileName, string message, string? hint = null)
    {
        Clear();
        FileName = fileName;
        Message = message;
        Hint = hint;
        Kind = FilePreviewKind.Message;
    }

    private void Clear()
    {
        var image = Image;
        Image = null;
        image?.Dispose();
        Text = null;
        Note = null;
        IsError = false;
        IsLoading = false;
    }
}
