using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AwesomeAssertions;
using PlainBytes.LiteDB.Studio.Features;
using PlainBytes.LiteDB.Studio.Features.CollectionBrowser;
using PlainBytes.LiteDB.Studio.Features.DatabaseAdmin;
using PlainBytes.LiteDB.Studio.Features.FileStorage;
using PlainBytes.LiteDB.Studio.Features.ImportExport;
using PlainBytes.LiteDB.Studio.Features.OpenDatabase;
using PlainBytes.LiteDB.Studio.Features.SystemCollections;
using PlainBytes.LiteDB.Studio.Services;
using PlainBytes.LiteDB.Studio.Tests.Features.ImportExport;
using PlainBytes.LiteDB.Studio.Tests.Features.OpenDatabase;
using PlainBytes.LiteDB.Studio.Tests.Services;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Features;

/// <summary>
/// The fields of every form: an error shows at the input it is about and is that input's help text,
/// and a hint that explains a rule stays readable beside it.
/// </summary>
public sealed class FormFieldTests : IAsyncLifetime
{
    private readonly TempFolder _folder = new();
    private readonly List<DatabaseService> _services = [];

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public async ValueTask DisposeAsync()
    {
        foreach (var service in _services)
        {
            await service.DisposeAsync();
        }

        _folder.Dispose();
    }

    /// <summary>A mistake, the input its error shows at, and the hint that stays beside it, or null when there is none.</summary>
    [AvaloniaTheory]
    [InlineData("name", "NameBox", null)]
    [InlineData("index name", "NameBox", null)]
    [InlineData("index expression", "ExpressionBox", null)]
    [InlineData("json", "JsonBox", "HintText")]
    [InlineData("metadata", "MetadataBox", "HintText")]
    [InlineData("prefix", "PrefixBox", "PrefixHintText")]
    [InlineData("open file", "FilenameBox", null)]
    [InlineData("open password", "PasswordBox", "PasswordHintText")]
    [InlineData("open culture", "CollationCultureBox", "CollationCultureHintText")]
    [InlineData("open size", "InitialSizeBox", "InitialSizeHintText")]
    [InlineData("rebuild password", "NewPasswordBox", null)]
    [InlineData("rebuild confirm", "ConfirmPasswordBox", null)]
    [InlineData("rebuild culture", "CollationCultureBox", null)]
    [InlineData("export sql", "SqlBox", "SqlHintText")]
    [InlineData("export file", "BrowseButton", null)]
    [InlineData("import file", "BrowseButton", null)]
    [InlineData("import fields", "FieldNamesBox", "FieldNamesHint")]
    [InlineData("import new", "NewCollectionBox", null)]
    [InlineData("import existing", "ExistingCollectionBox", null)]
    [InlineData("properties version", "UserVersionBox", null)]
    [InlineData("properties timeout", "TimeoutBox", null)]
    [InlineData("properties limit", "LimitSizeBox", "LimitSizeHintText")]
    [InlineData("properties checkpoint", "CheckpointBox", "CheckpointHintText")]
    [InlineData("system file", "ParameterBox", "ParameterHintText")]
    public async Task An_error_shows_at_its_field_beside_the_rule(string mistake, string input, string? rule)
    {
        var (window, fail) = await FormAsync(mistake);
        window.Show();
        try
        {
            Dispatcher.UIThread.RunJobs();
            Errors(window).Should().BeEmpty("nothing is wrong yet");

            await fail();
            Dispatcher.UIThread.RunJobs();

            var error = Errors(window).Should().ContainSingle().Subject;
            var control = Named(window, input);
            var peer = ControlAutomationPeer.CreatePeerForElement(control);
            peer.GetHelpText().Should().Be(error.Text);
            peer.GetName().Should().NotBeNullOrEmpty();
            control.Classes.Should().Contain(":error");
            error.Parent.Should().BeAssignableTo<StackPanel>().Which.IsVisualAncestorOf(control).Should().BeTrue();

            if (rule is not null)
            {
                var hint = (TextBlock)Named(window, rule);
                hint.IsEffectivelyVisible.Should().BeTrue("the error alone doesn't say the whole rule");
                hint.Text.Should().NotBeNullOrEmpty();
                hint.Parent.Should().BeSameAs(error.Parent);
            }
        }
        finally
        {
            window.Close();
        }
    }

    // The label is the name of its input. A file name keeps its underscores.
    [AvaloniaFact]
    public void A_label_names_its_input()
    {
        var dialog = new MetadataEditorDialog { DataContext = new MetadataEditorViewModel("my_big_file.txt", null, _ => Task.FromResult(true)) };
        dialog.Show();
        try
        {
            Dispatcher.UIThread.RunJobs();
            var box = Named(dialog, "MetadataBox");
            dialog.GetVisualDescendants().OfType<Label>().Single().Target.Should().BeSameAs(box);
            ControlAutomationPeer.CreatePeerForElement(box).GetName().Should().Be("The metadata of my_big_file.txt, as a JSON document.");
        }
        finally
        {
            dialog.Close();
        }
    }

    // The JSON editor resizes, and its text box takes the room, with the error in view below it.
    [AvaloniaFact]
    public async Task The_json_box_fills_the_dialog_as_it_resizes()
    {
        var (window, fail) = await FormAsync("json");
        window.Show();
        try
        {
            Dispatcher.UIThread.RunJobs();
            var box = Named(window, "JsonBox");
            var before = box.Bounds.Height;
            before.Should().BeGreaterThan(300);

            await fail();
            Dispatcher.UIThread.RunJobs();
            box.Bounds.Height.Should().BeLessThan(before, "the error takes its room from the box");
            var error = Errors(window).Single();
            var bottom = error.TranslatePoint(new Point(0, error.Bounds.Height), window)!.Value.Y;
            bottom.Should().BeLessThan(Named(window, "SaveButton").TranslatePoint(default, window)!.Value.Y);

            var small = box.Bounds.Height;
            window.Height += 100;
            Dispatcher.UIThread.RunJobs();
            box.Bounds.Height.Should().Be(small + 100);
        }
        finally
        {
            window.Close();
        }
    }

    // A form for the mistake, and what makes it.
    private async Task<(Window Window, Func<Task> Fail)> FormAsync(string mistake)
    {
        switch (mistake)
        {
            case "name":
                var name = new NameDialogViewModel("Create collection", "Create collection", "my people", _ => Task.FromResult<string?>(null));
                return (new NameDialog { DataContext = name }, () => name.SaveCommand.ExecuteAsync(null));

            case "index name" or "index expression":
                var index = new CreateIndexViewModel("people", (_, _, _) => Task.FromResult<string?>(null))
                {
                    Name = mistake == "index name" ? "by name" : "by_name",
                    Expression = "$.name ==",
                };
                return (new CreateIndexDialog { DataContext = index }, () => index.SaveCommand.ExecuteAsync(null));

            case "json":
                var json = new JsonEditorViewModel("Edit document", "Save document", "42", _ => Task.FromResult<string?>(null), "The _id can't change here.");
                return (new JsonEditorDialog { DataContext = json }, () => json.SaveCommand.ExecuteAsync(null));

            case "metadata":
                var metadata = new MetadataEditorViewModel("a.txt", null, _ => Task.FromResult(true)) { Text = "42" };
                return (new MetadataEditorDialog { DataContext = metadata }, () => metadata.SaveCommand.ExecuteAsync(null));

            case "prefix":
                var storage = new OpenFileStorageViewModel(await ServiceAsync());
                await storage.LoadAsync();
                return (new OpenFileStorageDialog { DataContext = storage }, Do(() => storage.Prefix = "1photos"));

            case "open file" or "open password" or "open culture" or "open size":
                var opener = new FakeOpener { Error = new DatabaseOpenException("a.db", DatabaseOpenError.WrongPassword, "The password is wrong.") };
                var open = new OpenDatabaseViewModel(opener, new RecentFilesStore(_folder.File("recent.json")), mistake is "open file" or "open password" ? OpenDatabaseMode.OpenExisting : OpenDatabaseMode.CreateNew);
                open.Filename = open.IsOpenMode ? _folder.CreateDatabase("a.db") : _folder.File("new.db");
                return (new OpenDatabaseDialog { DataContext = open }, mistake switch
                {
                    "open file" => Do(() => open.Filename = _folder.File("missing.db")),
                    "open password" => () => open.OpenCommand.ExecuteAsync(null),
                    "open culture" => Do(() => open.CollationCulture = "nowhere"),
                    _ => Do(() => open.InitialSizeText = "lots"),
                });

            case "rebuild password" or "rebuild confirm" or "rebuild culture":
                var rebuild = new RebuildViewModel(await ServiceAsync(), _ => Task.FromResult(new RebuildResult(RebuildOutcome.Rebuilt)))
                {
                    IsChangePassword = mistake != "rebuild culture",
                    NewPassword = mistake == "rebuild confirm" ? "secret" : null,
                    ChangeCollation = mistake == "rebuild culture",
                };
                return (new RebuildDialog { DataContext = rebuild }, () => rebuild.RebuildCommand.ExecuteAsync(null));

            case "export sql" or "export file":
                var export = ExportViewModel.ForQuery(await ServiceAsync(), "DELETE people", new ExportViewModelTests.FakePicker(), _ => Task.FromResult(false));
                export.Filename = mistake == "export sql" ? _folder.File("query.json") : null;
                return (new ExportDialog { DataContext = export }, () => export.ExportCommand.ExecuteAsync(null));

            case "import file" or "import fields" or "import new" or "import existing":
                var import = new ImportViewModel(await ServiceAsync(), new ExportViewModelTests.FakePicker());
                if (mistake != "import file")
                {
                    import.Filename = _folder.File(mistake == "import fields" ? "people.csv" : "people.json");
                }

                import.FirstLineHasNames = mistake != "import fields";
                import.NewCollectionName = "my people";
                import.IsExistingCollection = mistake == "import existing";
                return (new ImportDialog { DataContext = import }, () => import.ImportCommand.ExecuteAsync(null));

            case "system file":
                var file = new SystemCollectionViewModel(new SidebarNode(SidebarNodeKind.SystemCollection, await ServiceAsync(), "$file"));
                return (Host(new SystemCollectionView(), file), () => file.LoadCommand.ExecuteAsync(null));

            default:
                var properties = new DatabasePropertiesViewModel(await ServiceAsync());
                await properties.LoadAsync();
                return (Host(new DatabasePropertiesView(), properties), () =>
                {
                    _ = mistake switch
                    {
                        "properties version" => properties.UserVersionText = "x",
                        "properties timeout" => properties.TimeoutText = "x",
                        "properties limit" => properties.LimitSizeText = "x",
                        _ => properties.CheckpointText = "x",
                    };
                    return properties.SaveCommand.ExecuteAsync(null);
                });
        }
    }

    private static Window Host(Control view, object viewModel) =>
        new() { Width = 800, Height = 900, Content = view, DataContext = viewModel };

    private static Func<Task> Do(Action action) => () =>
    {
        action();
        return Task.CompletedTask;
    };

    private async Task<DatabaseService> ServiceAsync()
    {
        var service = new DatabaseService(new ConnectionOptions(_folder.CreateDatabase("data.db", null, "people")));
        await service.OpenAsync();
        _services.Add(service);
        return service;
    }

    private static List<TextBlock> Errors(Window window) =>
        window.GetVisualDescendants().OfType<TextBlock>().Where(text => text.Classes.Contains("error") && text.IsEffectivelyVisible).ToList();

    private static Control Named(Window window, string name) =>
        window.GetVisualDescendants().OfType<Control>().Single(control => control.Name == name);
}
