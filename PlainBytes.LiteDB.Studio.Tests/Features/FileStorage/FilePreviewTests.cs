using System.IO.Compression;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AwesomeAssertions;
using PlainBytes.LiteDB.Studio.Features.FileStorage;
using PlainBytes.LiteDB.Studio.Features.Workspace;
using PlainBytes.LiteDB.Studio.Services;
using PlainBytes.LiteDB.Studio.Shell;
using PlainBytes.LiteDB.Studio.Tests.Services;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Features.FileStorage;

public sealed class FilePreviewTests : IDisposable
{
    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [AvaloniaFact]
    public async Task Stored_text_json_and_images_preview_and_other_files_say_there_is_none()
    {
        var (shell, window) = Show();
        try
        {
            var tab = await OpenTabAsync(shell, _folder.File("files.db"));
            var png = Png(3, 2);
            var big = string.Concat(Enumerable.Repeat("0123456789abcdef", 100 * 1024 / 16));
            await UploadAsync(tab, "notes.txt", Encoding.UTF8.GetBytes("hello\nwörld"));
            await UploadAsync(tab, "data.json", Encoding.UTF8.GetBytes("{ \"a\": 1 }"));
            await UploadAsync(tab, "big.txt", Encoding.UTF8.GetBytes(big));
            await UploadAsync(tab, "bom.txt", [0xEF, 0xBB, 0xBF, .. "with a mark"u8]);
            await UploadAsync(tab, "utf16.txt", [0xFF, 0xFE, .. Encoding.Unicode.GetBytes("wide")]);
            await UploadAsync(tab, "bad.txt", [(byte)'a', 0xC3, 0x28, (byte)'b']);
            await UploadAsync(tab, "pixel.png", png);
            await UploadAsync(tab, "broken.png", [1, 2, 3]);
            await UploadAsync(tab, "blob.bin", RandomBytes(4096));
            await UploadAsync(tab, "huge.png", new byte[(int)FilePreviewViewModel.ImageLimit + 1]);
            await tab.LoadAsync();
            var preview = tab.Preview;

            preview.IsMessage.Should().BeTrue();
            preview.Message.Should().Be(FilePreviewViewModel.NoSelectionText);

            await SelectAsync(tab, "notes.txt");
            preview.IsText.Should().BeTrue();
            preview.FileName.Should().Be("notes.txt");
            preview.Text.Should().Be("hello\nwörld");
            preview.HasNote.Should().BeFalse("the whole file shows");

            // The engine stores .json files as application/octet-stream, so the name decides.
            await SelectAsync(tab, "data.json");
            tab.SelectedFile!.MimeType.Should().Be("application/octet-stream");
            preview.Text.Should().Be("{ \"a\": 1 }");

            await SelectAsync(tab, "big.txt");
            preview.IsText.Should().BeTrue();
            preview.Text.Should().Be(big[..FilePreviewViewModel.TextLimit]);
            preview.Note.Should().Be("First 64 KB of 100.0 KB");

            await SelectAsync(tab, "bom.txt");
            preview.Text.Should().Be("with a mark");

            await SelectAsync(tab, "utf16.txt");
            preview.Text.Should().Be("wide");

            await SelectAsync(tab, "bad.txt");
            preview.IsMessage.Should().BeTrue();
            preview.Message.Should().Be("No preview for text/plain");

            await SelectAsync(tab, "pixel.png");
            preview.IsImage.Should().BeTrue();
            preview.Image!.PixelSize.Should().Be(new PixelSize(3, 2));

            Dispatcher.UIThread.RunJobs();
            var view = window.GetVisualDescendants().OfType<FilePreviewView>().Single();
            var image = view.GetVisualDescendants().OfType<Image>().Single();
            image.IsEffectivelyVisible.Should().BeTrue();
            image.Source.Should().BeSameAs(preview.Image);

            await SelectAsync(tab, "broken.png");
            preview.Message.Should().Be("No preview for image/png");
            image.IsEffectivelyVisible.Should().BeFalse();

            await SelectAsync(tab, "huge.png");
            preview.Message.Should().Be("No preview for image/png", "images over 16 MB don't preview");

            await SelectAsync(tab, "blob.bin");
            preview.IsMessage.Should().BeTrue();
            preview.IsError.Should().BeFalse();
            preview.FileName.Should().Be("blob.bin");
            preview.Message.Should().Be("No preview for application/octet-stream");

            // Text shows in mono in the pane.
            await SelectAsync(tab, "notes.txt");
            Dispatcher.UIThread.RunJobs();
            var text = view.GetVisualDescendants().OfType<SelectableTextBlock>().Single(block => block.Name == "PreviewText");
            text.IsEffectivelyVisible.Should().BeTrue();
            text.Text.Should().Be("hello\nwörld");
            text.FontFamily.Should().Be(window.FindResource("FontMono"));
            text.TextWrapping.Should().Be(TextWrapping.Wrap, "a long line, such as minified JSON, wraps");

            // Two files selected show no preview.
            tab.Results.Select([0, 1]);
            preview.Message.Should().Be(FilePreviewViewModel.NoSelectionText);

            // Closing the tab releases the image shown.
            await SelectAsync(tab, "pixel.png");
            preview.Image.Should().NotBeNull();
            (await shell.CloseDocumentAsync(tab)).Should().BeTrue();
            preview.Image.Should().BeNull();
            preview.IsImage.Should().BeFalse();
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task A_selection_change_during_a_slow_read_shows_the_newest_file_only()
    {
        var (shell, window) = Show();
        using var gate = new ManualResetEventSlim();
        Task? blocker = null;
        try
        {
            var tab = await OpenTabAsync(shell, _folder.File("files.db"));
            await UploadAsync(tab, "a.txt", "first"u8.ToArray());
            await UploadAsync(tab, "b.txt", "second"u8.ToArray());
            await tab.LoadAsync();
            var texts = new List<string?>();
            tab.Preview.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(FilePreviewViewModel.Text))
                {
                    texts.Add(tab.Preview.Text);
                }
            };

            // The worker is busy, so a's read is still waiting when b is selected; it then finishes first.
            blocker = tab.Database.Worker.RunAsync(() => gate.Wait());
            tab.Results.Select([0]);
            tab.Preview.Message.Should().Be(FilePreviewViewModel.LoadingText);
            tab.Results.Select([1]);
            gate.Set();

            await UiWait.UntilAsync(() => tab.Preview.IsText);
            await tab.Database.Worker.RunAsync(() => { });
            Dispatcher.UIThread.RunJobs();

            tab.Preview.FileName.Should().Be("b.txt");
            tab.Preview.Text.Should().Be("second");
            texts.Should().NotContain("first", "a's read finished after b was selected");
        }
        finally
        {
            gate.Set();
            if (blocker is not null)
            {
                await blocker;
            }

            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [AvaloniaFact]
    public async Task Images_decode_scaled_down_and_huge_dimensions_show_no_preview()
    {
        // 3,000 × 2,000 decodes 1,024 wide, keeping its shape.
        using (var wide = FilePreviewViewModel.DecodeImage(BlankPng(3000, 2000)))
        {
            wide.Should().NotBeNull();
            wide!.PixelSize.Width.Should().Be(FilePreviewViewModel.ImageWidth);
            wide.PixelSize.Height.Should().BeInRange(682, 683);
        }

        // 20,000 × 20,000 is a few kilobytes as a file but 1.6 GB decoded, so it is not decoded.
        var huge = BlankPng(20_000, 20_000);
        huge.Length.Should().BeLessThan(1024 * 1024);
        FilePreviewViewModel.DecodeImage(huge).Should().BeNull();

        var (shell, window) = Show();
        try
        {
            var tab = await OpenTabAsync(shell, _folder.File("files.db"));
            await UploadAsync(tab, "huge.png", huge);
            await tab.LoadAsync();

            await SelectAsync(tab, "huge.png");

            tab.Preview.IsMessage.Should().BeTrue();
            tab.Preview.Message.Should().Be("No preview for image/png");
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    [Fact]
    public async Task A_read_that_finishes_after_dispose_is_dropped()
    {
        using var database = new LiteDatabase(new MemoryStream());
        var file = database.GetStorage<BsonValue>().Upload("a.txt", "a.txt", new MemoryStream("hello"u8.ToArray()));
        var read = new TaskCompletionSource<byte[]>();
        var preview = new FilePreviewViewModel((_, _) => read.Task);

        var showing = preview.ShowAsync(file);
        preview.Dispose();
        read.SetResult("hello"u8.ToArray());
        await showing;

        preview.IsText.Should().BeFalse();
        preview.Text.Should().BeNull();
    }

    [Fact]
    public async Task A_failed_read_shows_in_words()
    {
        using var database = new LiteDatabase(new MemoryStream());
        var file = database.GetStorage<BsonValue>().Upload("a.txt", "a.txt", new MemoryStream("hello"u8.ToArray()));
        var preview = new FilePreviewViewModel((_, _) => Task.FromException<byte[]>(new IOException("The chunks are missing.")));

        await preview.ShowAsync(file);

        preview.IsMessage.Should().BeTrue();
        preview.IsError.Should().BeTrue();
        preview.Message.Should().Be("The preview of a.txt could not be read. The chunks are missing.");
    }

    [Theory]
    [InlineData(new byte[] { 0x68, 0x69 }, false, "hi")]
    [InlineData(new byte[] { 0xEF, 0xBB, 0xBF, 0x68, 0x69 }, false, "hi")]
    [InlineData(new byte[] { 0xFE, 0xFF, 0x00, 0x68 }, false, "h")]
    // A character cut off at the end of a shortened file is dropped, not refused.
    [InlineData(new byte[] { 0x68, 0xC3 }, true, "h")]
    [InlineData(new byte[] { 0x68, 0xC3 }, false, null)]
    [InlineData(new byte[] { 0xFF, 0x68 }, false, null)]
    [InlineData(new byte[] { 0x68, 0x00, 0x69 }, false, null)]
    public void Text_decodes_as_UTF_8_or_by_its_byte_order_mark(byte[] bytes, bool isCut, string? expected)
    {
        FilePreviewViewModel.Decode(bytes, isCut).Should().Be(expected);
    }

    private static async Task SelectAsync(FileStorageViewModel tab, string id)
    {
        var index = tab.Files.ToList().FindIndex(file => file.Id.AsString == id);
        index.Should().BeGreaterThanOrEqualTo(0);
        tab.Results.Select([index]);
        await UiWait.UntilAsync(() => !(tab.Preview.IsMessage && tab.Preview.Message == FilePreviewViewModel.LoadingText));
    }

    private static Task UploadAsync(FileStorageViewModel tab, string name, byte[] content) =>
        tab.Store.UploadAsync(name, name, new MemoryStream(content), stop: TestContext.Current.CancellationToken);

    private static byte[] Png(int width, int height)
    {
        using var bitmap = new WriteableBitmap(new PixelSize(width, height), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul);
        using var stream = new MemoryStream();
        bitmap.Save(stream, new PngBitmapEncoderOptions());
        var bytes = stream.ToArray();
        bytes[..8].Should().Equal(new byte[] { 0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A });
        return bytes;
    }

    /// <summary>A valid PNG of white pixels, one bit each, so even huge dimensions compress to little.</summary>
    private static byte[] BlankPng(int width, int height)
    {
        using var png = new MemoryStream();
        png.Write([0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A]);

        var header = new byte[13];
        System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(header, width);
        System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), height);
        header[8] = 1; // bit depth
        header[9] = 0; // grayscale
        WriteChunk(png, "IHDR", header);

        using var pixels = new MemoryStream();
        using (var zlib = new ZLibStream(pixels, CompressionLevel.SmallestSize, leaveOpen: true))
        {
            // Each row: filter type 0, then the pixels, all white.
            var row = new byte[1 + ((width + 7) / 8)];
            row.AsSpan(1).Fill(0xFF);
            for (var y = 0; y < height; y++)
            {
                zlib.Write(row);
            }
        }

        WriteChunk(png, "IDAT", pixels.ToArray());
        WriteChunk(png, "IEND", []);
        return png.ToArray();
    }

    private static void WriteChunk(Stream png, string type, byte[] data)
    {
        var length = new byte[4];
        System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(length, data.Length);
        png.Write(length);
        byte[] typed = [.. Encoding.ASCII.GetBytes(type), .. data];
        png.Write(typed);
        var crc = new byte[4];
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(crc, Crc32(typed));
        png.Write(crc);
    }

    private static uint Crc32(byte[] bytes)
    {
        var crc = 0xFFFFFFFFu;
        foreach (var value in bytes)
        {
            crc ^= value;
            for (var bit = 0; bit < 8; bit++)
            {
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
            }
        }

        return ~crc;
    }

    private static byte[] RandomBytes(int length)
    {
        var bytes = new byte[length];
        new Random(7).NextBytes(bytes);
        return bytes;
    }

    private static (MainWindowViewModel Shell, MainWindow Window) Show()
    {
        var shell = new MainWindowViewModel([new WorkspaceFeature(), new FileStorageFeature(new NoDialogs())]);
        var window = new MainWindow { DataContext = shell };
        window.Show();
        return (shell, window);
    }

    private static async Task<FileStorageViewModel> OpenTabAsync(MainWindowViewModel shell, string file)
    {
        using (new LiteDatabase(file))
        {
        }

        await shell.OpenAsync(new ConnectionOptions(file));
        var database = shell.Workspace.Databases.Single().Database;
        var tab = await FileStorageFeature.OpenAsync(shell, database, FileStorageName.Default, dialogs: new NoDialogs());
        tab.Should().NotBeNull();
        Dispatcher.UIThread.RunJobs();
        return tab!;
    }

    private sealed class NoDialogs : IFileStorageDialogs
    {
        public Task ShowOpenAsync(OpenFileStorageViewModel viewModel) => Task.CompletedTask;

        public Task<bool> ConfirmAsync(ConfirmRequest request) => Task.FromResult(false);

        public Task ShowMetadataEditorAsync(MetadataEditorViewModel viewModel) => Task.CompletedTask;
    }
}
