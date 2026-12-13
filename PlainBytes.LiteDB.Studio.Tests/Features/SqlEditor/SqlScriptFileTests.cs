using System.Text;
using AwesomeAssertions;
using PlainBytes.LiteDB.Studio.Features.SqlEditor;
using PlainBytes.LiteDB.Studio.Tests.Services;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Features.SqlEditor;

public sealed class SqlScriptFileTests : IDisposable
{
    private static readonly byte[] Bom = [0xEF, 0xBB, 0xBF];

    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void A_file_with_a_byte_order_mark_reads_without_it_and_saves_back_with_it()
    {
        var path = Write("bom.sql", [.. Bom, .. Encoding.UTF8.GetBytes("SELECT 'é';\r\nSELECT 2;")]);

        var script = SqlScriptFile.Read(path);

        script.Text.Should().Be("SELECT 'é';\r\nSELECT 2;");
        script.Format.Should().Be(new SqlScriptFormat(true, "\r\n"));

        SqlScriptFile.Save(path, script.Text + "\r\nSELECT 3;", script.Format);
        File.ReadAllBytes(path).Should().Equal([.. Bom, .. Encoding.UTF8.GetBytes("SELECT 'é';\r\nSELECT 2;\r\nSELECT 3;")]);
    }

    [Fact]
    public void A_file_without_a_byte_order_mark_saves_back_without_one()
    {
        var path = Write("plain.sql", Encoding.UTF8.GetBytes("SELECT 1;\n"));

        var script = SqlScriptFile.Read(path);

        script.Format.Should().Be(new SqlScriptFormat(false, "\n"));
        SqlScriptFile.Save(path, script.Text, script.Format);
        File.ReadAllBytes(path).Should().Equal(Encoding.UTF8.GetBytes("SELECT 1;\n"));
    }

    [Fact]
    public void A_save_writes_every_line_break_in_the_files_own_line_ending()
    {
        var path = Write("crlf.sql", Encoding.UTF8.GetBytes("SELECT 1;\r\nSELECT 2;"));
        var script = SqlScriptFile.Read(path);

        // A line added from the history, say, comes with \n.
        SqlScriptFile.Save(path, script.Text + "\nSELECT 3;\rSELECT 4;", script.Format);

        File.ReadAllText(path).Should().Be("SELECT 1;\r\nSELECT 2;\r\nSELECT 3;\r\nSELECT 4;");
    }

    [Fact]
    public void A_file_that_mixes_line_endings_saves_its_text_as_it_is()
    {
        var path = Write("mixed.sql", Encoding.UTF8.GetBytes("SELECT 1;\r\nSELECT 2;\nSELECT 3;"));

        var script = SqlScriptFile.Read(path);

        script.Format.LineEnding.Should().BeNull();
        SqlScriptFile.Save(path, script.Text, script.Format);
        File.ReadAllText(path).Should().Be("SELECT 1;\r\nSELECT 2;\nSELECT 3;");
    }

    [Fact]
    public void Only_carriage_returns_and_line_feeds_count_as_line_breaks()
    {
        SqlScriptFile.WithLineEnding("a\fb\u2028c\u0085d\ne", "\r\n").Should().Be("a\fb\u2028c\u0085d\r\ne");
        SqlScriptFile.LineEndingOf("a\fb\u2028c").Should().BeNull();
        SqlScriptFile.LineEndingOf("a\rb\rc").Should().Be("\r");
    }

    [Fact]
    public void A_new_script_saves_as_UTF8_without_a_byte_order_mark_and_its_line_breaks_as_typed()
    {
        var path = _folder.File("new.sql");

        SqlScriptFile.Save(path, "SELECT 'ő';\nSELECT 2;\r\n", SqlScriptFormat.New);

        File.ReadAllBytes(path).Should().Equal(Encoding.UTF8.GetBytes("SELECT 'ő';\nSELECT 2;\r\n"));
    }

    [Fact]
    public void A_save_replaces_the_file_and_leaves_no_temporary_file()
    {
        var path = Write("old.sql", Encoding.UTF8.GetBytes(new string('x', 10_000)));

        SqlScriptFile.Save(path, "SELECT 1;", SqlScriptFormat.New);

        File.ReadAllText(path).Should().Be("SELECT 1;");
        Directory.GetFiles(Path.GetDirectoryName(path)!).Should().Equal(path);
    }

    [Fact]
    public void A_save_that_fails_leaves_nothing_behind()
    {
        var path = Path.Combine(_folder.File("missing"), "script.sql");

        FluentActions.Invoking(() => SqlScriptFile.Save(path, "SELECT 1;", SqlScriptFormat.New))
            .Should().Throw<IOException>().WithMessage("The folder of script.sql doesn't exist.");

        Directory.GetFiles(Path.GetDirectoryName(_folder.File("x"))!).Should().BeEmpty();
    }

    [Fact]
    public void A_save_through_a_symbolic_link_writes_the_file_it_points_to()
    {
        if (OperatingSystem.IsWindows())
        {
            // Creating links needs developer mode or elevation there.
            return;
        }

        var target = Write("target.sql", Encoding.UTF8.GetBytes("SELECT 1;"));
        var link = _folder.File("link.sql");
        File.CreateSymbolicLink(link, target);

        SqlScriptFile.Save(link, "SELECT 2;", SqlScriptFormat.New);

        new FileInfo(link).LinkTarget.Should().Be(target, "the link stays a link");
        File.ReadAllText(target).Should().Be("SELECT 2;");
    }

    [Fact]
    public void A_save_keeps_the_files_permissions_also_through_a_symbolic_link()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        var path = Write("private.sql", Encoding.UTF8.GetBytes("SELECT 1;"));
        File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        var link = _folder.File("private-link.sql");
        File.CreateSymbolicLink(link, path);

        SqlScriptFile.Save(path, "SELECT 2;", SqlScriptFormat.New);
        File.GetUnixFileMode(path).Should().Be(UnixFileMode.UserRead | UnixFileMode.UserWrite);

        SqlScriptFile.Save(link, "SELECT 3;", SqlScriptFormat.New);
        File.GetUnixFileMode(path).Should().Be(UnixFileMode.UserRead | UnixFileMode.UserWrite);
        File.ReadAllText(path).Should().Be("SELECT 3;");
    }

    [Fact]
    public void A_read_only_file_is_refused_in_words_and_left_as_it_is()
    {
        var path = Write("locked.sql", Encoding.UTF8.GetBytes("SELECT 1;"));
        if (OperatingSystem.IsWindows())
        {
            File.SetAttributes(path, FileAttributes.ReadOnly);
        }
        else
        {
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.GroupRead | UnixFileMode.OtherRead);
        }

        try
        {
            FluentActions.Invoking(() => SqlScriptFile.Save(path, "SELECT 2;", SqlScriptFormat.New))
                .Should().Throw<UnauthorizedAccessException>().WithMessage("locked.sql is read-only.");

            File.ReadAllText(path).Should().Be("SELECT 1;");
            if (!OperatingSystem.IsWindows())
            {
                File.GetUnixFileMode(path).Should().Be(UnixFileMode.UserRead | UnixFileMode.GroupRead | UnixFileMode.OtherRead);
            }

            Directory.GetFiles(Path.GetDirectoryName(path)!).Should().Equal(path);
        }
        finally
        {
            File.SetAttributes(path, FileAttributes.Normal);
        }
    }

    [Fact]
    public void A_folder_that_may_not_be_written_is_named_by_the_script_not_the_temporary_file()
    {
        if (OperatingSystem.IsWindows() || Environment.UserName == "root")
        {
            return;
        }

        var folder = _folder.File("closed");
        Directory.CreateDirectory(folder);
        File.SetUnixFileMode(folder, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        try
        {
            FluentActions.Invoking(() => SqlScriptFile.Save(Path.Combine(folder, "new.sql"), "SELECT 1;", SqlScriptFormat.New))
                .Should().Throw<UnauthorizedAccessException>().WithMessage("The folder of new.sql may not be written.");
        }
        finally
        {
            File.SetUnixFileMode(folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
    }

    [Fact]
    public void Text_with_half_a_surrogate_pair_is_refused_in_words()
    {
        var path = _folder.File("broken.sql");

        FluentActions.Invoking(() => SqlScriptFile.Save(path, "SELECT '\uD800';", SqlScriptFormat.New))
            .Should().Throw<InvalidDataException>().WithMessage(SqlScriptFile.UnencodableText);
        File.Exists(path).Should().BeFalse();
    }

    [Fact]
    public void A_stream_that_never_ends_is_refused_after_5_MB()
    {
        using var endless = new EndlessStream();

        FluentActions.Invoking(() => SqlScriptFile.Read(endless))
            .Should().Throw<InvalidDataException>().WithMessage(SqlScriptFile.TooBigText);
        endless.Served.Should().Be(SqlScriptFile.MaxBytes + 1, "reading stops one byte past the cap");
    }

    [Fact]
    public void A_file_over_5_MB_is_refused()
    {
        var path = Write("big.sql", Encoding.UTF8.GetBytes(new string('x', (int)SqlScriptFile.MaxBytes + 1)));

        FluentActions.Invoking(() => SqlScriptFile.Read(path))
            .Should().Throw<InvalidDataException>().WithMessage(SqlScriptFile.TooBigText);

        File.WriteAllBytes(path, Encoding.UTF8.GetBytes(new string('x', (int)SqlScriptFile.MaxBytes)));
        SqlScriptFile.Read(path).Text.Should().HaveLength((int)SqlScriptFile.MaxBytes, "5 MB itself opens");
    }

    [Theory]
    [InlineData(new byte[] { 0x53, 0x45, 0xC3, 0x28 })]
    [InlineData(new byte[] { 0xFF, 0xFE, 0x53, 0x00 })]
    [InlineData(new byte[] { 0xFE, 0xFF, 0x00, 0x53 })]
    [InlineData(new byte[] { 0xEF, 0xBB, 0xBF, 0x80 })]
    public void A_file_that_is_not_UTF8_is_refused(byte[] bytes)
    {
        var path = Write("latin.sql", bytes);

        FluentActions.Invoking(() => SqlScriptFile.Read(path))
            .Should().Throw<InvalidDataException>().WithMessage(SqlScriptFile.NotUtf8Text);
    }

    [Fact]
    public void A_binary_file_is_refused()
    {
        var path = Write("data.bin", [0x50, 0x4B, 0x03, 0x04, 0x00, 0x00, 0x08, 0x00]);

        FluentActions.Invoking(() => SqlScriptFile.Read(path))
            .Should().Throw<InvalidDataException>().WithMessage(SqlScriptFile.BinaryText);
    }

    [Fact]
    public async Task Reading_and_saving_run_off_the_calling_thread()
    {
        var path = _folder.File("async.sql");

        await SqlScriptFile.SaveAsync(path, "SELECT 1;", SqlScriptFormat.New);

        (await SqlScriptFile.ReadAsync(path)).Should().Be(new SqlScriptContent("SELECT 1;", SqlScriptFormat.New));
    }

    /// <summary>A stream of spaces with no end and no length, as a device file reads.</summary>
    private sealed class EndlessStream : Stream
    {
        public long Served { get; private set; }

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            buffer.AsSpan(offset, count).Fill((byte)' ');
            Served += count;
            return count;
        }

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    private string Write(string name, byte[] bytes)
    {
        var path = _folder.File(name);
        File.WriteAllBytes(path, bytes);
        return path;
    }
}
