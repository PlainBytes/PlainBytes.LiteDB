using System.Text;
using AwesomeAssertions;
using PlainBytes.LiteDB.Studio.Features.ImportExport;
using PlainBytes.LiteDB.Studio.Services;
using PlainBytes.LiteDB.Studio.Tests.Services;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Features.ImportExport;

public sealed class ExportViewModelTests : IAsyncLifetime
{
    private readonly TempFolder _folder = new();
    private readonly FakePicker _picker = new();
    private readonly List<ConfirmRequest> _questions = [];
    private bool _replace;
    private DatabaseService _database = null!;

    public async ValueTask InitializeAsync() => _database = await Open(ConnectionType.Direct);

    public async ValueTask DisposeAsync()
    {
        await _database.DisposeAsync();
        _folder.Dispose();
    }

    [Fact]
    public void It_starts_with_json_utf8_a_header_and_no_file()
    {
        var viewModel = Create();

        viewModel.Title.Should().Be("Export orders");
        viewModel.Format.Should().Be(TransferFormat.Json);
        viewModel.IsJson.Should().BeTrue();
        viewModel.IsCsv.Should().BeFalse();
        viewModel.Encoding.Should().Be("utf-8");
        viewModel.Encodings.Should().Contain(["utf-8", "utf-16", "us-ascii"]);
        viewModel.Pretty.Should().BeFalse();
        viewModel.Header.Should().BeTrue();
        viewModel.Delimiter.Value.Should().Be(',');
        ExportViewModel.Delimiters.Select(choice => choice.Value).Should().Equal(',', ';', '\t', '|');
        viewModel.Filename.Should().BeNull();
        viewModel.FileText.Should().Be("No file chosen");
        viewModel.CloseText.Should().Be("Cancel");
        viewModel.HasError.Should().BeFalse();
        viewModel.HasResultText.Should().BeFalse();
    }

    [Fact]
    public async Task Export_without_a_file_says_to_choose_one()
    {
        var viewModel = Create();

        await viewModel.ExportCommand.ExecuteAsync(null);

        viewModel.Error.Should().Be(ExportViewModel.NoFileMessage);
        viewModel.Exported.Should().BeNull();
    }

    [Fact]
    public async Task Browse_suggests_the_collection_name_with_the_format_extension()
    {
        var viewModel = Create();
        _picker.Answer = null;

        await viewModel.BrowseCommand.ExecuteAsync(null);
        viewModel.IsCsv = true;
        await viewModel.BrowseCommand.ExecuteAsync(null);

        _picker.Asked.Should().Equal(("orders.json", TransferFormat.Json), ("orders.csv", TransferFormat.Csv));
        viewModel.Filename.Should().BeNull();
    }

    [Fact]
    public async Task A_system_collection_suggests_a_name_without_the_dollar()
    {
        var viewModel = new ExportViewModel(_database, ExportSource.FromCollection("$cols"), "$cols", _picker, Confirm);

        await viewModel.BrowseCommand.ExecuteAsync(null);

        _picker.Asked.Single().Name.Should().Be("cols.json");
    }

    [Fact]
    public void The_file_shows_by_its_name()
    {
        var viewModel = Create();

        viewModel.Filename = _folder.File("suppliers.csv");

        viewModel.FileText.Should().Be("suppliers.csv");
        viewModel.Filename.Should().Be(_folder.File("suppliers.csv"), "the full path is still the one written");
    }

    [Fact]
    public async Task Changing_the_format_changes_the_chosen_file_extension()
    {
        var viewModel = Create();
        _picker.Answer = _folder.File("out.json");
        await viewModel.BrowseCommand.ExecuteAsync(null);

        viewModel.IsCsv = true;
        viewModel.Filename.Should().Be(_folder.File("out.csv"));
        viewModel.FileText.Should().Be("out.csv");

        viewModel.Filename = _folder.File("out.txt");
        viewModel.IsJson = true;
        viewModel.Filename.Should().Be(_folder.File("out.txt"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_switched_file_that_exists_is_replaced_only_when_the_user_agrees(bool replace)
    {
        await Seed("orders", 1);
        await File.WriteAllTextAsync(_folder.File("orders.json"), "json", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(_folder.File("orders.csv"), "keep", TestContext.Current.CancellationToken);
        var viewModel = Create();
        _picker.Answer = _folder.File("orders.json");
        await viewModel.BrowseCommand.ExecuteAsync(null);
        viewModel.IsCsv = true;
        _replace = replace;

        await viewModel.ExportCommand.ExecuteAsync(null);

        _questions.Should().Equal(new ConfirmRequest("Replace file", "orders.csv already exists. Replace it?", "Replace", "Keep the file"));
        viewModel.IsBusy.Should().BeFalse();
        viewModel.HasError.Should().BeFalse();
        var csv = await File.ReadAllTextAsync(_folder.File("orders.csv"), TestContext.Current.CancellationToken);
        if (replace)
        {
            viewModel.ResultText.Should().Be("Exported 1 document to orders.csv.");
            csv.Should().StartWith("_id,name");

            await viewModel.ExportCommand.ExecuteAsync(null);
            _questions.Should().HaveCount(1, "the user already agreed to replace this file");
        }
        else
        {
            viewModel.HasResultText.Should().BeFalse();
            viewModel.Exported.Should().BeNull();
            csv.Should().Be("keep");
        }
    }

    [Fact]
    public async Task A_picked_file_that_exists_is_asked_about_since_not_every_picker_asks()
    {
        await Seed("orders", 1);
        await File.WriteAllTextAsync(_folder.File("orders.json"), "old", TestContext.Current.CancellationToken);
        var viewModel = Create();
        _picker.Answer = _folder.File("orders.json");
        await viewModel.BrowseCommand.ExecuteAsync(null);
        _replace = true;

        await viewModel.ExportCommand.ExecuteAsync(null);

        _questions.Should().ContainSingle().Which.Message.Should().Be("orders.json already exists. Replace it?");
        viewModel.ResultText.Should().Be("Exported 1 document to orders.json.");
    }

    [Fact]
    public async Task A_new_picked_file_is_not_asked_about()
    {
        await Seed("orders", 1);
        var viewModel = Create();
        _picker.Answer = _folder.File("orders.json");
        await viewModel.BrowseCommand.ExecuteAsync(null);

        await viewModel.ExportCommand.ExecuteAsync(null);

        _questions.Should().BeEmpty();
        viewModel.ResultText.Should().Be("Exported 1 document to orders.json.");
    }

    [Fact]
    public async Task A_file_changed_since_the_export_wrote_it_is_asked_about_again()
    {
        await Seed("orders", 1);
        var viewModel = Create();
        var filename = _folder.File("orders.json");
        viewModel.Filename = filename;
        await viewModel.ExportCommand.ExecuteAsync(null);

        await viewModel.ExportCommand.ExecuteAsync(null);
        _questions.Should().BeEmpty("the file is as the export left it");

        await File.AppendAllTextAsync(filename, " ", TestContext.Current.CancellationToken);
        await viewModel.ExportCommand.ExecuteAsync(null);
        _questions.Should().HaveCount(1, "its length changed");

        _replace = true;
        await viewModel.ExportCommand.ExecuteAsync(null);
        var length = new FileInfo(filename).Length;
        File.SetLastWriteTimeUtc(filename, File.GetLastWriteTimeUtc(filename).AddMinutes(-5));
        await viewModel.ExportCommand.ExecuteAsync(null);
        _questions.Should().HaveCount(3, "its write time changed");
        new FileInfo(filename).Length.Should().Be(length);
    }

    [Fact]
    public async Task A_question_that_fails_shows_why_in_words()
    {
        await File.WriteAllTextAsync(_folder.File("orders.json"), "keep", TestContext.Current.CancellationToken);
        var viewModel = new ExportViewModel(_database, ExportSource.FromCollection("orders"), "orders", _picker, _ => throw new InvalidOperationException("No window to ask over."));
        viewModel.Filename = _folder.File("orders.json");

        await viewModel.ExportCommand.ExecuteAsync(null);

        viewModel.Error.Should().Be("No window to ask over.");
        viewModel.IsBusy.Should().BeFalse();
        (await File.ReadAllTextAsync(_folder.File("orders.json"), TestContext.Current.CancellationToken)).Should().Be("keep");
    }

    [Fact]
    public async Task A_collection_or_query_export_to_the_open_database_is_refused_before_anything_is_asked_or_written()
    {
        await Seed("orders", 3);
        var database = _database.Options.Filename;
        var before = ReadShared(database);
        var targets = new List<string>
        {
            database,
            Path.Combine(Path.GetDirectoryName(database)!, ".", "data.db"),
            Path.Combine(Path.GetDirectoryName(database)!, "data-log.db"),
        };
        var link = _folder.File("alias.json");
        try
        {
            File.CreateSymbolicLink(link, database);
            targets.Add(link);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Windows needs developer mode or elevation to create a symbolic link; the other spellings still run.
        }

        _replace = true;
        foreach (var target in targets)
        {
            foreach (var viewModel in new[] { Create(), ExportViewModel.ForQuery(_database, "SELECT $ FROM orders", _picker, Confirm) })
            {
                viewModel.Filename = target;

                await viewModel.ExportCommand.ExecuteAsync(null);

                viewModel.Error.Should().Be(FilePaths.DatabaseFileMessage, target);
                viewModel.Exported.Should().BeNull();
                viewModel.IsBusy.Should().BeFalse();
            }
        }

        _questions.Should().BeEmpty();
        ReadShared(database).Should().Equal(before);

        // Another file exports as before.
        var other = Create();
        other.Filename = _folder.File("orders.json");
        await other.ExportCommand.ExecuteAsync(null);
        other.Error.Should().BeNull();
        other.Exported.Should().Be(3);
    }

    [Fact]
    public async Task An_export_onto_another_open_database_is_refused()
    {
        await Seed("orders", 3);
        var other = _folder.CreateDatabase("other.db", null, "items");
        await using var second = new DatabaseService(new ConnectionOptions(other));
        await second.OpenAsync();
        var before = ReadShared(other);
        _replace = true;

        foreach (var target in new[] { other, _folder.File("other-log.db") })
        {
            foreach (var viewModel in new[] { Create(), ExportViewModel.ForQuery(_database, "SELECT $ FROM orders", _picker, Confirm) })
            {
                viewModel.Filename = target;

                await viewModel.ExportCommand.ExecuteAsync(null);

                viewModel.Error.Should().Be(FilePaths.DatabaseFileMessage, target);
                viewModel.Exported.Should().BeNull();
            }
        }

        _questions.Should().BeEmpty();
        ReadShared(other).Should().Equal(before);
    }

    /// <summary>The file's bytes, read while the engine has it open.</summary>
    private static byte[] ReadShared(string filename)
    {
        using var stream = new FileStream(filename, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }

    [Fact]
    public async Task A_typed_in_file_that_exists_is_asked_about()
    {
        await File.WriteAllTextAsync(_folder.File("other.json"), "keep", TestContext.Current.CancellationToken);
        var viewModel = Create();
        viewModel.Filename = _folder.File("other.json");

        await viewModel.ExportCommand.ExecuteAsync(null);

        _questions.Should().ContainSingle().Which.Message.Should().Be("other.json already exists. Replace it?");
        (await File.ReadAllTextAsync(_folder.File("other.json"), TestContext.Current.CancellationToken)).Should().Be("keep");
    }

    [Fact]
    public async Task A_picker_error_shows_in_words()
    {
        var viewModel = Create();
        _picker.Error = new NotSupportedException("The place picked is not a file on this computer.");

        await viewModel.BrowseCommand.ExecuteAsync(null);

        viewModel.Error.Should().Be("The place picked is not a file on this computer.");
        viewModel.IsBusy.Should().BeFalse();
    }

    [Fact]
    public async Task A_json_export_writes_the_file_and_says_how_many_documents()
    {
        await Seed("orders", 2);
        var viewModel = Create();
        viewModel.Filename = _folder.File("orders.json");
        viewModel.Pretty = true;

        await viewModel.ExportCommand.ExecuteAsync(null);

        viewModel.Error.Should().BeNull();
        viewModel.Exported.Should().Be(2);
        viewModel.ResultText.Should().Be("Exported 2 documents to orders.json.");
        viewModel.CloseText.Should().Be("Close");
        viewModel.IsBusy.Should().BeFalse();
        viewModel.HasProgressText.Should().BeFalse();
        var text = await File.ReadAllTextAsync(_folder.File("orders.json"), TestContext.Current.CancellationToken);
        text.Should().StartWith("[").And.Contain("\n    ");
        JsonSerializer.DeserializeArray(text).Should().HaveCount(2);
    }

    [Fact]
    public async Task A_csv_export_uses_the_delimiter_header_and_encoding()
    {
        await Seed("orders", 2);
        var viewModel = Create();
        viewModel.IsCsv = true;
        viewModel.Filename = _folder.File("orders.csv");
        viewModel.Delimiter = ExportViewModel.Delimiters.Single(choice => choice.Value == ';');
        viewModel.Header = false;
        viewModel.Encoding = "utf-16";

        await viewModel.ExportCommand.ExecuteAsync(null);

        viewModel.ResultText.Should().Be("Exported 2 documents to orders.csv.");
        var bytes = await File.ReadAllBytesAsync(_folder.File("orders.csv"), TestContext.Current.CancellationToken);
        bytes.Take(2).Should().Equal(Encoding.Unicode.Preamble.ToArray());
        (await File.ReadAllLinesAsync(_folder.File("orders.csv"), Encoding.Unicode, TestContext.Current.CancellationToken))
            .Should().Equal("1;\"order 1\"", "2;\"order 2\"");
    }

    [Fact]
    public async Task The_result_counts_in_words_with_thousands_separated()
    {
        await Seed("orders", 1234);
        var viewModel = Create();
        viewModel.Filename = _folder.File("big.json");

        await viewModel.ExportCommand.ExecuteAsync(null);

        viewModel.ResultText.Should().Be("Exported 1,234 documents to big.json.");
        ExportViewModel.Describe(1, "a.json").Should().Be("Exported 1 document to a.json.");
        ExportViewModel.Describe(0, "/x/a.csv").Should().Be("Exported no documents to a.csv. The file is empty.");
    }

    [Fact]
    public async Task A_system_collection_exports()
    {
        await Seed("orders", 1);
        var viewModel = new ExportViewModel(_database, ExportSource.FromCollection("$cols"), "$cols", _picker, Confirm)
        {
            Filename = _folder.File("cols.json"),
        };

        await viewModel.ExportCommand.ExecuteAsync(null);

        viewModel.Error.Should().BeNull();
        viewModel.Exported.Should().BePositive();
        (await File.ReadAllTextAsync(_folder.File("cols.json"), TestContext.Current.CancellationToken)).Should().Contain("\"orders\"");
    }

    [Fact]
    public async Task A_failed_export_shows_why_in_words_and_can_run_again()
    {
        await Seed("orders", 1);
        var viewModel = Create();
        viewModel.Filename = Path.Combine(_folder.File("missing"), "orders.json");

        await viewModel.ExportCommand.ExecuteAsync(null);

        viewModel.Error.Should().StartWith("The export failed. ");
        viewModel.HasResultText.Should().BeFalse();
        viewModel.IsBusy.Should().BeFalse();
        viewModel.ExportCommand.CanExecute(null).Should().BeTrue();

        viewModel.Filename = _folder.File("orders.json");
        await viewModel.ExportCommand.ExecuteAsync(null);

        viewModel.HasError.Should().BeFalse();
        viewModel.ResultText.Should().Be("Exported 1 document to orders.json.");
    }

    [Fact]
    public async Task It_is_busy_with_progress_in_words_while_the_export_runs()
    {
        await Seed("orders", 1);
        await _database.CloseAsync();
        _database = await Open(ConnectionType.Shared);
        using var gate = new ManualResetEventSlim();
        var blocker = _database.Worker.RunAsync(() => gate.Wait());
        var viewModel = Create();
        viewModel.Filename = _folder.File("orders.json");
        var closed = false;
        viewModel.CloseRequested += (_, _) => closed = true;

        var export = viewModel.ExportCommand.ExecuteAsync(null);

        viewModel.IsBusy.Should().BeTrue();
        viewModel.CanEdit.Should().BeFalse();
        viewModel.ProgressText.Should().Be("Exporting orders to orders.json…");
        viewModel.ExportCommand.CanExecute(null).Should().BeFalse();
        viewModel.BrowseCommand.CanExecute(null).Should().BeFalse();
        viewModel.CloseCommand.CanExecute(null).Should().BeFalse();
        viewModel.RefuseClose();
        viewModel.RefuseClose();
        viewModel.ProgressText.Should().Be("Exporting orders to orders.json… The export is still running.");

        gate.Set();
        await blocker;
        await export;

        viewModel.IsBusy.Should().BeFalse();
        viewModel.ResultText.Should().Be("Exported 1 document to orders.json.");
        viewModel.CloseCommand.Execute(null);
        closed.Should().BeTrue();
    }

    [Fact]
    public void Build_options_refuses_an_encoding_that_is_not_built_in()
    {
        var viewModel = Create();
        viewModel.Encoding = "windows-1252";

        var build = () => viewModel.BuildOptions();

        build.Should().Throw<ArgumentException>();
    }

    private ExportViewModel Create() => new(_database, ExportSource.FromCollection("orders"), "orders", _picker, Confirm);

    private Task<bool> Confirm(ConfirmRequest request)
    {
        _questions.Add(request);
        return Task.FromResult(_replace);
    }

    private async Task<DatabaseService> Open(ConnectionType connection)
    {
        var service = new DatabaseService(new ConnectionOptions(_folder.File("data.db")) { Connection = connection });
        await service.OpenAsync();
        return service;
    }

    private Task Seed(string collection, int count) =>
        _database.Worker.RunAsync(database => database.GetCollection(collection)
            .InsertBulk(Enumerable.Range(1, count).Select(i => new BsonDocument { ["_id"] = i, ["name"] = $"order {i}" })));

    /// <summary>Answers each pick with <see cref="Answer"/>, or throws <see cref="Error"/>, and records what it was asked.</summary>
    internal sealed class FakePicker : ITransferFilePicker
    {
        public List<(string Name, TransferFormat Format)> Asked { get; } = [];

        public string? Answer { get; set; }

        public Exception? Error { get; set; }

        public Task<string?> PickExportAsync(string suggestedName, TransferFormat format)
        {
            Asked.Add((suggestedName, format));
            return Error is { } error ? Task.FromException<string?>(error) : Task.FromResult(Answer);
        }

        public Task<string?> PickImportAsync()
        {
            Asked.Add((string.Empty, TransferFormat.Json));
            return Error is { } error ? Task.FromException<string?>(error) : Task.FromResult(Answer);
        }
    }
}
