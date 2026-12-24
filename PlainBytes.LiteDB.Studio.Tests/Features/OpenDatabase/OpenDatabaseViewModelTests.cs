using AwesomeAssertions;
using PlainBytes.LiteDB.Studio.Features.OpenDatabase;
using PlainBytes.LiteDB.Studio.Services;
using PlainBytes.LiteDB.Studio.Tests.Services;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Features.OpenDatabase;

public sealed class OpenDatabaseViewModelTests : IDisposable
{
    private readonly TempFolder _folder = new();
    private readonly FakeOpener _opener = new();
    private readonly RecentFilesStore _recentFiles;

    public OpenDatabaseViewModelTests()
    {
        _recentFiles = new RecentFilesStore(_folder.File("recent-files.json"));
    }

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void Every_open_option_reaches_the_options_and_the_connection_string()
    {
        var filename = _folder.CreateDatabase("app.db");
        var viewModel = Create();

        viewModel.Filename = filename;
        viewModel.Password = "s3cret";
        viewModel.Connection = ConnectionType.Shared;
        viewModel.Upgrade = true;
        viewModel.AutoRebuild = true;

        var options = Valid(viewModel);
        options.Should().Be(new ConnectionOptions(filename)
        {
            Password = "s3cret",
            Connection = ConnectionType.Shared,
            Upgrade = true,
            AutoRebuild = true,
        });

        var connectionString = options.ToConnectionString();
        connectionString.Filename.Should().Be(filename);
        connectionString.Password.Should().Be("s3cret");
        connectionString.ReadOnly.Should().BeFalse();
        connectionString.Connection.Should().Be(ConnectionType.Shared);
        connectionString.Upgrade.Should().BeTrue();
        connectionString.AutoRebuild.Should().BeTrue();
        connectionString.Collation.Should().BeNull();
        connectionString.InitialSize.Should().Be(0);

        viewModel.ReadOnly = true;

        Valid(viewModel).ToConnectionString().ReadOnly.Should().BeTrue();
    }

    [Fact]
    public void Read_only_leaves_out_upgrade_and_auto_rebuild()
    {
        var viewModel = Create();
        viewModel.Filename = _folder.CreateDatabase("app.db");
        viewModel.Upgrade = true;
        viewModel.AutoRebuild = true;
        viewModel.CanWrite.Should().BeTrue();

        viewModel.ReadOnly = true;

        viewModel.CanWrite.Should().BeFalse();
        Valid(viewModel).Should().Be(new ConnectionOptions(viewModel.Filename) { ReadOnly = true });

        viewModel.Mode = OpenDatabaseMode.CreateNew;
        viewModel.CanWrite.Should().BeTrue();
    }

    [Fact]
    public void Every_new_file_option_reaches_the_options_and_the_connection_string()
    {
        var filename = _folder.File("new.db");
        var viewModel = Create(OpenDatabaseMode.CreateNew);

        viewModel.Filename = filename;
        viewModel.Connection = ConnectionType.Shared;
        viewModel.Upgrade = true;
        viewModel.AutoRebuild = true;
        viewModel.CollationCulture = "en-US";
        viewModel.IgnoreCase = true;
        viewModel.IgnoreNonSpace = true;
        viewModel.IgnoreSymbols = true;
        viewModel.IgnoreKanaType = true;
        viewModel.IgnoreWidth = true;
        viewModel.StringSort = true;
        viewModel.InitialSizeText = "64";
        viewModel.InitialSizeUnit = SizeUnit.KB;

        var options = Valid(viewModel);
        options.Should().Be(new ConnectionOptions(filename)
        {
            Connection = ConnectionType.Shared,
            Upgrade = true,
            AutoRebuild = true,
            Collation = "en-US/IgnoreCase, IgnoreNonSpace, IgnoreSymbols, IgnoreKanaType, IgnoreWidth, StringSort",
            InitialSize = 64 * 1024,
        });

        var connectionString = options.ToConnectionString();
        connectionString.Collation!.Culture.Name.Should().Be("en-US");
        connectionString.Collation.SortOptions.Should().Be(
            System.Globalization.CompareOptions.IgnoreCase | System.Globalization.CompareOptions.IgnoreNonSpace |
            System.Globalization.CompareOptions.IgnoreSymbols | System.Globalization.CompareOptions.IgnoreKanaType |
            System.Globalization.CompareOptions.IgnoreWidth | System.Globalization.CompareOptions.StringSort);
        connectionString.InitialSize.Should().Be(64 * 1024);
        connectionString.ReadOnly.Should().BeFalse();
    }

    [Theory]
    [InlineData(false, "en-US/Ordinal")]
    [InlineData(true, "en-US/OrdinalIgnoreCase")]
    public void Ordinal_comparison_takes_only_ignore_case(bool ignoreCase, string expected)
    {
        var viewModel = Create(OpenDatabaseMode.CreateNew);
        viewModel.Filename = _folder.File("new.db");
        viewModel.CollationCulture = "en-US";
        viewModel.Ordinal = true;
        viewModel.IgnoreCase = ignoreCase;
        viewModel.IgnoreSymbols = true;

        viewModel.CanSetCultureCompareOptions.Should().BeFalse();
        Valid(viewModel).Collation.Should().Be(expected);
        Valid(viewModel).ToConnectionString().Collation!.ToString().Should().Be(expected);
    }

    [Fact]
    public void No_culture_uses_the_default_collation()
    {
        var viewModel = Create(OpenDatabaseMode.CreateNew);
        viewModel.Filename = _folder.File("new.db");
        viewModel.IgnoreSymbols = true;

        viewModel.CanSetCompareOptions.Should().BeFalse();
        Valid(viewModel).Collation.Should().BeNull();
    }

    [Theory]
    [InlineData("8", SizeUnit.KB, 8L * 1024)]
    [InlineData("3", SizeUnit.MB, 3L * 1024 * 1024)]
    [InlineData("2", SizeUnit.GB, 2L * 1024 * 1024 * 1024)]
    [InlineData(" 16 ", SizeUnit.KB, 16L * 1024)]
    [InlineData("", SizeUnit.MB, 0L)]
    [InlineData("0", SizeUnit.MB, 0L)]
    public void The_initial_size_counts_in_its_unit(string text, SizeUnit unit, long bytes)
    {
        var viewModel = Create(OpenDatabaseMode.CreateNew);
        viewModel.Filename = _folder.File("new.db");
        viewModel.InitialSizeText = text;
        viewModel.InitialSizeUnit = unit;

        Valid(viewModel).InitialSize.Should().Be(bytes);
    }

    [Fact]
    public void New_file_options_are_left_out_when_opening_an_existing_file()
    {
        var viewModel = Create(OpenDatabaseMode.CreateNew);
        viewModel.Filename = _folder.CreateDatabase("app.db");
        viewModel.CollationCulture = "en-US";
        viewModel.InitialSizeText = "64";
        viewModel.InitialSizeUnit = SizeUnit.KB;

        viewModel.Mode = OpenDatabaseMode.OpenExisting;

        var options = Valid(viewModel);
        options.Collation.Should().BeNull();
        options.InitialSize.Should().Be(0);
    }

    [Fact]
    public void Read_only_is_left_out_when_creating_a_file()
    {
        var viewModel = Create();
        viewModel.ReadOnly = true;
        viewModel.Mode = OpenDatabaseMode.CreateNew;
        viewModel.Filename = _folder.File("new.db");

        Valid(viewModel).ReadOnly.Should().BeFalse();
    }

    [Fact]
    public void Options_applied_from_a_recent_file_come_back_unchanged()
    {
        var original = new ConnectionOptions(_folder.File("new.db"))
        {
            Password = "s3cret",
            Connection = ConnectionType.Shared,
            Collation = "de-DE/IgnoreCase, IgnoreSymbols",
            Upgrade = true,
            AutoRebuild = true,
        };
        var viewModel = Create();

        viewModel.Apply(original, OpenDatabaseMode.CreateNew);

        Valid(viewModel).Should().Be(original);

        var sized = original with { Password = null, InitialSize = 3L * 1024 * 1024 };
        viewModel.Apply(sized, OpenDatabaseMode.CreateNew);
        viewModel.InitialSizeText.Should().Be("3");
        viewModel.InitialSizeUnit.Should().Be(SizeUnit.MB);
        Valid(viewModel).Should().Be(sized);
    }

    [Theory]
    [InlineData("abc", SizeUnit.MB, "whole number")]
    [InlineData("1.5", SizeUnit.MB, "whole number")]
    [InlineData("-8", SizeUnit.KB, "whole number")]
    [InlineData("10", SizeUnit.KB, "multiple of 8 KB")]
    [InlineData("99999999999999", SizeUnit.GB, "too large")]
    public void A_bad_initial_size_disables_open_with_a_reason(string text, SizeUnit unit, string reason)
    {
        var viewModel = Create(OpenDatabaseMode.CreateNew);
        viewModel.Filename = _folder.File("new.db");
        viewModel.InitialSizeText = text;
        viewModel.InitialSizeUnit = unit;

        ShouldBeInvalid(viewModel, reason);
    }

    [Theory]
    [InlineData("xx-NOPE")]
    [InlineData("en-US/IgnoreCase")]
    [InlineData("not a culture")]
    public void An_unknown_collation_disables_open_with_a_reason(string culture)
    {
        var viewModel = Create(OpenDatabaseMode.CreateNew);
        viewModel.Filename = _folder.File("new.db");
        viewModel.CollationCulture = culture;

        ShouldBeInvalid(viewModel, "not a culture LiteDB knows");
    }

    [Fact]
    public void An_initial_size_on_an_encrypted_file_disables_open_with_a_reason()
    {
        var viewModel = Create(OpenDatabaseMode.CreateNew);
        viewModel.Filename = _folder.File("new.db");
        viewModel.Password = "s3cret";
        viewModel.InitialSizeText = "64";
        viewModel.InitialSizeUnit = SizeUnit.KB;

        ShouldBeInvalid(viewModel, "encrypted file");
    }

    [Fact]
    public void Opening_a_missing_file_disables_open_with_a_reason()
    {
        var viewModel = Create();
        viewModel.Filename = _folder.File("missing.db");

        ShouldBeInvalid(viewModel, "does not exist");
    }

    [Fact]
    public void Creating_a_file_that_exists_disables_open_with_a_reason()
    {
        var viewModel = Create(OpenDatabaseMode.CreateNew);
        viewModel.Filename = _folder.CreateDatabase("app.db");

        ShouldBeInvalid(viewModel, "already exists");
    }

    [Fact]
    public void Creating_a_file_in_a_missing_folder_disables_open_with_a_reason()
    {
        var viewModel = Create(OpenDatabaseMode.CreateNew);
        viewModel.Filename = _folder.File(Path.Combine("missing", "new.db"));

        ShouldBeInvalid(viewModel, "folder");
    }

    [Fact]
    public void No_file_disables_open_without_an_error()
    {
        var viewModel = Create();

        viewModel.OpenCommand.CanExecute(null).Should().BeFalse();
        viewModel.ErrorMessage.Should().BeNull();
    }

    [Fact]
    public void Fixing_the_input_enables_open_again()
    {
        var viewModel = Create(OpenDatabaseMode.CreateNew);
        viewModel.Filename = _folder.File("new.db");
        viewModel.InitialSizeText = "abc";
        viewModel.OpenCommand.CanExecute(null).Should().BeFalse();

        viewModel.InitialSizeText = "64";

        viewModel.OpenCommand.CanExecute(null).Should().BeTrue();
        viewModel.ErrorMessage.Should().BeNull();
    }

    [Fact]
    public void The_mode_sets_the_title_and_the_action()
    {
        var viewModel = Create();
        viewModel.Title.Should().Be("Open database");
        viewModel.ActionText.Should().Be("Open");

        viewModel.Mode = OpenDatabaseMode.CreateNew;

        viewModel.Title.Should().Be("New database");
        viewModel.ActionText.Should().Be("Create");
    }

    [Fact]
    public async Task A_successful_open_closes_with_the_options_and_remembers_the_file_without_its_password()
    {
        var filename = _folder.CreateDatabase("app.db");
        var viewModel = Create();
        var closed = 0;
        viewModel.CloseRequested += (_, _) => closed++;
        viewModel.Filename = filename;
        viewModel.Password = "s3cret";

        await viewModel.OpenCommand.ExecuteAsync(null);

        _opener.Opened.Should().ContainSingle().Which.Password.Should().Be("s3cret");
        viewModel.Result.Should().Be(_opener.Opened[0].WithoutPassword());
        viewModel.Result!.Password.Should().BeNull();
        viewModel.Password.Should().BeNull();
        closed.Should().Be(1);
        _recentFiles.Load().Should().ContainSingle().Which.Should().Be(new ConnectionOptions(FilePaths.Normalize(filename)));
    }

    [Fact]
    public async Task An_open_error_shows_in_the_dialog_and_keeps_it_open()
    {
        var filename = _folder.CreateDatabase("app.db");
        _opener.Error = new DatabaseOpenException(filename, DatabaseOpenError.WrongPassword, "The password is wrong.");
        var viewModel = Create();
        var closed = 0;
        viewModel.CloseRequested += (_, _) => closed++;
        viewModel.Filename = filename;
        viewModel.Password = "wrong";

        await viewModel.OpenCommand.ExecuteAsync(null);

        viewModel.ErrorMessage.Should().Be("The password is wrong.");
        viewModel.ErrorMessage.Should().NotBeNull();
        viewModel.Result.Should().BeNull();
        viewModel.IsBusy.Should().BeFalse();
        closed.Should().Be(0);
        _recentFiles.Load().Should().BeEmpty();
        viewModel.OpenCommand.CanExecute(null).Should().BeTrue();

        viewModel.Password = "right";

        viewModel.ErrorMessage.Should().BeNull();
    }

    [Fact]
    public async Task An_unexpected_open_error_shows_in_words_too()
    {
        _opener.Error = new InvalidOperationException("Something broke.");
        var viewModel = Create();
        viewModel.Filename = _folder.CreateDatabase("app.db");

        await viewModel.OpenCommand.ExecuteAsync(null);

        viewModel.ErrorMessage.Should().Be("The database could not be opened. Something broke.");
        viewModel.Result.Should().BeNull();
    }

    [Fact]
    public async Task A_wrong_password_on_a_real_encrypted_file_shows_in_the_dialog()
    {
        var filename = _folder.CreateDatabase("secret.db", "right", "people");
        await using var opener = new ServiceOpener();
        var viewModel = new OpenDatabaseViewModel(opener, _recentFiles);
        viewModel.Filename = filename;
        viewModel.Password = "wrong";

        await viewModel.OpenCommand.ExecuteAsync(null);

        viewModel.ErrorMessage.Should().Be("The password is wrong.");
        viewModel.Result.Should().BeNull();

        viewModel.Password = "right";
        await viewModel.OpenCommand.ExecuteAsync(null);

        viewModel.Result.Should().NotBeNull();
        viewModel.Result!.Password.Should().BeNull();
        viewModel.Password.Should().BeNull();
        viewModel.ErrorMessage.Should().BeNull();
        File.ReadAllText(_recentFiles.Path).Should().NotContain("right");
    }

    [Fact]
    public async Task A_file_already_open_shows_in_the_dialog()
    {
        var filename = _folder.CreateDatabase("app.db");
        await using var opener = new ServiceOpener();
        await opener.OpenAsync(new ConnectionOptions(filename));
        var viewModel = new OpenDatabaseViewModel(opener, _recentFiles) { Filename = filename };

        await viewModel.OpenCommand.ExecuteAsync(null);

        viewModel.ErrorMessage.Should().Be("This file is already open in the Studio.");
    }

    [Fact]
    public void The_recent_files_load_most_recent_first()
    {
        _recentFiles.Add(new ConnectionOptions(_folder.File("a.db")));
        _recentFiles.Add(new ConnectionOptions(_folder.File("b.db")));

        var viewModel = Create();

        viewModel.RecentFiles.Select(item => item.Name).Should().Equal("b.db", "a.db");
        viewModel.RecentFiles[0].Folder.Should().Be(Path.GetDirectoryName(FilePaths.Normalize(_folder.File("b.db"))));
    }

    [Fact]
    public void Choosing_a_recent_file_fills_the_form_and_asks_for_the_password_again()
    {
        var filename = _folder.CreateDatabase("secret.db", "right");
        _recentFiles.Add(new ConnectionOptions(filename) { Password = "right", ReadOnly = true, Connection = ConnectionType.Shared });
        var viewModel = Create(OpenDatabaseMode.CreateNew);
        viewModel.Password = "typed earlier";

        viewModel.SelectedRecentFile = viewModel.RecentFiles[0];

        viewModel.IsOpenMode.Should().BeTrue();
        viewModel.Filename.Should().Be(FilePaths.Normalize(filename));
        viewModel.Password.Should().BeNull();
        viewModel.ReadOnly.Should().BeTrue();
        viewModel.Connection.Should().Be(ConnectionType.Shared);
    }

    [Theory]
    [InlineData(OpenDatabaseMode.OpenExisting, "existing")]
    [InlineData(OpenDatabaseMode.CreateNew, "new")]
    public async Task Browse_asks_the_picker_for_the_mode_and_fills_the_file(OpenDatabaseMode mode, string call)
    {
        var picker = new FakeFilePicker("/data/picked.db");
        var viewModel = Create(mode);
        viewModel.FilePicker = picker;

        await viewModel.BrowseCommand.ExecuteAsync(null);

        picker.Calls.Should().Equal(call);
        viewModel.Filename.Should().Be("/data/picked.db");
    }

    [Fact]
    public async Task A_cancelled_browse_keeps_the_file()
    {
        var viewModel = Create();
        viewModel.Filename = "/data/kept.db";
        viewModel.FilePicker = new FakeFilePicker(null);

        await viewModel.BrowseCommand.ExecuteAsync(null);

        viewModel.Filename.Should().Be("/data/kept.db");
    }

    [Fact]
    public void Cancel_closes_without_a_result()
    {
        var viewModel = Create();
        var closed = 0;
        viewModel.CloseRequested += (_, _) => closed++;

        viewModel.CancelCommand.Execute(null);

        closed.Should().Be(1);
        viewModel.Result.Should().BeNull();
        _opener.Opened.Should().BeEmpty();
    }

    [Fact]
    public void Cancel_forgets_the_password()
    {
        var viewModel = Create();
        viewModel.Password = "s3cret";

        viewModel.CancelCommand.Execute(null);

        viewModel.Password.Should().BeNull();
    }

    [Fact]
    public void ClearSecrets_forgets_the_password()
    {
        var viewModel = Create();
        viewModel.Password = "s3cret";

        viewModel.ClearSecrets();

        viewModel.Password.Should().BeNull();
    }

    [Fact]
    public void The_culture_list_holds_only_cultures_the_engine_accepts()
    {
        var viewModel = Create();

        viewModel.Cultures.Should().Contain(["en-US", "de-DE"]).And.NotContain(string.Empty);
        viewModel.Cultures.Should().OnlyContain(culture => Collations.IsKnownCulture(culture));
    }

    private OpenDatabaseViewModel Create(OpenDatabaseMode mode = OpenDatabaseMode.OpenExisting) =>
        new(_opener, _recentFiles, mode);

    private static ConnectionOptions Valid(OpenDatabaseViewModel viewModel)
    {
        var (options, error) = viewModel.Validate();
        error.Should().BeNull();
        viewModel.ErrorMessage.Should().BeNull();
        viewModel.OpenCommand.CanExecute(null).Should().BeTrue();
        return options!;
    }

    private static void ShouldBeInvalid(OpenDatabaseViewModel viewModel, string reason)
    {
        viewModel.OpenCommand.CanExecute(null).Should().BeFalse();
        viewModel.ErrorMessage.Should().NotBeNull();
        viewModel.ErrorMessage.Should().Contain(reason);
        viewModel.ErrorMessage.Should().NotContain("!");
        viewModel.Validate().Options.Should().BeNull();
    }
}
