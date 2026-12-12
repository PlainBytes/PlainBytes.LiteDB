using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AwesomeAssertions;
using PlainBytes.LiteDB.Studio.Controls.DocumentResults;
using PlainBytes.LiteDB.Studio.Features;
using PlainBytes.LiteDB.Studio.Features.CollectionBrowser;
using PlainBytes.LiteDB.Studio.Features.Workspace;
using PlainBytes.LiteDB.Studio.Services;
using PlainBytes.LiteDB.Studio.Shell;
using PlainBytes.LiteDB.Studio.Tests.Services;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Features.CollectionBrowser;

public sealed class DocumentEditTests : IDisposable
{
    private readonly TempFolder _folder = new();
    private readonly FakeBrowserDialogs _dialogs = new();

    public void Dispose() => _folder.Dispose();

    [AvaloniaFact]
    public async Task Insert_without_an_id_gives_the_document_an_object_id_and_shows_it()
    {
        var file = CreateDatabase();
        BsonValue id;
        await using (var database = await OpenAsync(file))
        {
            var browser = await BrowserAsync(database);
            _dialogs.Texts.Enqueue("{ \"name\": \"Ada\", \"age\": 36 }");

            await browser.InsertCommand.ExecuteAsync(null);

            var editor = _dialogs.Editors.Should().ContainSingle().Subject;
            editor.IsSaved.Should().BeTrue();
            editor.Title.Should().Be("Insert document into people");
            editor.ActionText.Should().Be("Insert document");
            browser.Results.Count.Should().Be(4);
            var shown = browser.Results.Values[3].AsDocument;
            shown["_id"].IsObjectId.Should().BeTrue();
            shown.Keys.First().Should().Be("_id");
            shown["name"].AsString.Should().Be("Ada");
            browser.Results.SelectedIndexes.Should().Equal(3);
            browser.Results.Caption.Should().Be("Documents 1–4 of 4");
            browser.CurrentPage!.Total.Should().Be(4);
            id = shown["_id"];
        }

        using var reopened = new LiteDatabase(file);
        var stored = reopened.GetCollection("people").FindById(id);
        (stored is null).Should().BeFalse();
        stored!["name"].AsString.Should().Be("Ada");
        stored["age"].AsInt32.Should().Be(36);
        reopened.GetCollection("people").Count().Should().Be(4);
    }

    [AvaloniaFact]
    public async Task Insert_refuses_invalid_json_and_a_taken_id_and_keeps_the_editor_open()
    {
        var file = CreateDatabase();
        await using (var database = await OpenAsync(file))
        {
            var browser = await BrowserAsync(database);
            foreach (var text in new[] { "", "1", "[{ \"a\": 1 }]", "{ \"a\": 1 } x", "{ \"a\": ", "{ \"_id\": 2, \"name\": \"Taken\" }", "{ \"_id\": 10, \"name\": \"Ten\" }" })
            {
                _dialogs.Texts.Enqueue(text);
            }

            await browser.InsertCommand.ExecuteAsync(null);

            _dialogs.Errors.Should().HaveCount(6);
            _dialogs.Errors[0].Should().Be(DocumentJson.EmptyMessage);
            _dialogs.Errors[1].Should().Be(DocumentJson.ScalarMessage);
            _dialogs.Errors[2].Should().Be(DocumentJson.ArrayMessage);
            _dialogs.Errors[3].Should().Be(DocumentJson.TrailingMessage);
            _dialogs.Errors[4].Should().StartWith(DocumentJson.InvalidPrefix);
            _dialogs.Errors[5].Should().StartWith("The document could not be saved. ");
            _dialogs.Editors.Single().IsSaved.Should().BeTrue();
            browser.Results.Values.Select(value => value.AsDocument["_id"].AsInt32).Should().Equal(1, 2, 3, 10);
            browser.Results.Caption.Should().Be("Documents 1–4 of 4");
        }

        using var reopened = new LiteDatabase(file);
        var people = reopened.GetCollection("people");
        people.FindAll().Select(document => document["_id"].AsInt32).Should().Equal(1, 2, 3, 10);
        people.FindById(2)["name"].AsString.Should().Be("person 002");
        people.FindById(10)["name"].AsString.Should().Be("Ten");
    }

    [AvaloniaFact]
    public async Task Edit_saves_the_selected_document_with_update_and_shows_it_in_place()
    {
        var file = CreateDatabase();
        await using (var database = await OpenAsync(file))
        {
            var browser = await BrowserAsync(database);
            browser.EditCommand.CanExecute(null).Should().BeFalse();
            browser.Results.Select([1]);
            browser.EditCommand.CanExecute(null).Should().BeTrue();
            _dialogs.Texts.Enqueue("{ \"_id\": 2, \"name\": \"Grace\", \"age\": 85 }");

            await browser.EditCommand.ExecuteAsync(null);

            var editor = _dialogs.Editors.Single();
            editor.IsSaved.Should().BeTrue();
            editor.Title.Should().Be("Edit document in people");
            _dialogs.StartTexts.Single().Should().Be(DocumentJson.Format(new BsonDocument { ["_id"] = 2, ["name"] = "person 002", ["age"] = 2 }));
            browser.Results.Values[1].AsDocument["name"].AsString.Should().Be("Grace");
            browser.Results.SelectedIndexes.Should().Equal(1);
            browser.Results.Caption.Should().Be("Documents 1–3 of 3");
        }

        using var reopened = new LiteDatabase(file);
        var stored = reopened.GetCollection("people").FindById(2);
        stored["name"].AsString.Should().Be("Grace");
        stored["age"].AsInt32.Should().Be(85);
        reopened.GetCollection("people").Count().Should().Be(3);
    }

    [AvaloniaFact]
    public async Task An_edit_request_from_the_results_opens_the_editor_for_its_row()
    {
        var file = CreateDatabase();
        await using (var database = await OpenAsync(file))
        {
            var browser = await BrowserAsync(database);
            _dialogs.Texts.Enqueue("{ \"_id\": 3, \"name\": \"Linus\" }");

            browser.Results.RequestEdit(browser.Results.Rows[2], "name").Should().BeTrue();
            await UiWait.UntilAsync(() => _dialogs.Editors.Count == 1 && _dialogs.Editors[0].IsSaved);

            browser.Results.Values[2].AsDocument["name"].AsString.Should().Be("Linus");
        }

        using var reopened = new LiteDatabase(file);
        var stored = reopened.GetCollection("people").FindById(3);
        stored["name"].AsString.Should().Be("Linus");
        stored.ContainsKey("age").Should().BeFalse();
    }

    [AvaloniaTheory]
    [InlineData("{ \"_id\": 20, \"name\": \"Moved\" }")]
    [InlineData("{ \"_id\": \"1\", \"name\": \"Moved\" }")]
    [InlineData("{ \"name\": \"Moved\" }")]
    public async Task An_edit_that_changes_the_id_is_refused(string text)
    {
        var file = CreateDatabase();
        await using (var database = await OpenAsync(file))
        {
            var browser = await BrowserAsync(database);
            browser.Results.Select([0]);
            _dialogs.Texts.Enqueue(text);

            await browser.EditCommand.ExecuteAsync(null);

            _dialogs.Errors.Should().Equal(CollectionBrowserViewModel.IdChangedMessage);
            CollectionBrowserViewModel.IdChangedMessage.Should().Contain("insert a copy, then delete the original");
            _dialogs.Editors.Single().IsSaved.Should().BeFalse();
            browser.Results.Values[0].AsDocument["name"].AsString.Should().Be("person 001");
        }

        using var reopened = new LiteDatabase(file);
        var people = reopened.GetCollection("people");
        people.Count().Should().Be(3);
        people.FindById(1)["name"].AsString.Should().Be("person 001");
        (people.FindById(20) is null).Should().BeTrue();
    }

    [AvaloniaFact]
    public async Task An_edit_that_changes_only_the_id_type_says_the_type_changed()
    {
        var file = CreateDatabase();
        await using (var database = await OpenAsync(file))
        {
            var browser = await BrowserAsync(database);
            browser.Results.Select([0]);
            _dialogs.Texts.Enqueue("{ \"_id\": 1.0, \"name\": \"Moved\" }");

            await browser.EditCommand.ExecuteAsync(null);

            var error = _dialogs.Errors.Should().ContainSingle().Subject;
            error.Should().Be(CollectionBrowserViewModel.IdTypeChangedMessage(BsonType.Int32, BsonType.Double));
            error.Should().Contain("type changed from Int32 to Double");
            _dialogs.Editors.Single().IsSaved.Should().BeFalse();
        }

        using var reopened = new LiteDatabase(file);
        var stored = reopened.GetCollection("people").FindById(1);
        stored["_id"].IsInt32.Should().BeTrue();
        stored["name"].AsString.Should().Be("person 001");
    }

    [AvaloniaFact]
    public async Task An_edit_of_a_document_deleted_meanwhile_is_refused_in_words()
    {
        var file = CreateDatabase();
        await using (var database = await OpenAsync(file))
        {
            var browser = await BrowserAsync(database);
            browser.Results.Select([1]);
            await database.Worker.RunAsync(db => db.GetCollection("people").Delete(2));
            _dialogs.Texts.Enqueue("{ \"_id\": 2, \"name\": \"Back\" }");

            await browser.EditCommand.ExecuteAsync(null);

            _dialogs.Errors.Should().ContainSingle().Which.Should().Contain("no longer in the collection");
            _dialogs.Editors.Single().IsSaved.Should().BeFalse();
        }

        using var reopened = new LiteDatabase(file);
        var people = reopened.GetCollection("people");
        (people.FindById(2) is null).Should().BeTrue();
        people.Count().Should().Be(2);
    }

    [AvaloniaFact]
    public async Task A_read_that_lands_while_delete_asks_reads_the_page_again_after_the_delete()
    {
        var file = CreateDatabase();
        await using (var database = await OpenAsync(file))
        {
            var browser = await BrowserAsync(database);
            browser.Results.Select([0, 2]);
            _dialogs.WhileConfirming = () => browser.RefreshCommand.ExecuteAsync(null);

            await browser.DeleteCommand.ExecuteAsync(null);

            browser.Results.Values.Select(value => value.AsDocument["_id"].AsInt32).Should().Equal(2);
            browser.Results.Caption.Should().Be("Documents 1–1 of 1");
            browser.Error.Should().BeNull();
        }

        using var reopened = new LiteDatabase(file);
        reopened.GetCollection("people").FindAll().Select(document => document["_id"].AsInt32).Should().Equal(2);
    }

    [AvaloniaFact]
    public async Task Deleting_every_document_of_a_later_page_shows_the_page_before()
    {
        var file = CreateDatabase();
        await using (var database = await OpenAsync(file))
        {
            var browser = await BrowserAsync(database);
            browser.PageSize = 2;
            await UiWait.UntilAsync(() => !browser.IsLoading && browser.CurrentPage!.PageSize == 2);
            await browser.NextCommand.ExecuteAsync(null);
            browser.CurrentPage!.PageIndex.Should().Be(1);
            browser.Results.Select([0]);

            await browser.DeleteCommand.ExecuteAsync(null);

            browser.CurrentPage!.PageIndex.Should().Be(0);
            browser.Results.Values.Select(value => value.AsDocument["_id"].AsInt32).Should().Equal(1, 2);
            browser.Results.Caption.Should().Be("Documents 1–2 of 2");
        }

        using var reopened = new LiteDatabase(file);
        reopened.GetCollection("people").FindAll().Select(document => document["_id"].AsInt32).Should().Equal(1, 2);
    }

    [AvaloniaFact]
    public async Task Delete_asks_first_then_deletes_the_selected_documents()
    {
        var file = CreateDatabase();
        await using (var database = await OpenAsync(file))
        {
            var browser = await BrowserAsync(database);
            browser.DeleteCommand.CanExecute(null).Should().BeFalse();
            browser.Results.Select([0, 2]);
            browser.DeleteCommand.CanExecute(null).Should().BeTrue();
            browser.EditCommand.CanExecute(null).Should().BeFalse();

            _dialogs.Confirm = false;
            await browser.DeleteCommand.ExecuteAsync(null);
            browser.Results.Count.Should().Be(3);
            var request = _dialogs.Confirms.Should().ContainSingle().Subject;
            request.Message.Should().Be("Delete 2 documents from people? This can't be undone.");
            request.ActionText.Should().Be("Delete documents");
            (await database.Worker.RunAsync(db => db.GetCollection("people").Count())).Should().Be(3);

            _dialogs.Confirm = true;
            await browser.DeleteCommand.ExecuteAsync(null);

            browser.Results.Values.Select(value => value.AsDocument["_id"].AsInt32).Should().Equal(2);
            browser.Results.Caption.Should().Be("Documents 1–1 of 1");
            browser.Error.Should().BeNull();
        }

        using var reopened = new LiteDatabase(file);
        reopened.GetCollection("people").FindAll().Select(document => document["_id"].AsInt32).Should().Equal(2);
    }

    [AvaloniaFact]
    public async Task A_read_only_database_disables_insert_edit_and_delete()
    {
        var file = CreateDatabase();
        var database = new DatabaseService(new ConnectionOptions(file) { ReadOnly = true });
        await database.OpenAsync();
        await using (database)
        {
            var browser = await BrowserAsync(database);
            browser.Results.Select([0]);

            browser.IsDatabaseReadOnly.Should().BeTrue();
            browser.Results.IsReadOnly.Should().BeTrue();
            browser.InsertCommand.CanExecute(null).Should().BeFalse();
            browser.EditCommand.CanExecute(null).Should().BeFalse();
            browser.DeleteCommand.CanExecute(null).Should().BeFalse();
            browser.Results.RequestEdit(browser.Results.Rows[0], null).Should().BeFalse();
            _dialogs.Editors.Should().BeEmpty();
        }
    }

    [AvaloniaFact]
    public async Task The_toolbar_buttons_and_F2_edit_through_the_view()
    {
        var file = CreateDatabase();
        var shell = new MainWindowViewModel([new WorkspaceFeature(), new CollectionBrowserFeature()]);
        var window = new MainWindow { DataContext = shell };
        window.Show();
        try
        {
            var browser = await OpenInShellAsync(shell, new ConnectionOptions(file));
            var results = window.GetVisualDescendants().OfType<DocumentResultsView>().Single();
            Button(results, "Insert").IsEffectivelyEnabled.Should().BeTrue();
            Button(results, "Edit").IsEffectivelyEnabled.Should().BeFalse();
            Button(results, "Delete").IsEffectivelyEnabled.Should().BeFalse();

            var grid = results.GetVisualDescendants().OfType<DataGrid>().Single();
            grid.SelectedIndex = 1;
            Dispatcher.UIThread.RunJobs();
            Button(results, "Edit").IsEffectivelyEnabled.Should().BeTrue();
            Button(results, "Delete").IsEffectivelyEnabled.Should().BeTrue();

            _dialogs.Texts.Enqueue("{ \"_id\": 2, \"name\": \"Pressed F2\" }");
            grid.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.F2, Source = grid });
            await UiWait.UntilAsync(() => _dialogs.Editors.Count == 1 && _dialogs.Editors[0].IsSaved);
            browser.Results.Values[1].AsDocument["name"].AsString.Should().Be("Pressed F2");

            _dialogs.Texts.Enqueue("{ \"_id\": 2, \"name\": \"Clicked Edit\" }");
            Button(results, "Edit").Command!.Execute(null);
            await UiWait.UntilAsync(() => _dialogs.Editors.Count == 2 && _dialogs.Editors[1].IsSaved);
            browser.Results.Values[1].AsDocument["name"].AsString.Should().Be("Clicked Edit");

            (await shell.CloseDatabaseAsync(browser.Database)).Should().BeTrue();
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }

        using var reopened = new LiteDatabase(file);
        reopened.GetCollection("people").FindById(2)["name"].AsString.Should().Be("Clicked Edit");
    }

    [AvaloniaFact]
    public async Task The_toolbar_buttons_are_disabled_on_a_read_only_database()
    {
        var file = CreateDatabase();
        var shell = new MainWindowViewModel([new WorkspaceFeature(), new CollectionBrowserFeature()]);
        var window = new MainWindow { DataContext = shell };
        window.Show();
        try
        {
            var browser = await OpenInShellAsync(shell, new ConnectionOptions(file) { ReadOnly = true });
            var results = window.GetVisualDescendants().OfType<DocumentResultsView>().Single();
            var grid = results.GetVisualDescendants().OfType<DataGrid>().Single();
            grid.SelectedIndex = 1;
            Dispatcher.UIThread.RunJobs();

            browser.Results.SelectedIndexes.Should().Equal(1);
            Button(results, "Insert").IsEffectivelyEnabled.Should().BeFalse();
            Button(results, "Edit").IsEffectivelyEnabled.Should().BeFalse();
            Button(results, "Delete").IsEffectivelyEnabled.Should().BeFalse();

            grid.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.F2, Source = grid });
            Dispatcher.UIThread.RunJobs();
            _dialogs.Editors.Should().BeEmpty();
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    private async Task<CollectionBrowserViewModel> OpenInShellAsync(MainWindowViewModel shell, ConnectionOptions options)
    {
        await shell.OpenAsync(options);
        Dispatcher.UIThread.RunJobs();
        var node = new SidebarNode(SidebarNodeKind.Collection, shell.Workspace.Databases[0].Database, "people");
        await shell.Sidebar.RunDefaultAsync(node);
        var browser = shell.Documents.OfType<CollectionBrowserViewModel>().Single();
        browser.Dialogs = _dialogs;
        await UiWait.UntilAsync(() => browser.CurrentPage is not null);
        return browser;
    }

    private static Button Button(Control parent, string content) =>
        parent.GetVisualDescendants().OfType<Button>().Single(button => Equals(button.Content, content));

    private async Task<CollectionBrowserViewModel> BrowserAsync(DatabaseService database)
    {
        var browser = new CollectionBrowserViewModel(new SidebarNode(SidebarNodeKind.Collection, database, "people")) { Dialogs = _dialogs };
        await browser.LoadAsync();
        browser.Error.Should().BeNull();
        return browser;
    }

    /// <summary>Three people, with _id 1 to 3.</summary>
    private string CreateDatabase()
    {
        var file = _folder.File("people.db");
        using var database = new LiteDatabase(file);
        database.GetCollection("people").Insert(BrowserQueryTests.People(3));
        return file;
    }

    private static async Task<DatabaseService> OpenAsync(string file)
    {
        var database = new DatabaseService(new ConnectionOptions(file));
        await database.OpenAsync();
        return database;
    }
}

/// <summary>
/// Types each queued text into the editor and saves, until a save succeeds or the texts run out,
/// then cancels; does the same with each queued name in the name dialog; answers every question
/// with <see cref="Confirm"/>, after running <see cref="WhileConfirming"/> if set.
/// </summary>
internal sealed class FakeBrowserDialogs : IBrowserDialogs
{
    public Queue<string> Texts { get; } = new();

    public List<JsonEditorViewModel> Editors { get; } = [];

    public List<string?> StartTexts { get; } = [];

    /// <summary>The error after each refused save, in order.</summary>
    public List<string?> Errors { get; } = [];

    public List<ConfirmRequest> Confirms { get; } = [];

    public bool Confirm { get; set; } = true;

    /// <summary>Runs while the question is open, before it is answered.</summary>
    public Func<Task>? WhileConfirming { get; set; }

    public Queue<string> Names { get; } = new();

    public List<NameDialogViewModel> NameDialogs { get; } = [];

    /// <summary>The error after each refused name, in order.</summary>
    public List<string?> NameErrors { get; } = [];

    public async Task EditJsonAsync(JsonEditorViewModel editor)
    {
        Editors.Add(editor);
        StartTexts.Add(editor.Text);
        var closed = false;
        editor.CloseRequested += (_, _) => closed = true;
        while (!closed && Texts.TryDequeue(out var text))
        {
            editor.Text = text;
            await editor.SaveCommand.ExecuteAsync(null);
            if (!editor.IsSaved)
            {
                Errors.Add(editor.Error);
            }
        }

        if (!closed)
        {
            editor.CancelCommand.Execute(null);
        }
    }

    public async Task<bool> ConfirmAsync(ConfirmRequest request)
    {
        Confirms.Add(request);
        if (WhileConfirming is { } whileConfirming)
        {
            await whileConfirming();
        }

        return Confirm;
    }

    /// <summary>The name, expression and unique flag to try in the create index dialog, in order.</summary>
    public Queue<(string Name, string Expression, bool Unique)> NewIndexes { get; } = new();

    public List<CreateIndexViewModel> IndexDialogs { get; } = [];

    /// <summary>The error after each refused index, in order.</summary>
    public List<string?> IndexErrors { get; } = [];

    public async Task CreateIndexAsync(CreateIndexViewModel dialog)
    {
        IndexDialogs.Add(dialog);
        var closed = false;
        dialog.CloseRequested += (_, _) => closed = true;
        while (!closed && NewIndexes.TryDequeue(out var index))
        {
            dialog.Name = index.Name;
            dialog.Expression = index.Expression;
            dialog.IsUnique = index.Unique;
            await dialog.SaveCommand.ExecuteAsync(null);
            if (!dialog.IsSaved)
            {
                IndexErrors.Add(dialog.Error);
            }
        }

        if (!closed)
        {
            dialog.CancelCommand.Execute(null);
        }
    }

    public async Task EditNameAsync(NameDialogViewModel dialog)
    {
        NameDialogs.Add(dialog);
        var closed = false;
        dialog.CloseRequested += (_, _) => closed = true;
        while (!closed && Names.TryDequeue(out var name))
        {
            dialog.Name = name;
            await dialog.SaveCommand.ExecuteAsync(null);
            if (!dialog.IsSaved)
            {
                NameErrors.Add(dialog.Error);
            }
        }

        if (!closed)
        {
            dialog.CancelCommand.Execute(null);
        }
    }
}
