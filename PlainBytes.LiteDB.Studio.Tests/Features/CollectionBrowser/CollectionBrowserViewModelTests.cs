using Avalonia.Headless.XUnit;
using AwesomeAssertions;
using PlainBytes.LiteDB.Studio.Features;
using PlainBytes.LiteDB.Studio.Features.CollectionBrowser;
using PlainBytes.LiteDB.Studio.Services;
using PlainBytes.LiteDB.Studio.Tests.Services;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Features.CollectionBrowser;

public sealed class CollectionBrowserViewModelTests : IDisposable
{
    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [AvaloniaFact]
    public async Task It_loads_the_first_page_with_a_caption_and_the_pager_in_the_toolbar()
    {
        await using var database = await OpenAsync(CreateDatabase());
        var browser = Browser(database);

        await browser.LoadAsync();

        browser.Error.Should().BeNull();
        browser.IsLoading.Should().BeFalse();
        browser.Title.Should().Be("people");
        browser.Results.Count.Should().Be(100);
        browser.Results.Caption.Should().Be("Documents 1–100 of 300");
        browser.Results.Columns.Should().Equal("_id", "name", "age");
        browser.Results.ToolbarContent.Should().BeSameAs(browser);
        browser.Results.IsReadOnly.Should().BeFalse();
        browser.PreviousCommand.CanExecute(null).Should().BeFalse();
        browser.NextCommand.CanExecute(null).Should().BeTrue();
    }

    [AvaloniaFact]
    public async Task Next_and_previous_move_within_the_pages_and_keep_the_columns()
    {
        await using var database = await OpenAsync(CreateDatabase());
        var browser = Browser(database);
        await browser.LoadAsync();

        await browser.NextCommand.ExecuteAsync(null);
        browser.Results.Caption.Should().Be("Documents 101–200 of 300");
        browser.Results.Values[0].AsDocument["_id"].AsInt32.Should().Be(101);
        // Documents past 100 list age before name; the columns of the first page stay.
        browser.Results.Columns.Should().Equal("_id", "name", "age");

        await browser.NextCommand.ExecuteAsync(null);
        browser.Results.Caption.Should().Be("Documents 201–300 of 300");
        browser.NextCommand.CanExecute(null).Should().BeFalse();
        browser.PreviousCommand.CanExecute(null).Should().BeTrue();

        await browser.PreviousCommand.ExecuteAsync(null);
        browser.Results.Caption.Should().Be("Documents 101–200 of 300");
        browser.CurrentPage!.PageIndex.Should().Be(1);
    }

    [AvaloniaFact]
    public async Task Applying_a_filter_shows_its_first_page()
    {
        await using var database = await OpenAsync(CreateDatabase());
        var browser = Browser(database);
        await browser.LoadAsync();
        await browser.NextCommand.ExecuteAsync(null);

        browser.FilterText = "$.age > 30";
        await browser.ApplyCommand.ExecuteAsync(null);

        browser.Results.Caption.Should().Be("Documents 1–100 of 114");
        browser.Results.Values.Should().OnlyContain(value => value.AsDocument["age"].AsInt32 > 30);
        browser.CurrentPage!.PageIndex.Should().Be(0);
    }

    [AvaloniaFact]
    public async Task Sorting_descending_applies_at_once()
    {
        await using var database = await OpenAsync(CreateDatabase());
        var browser = Browser(database);
        await browser.LoadAsync();

        browser.SortText = "$.age";
        browser.IsDescending = true;
        browser.IsLoading.Should().BeTrue();
        await UiWait.UntilAsync(() => !browser.IsLoading);

        var ages = browser.Results.Values.Select(value => value.AsDocument["age"].AsInt32).ToList();
        ages.Should().BeInDescendingOrder();
        ages[0].Should().Be(49);
        browser.IsAscending.Should().BeFalse();

        browser.IsAscending = true;
        await UiWait.UntilAsync(() => !browser.IsLoading);
        browser.Results.Values[0].AsDocument["age"].AsInt32.Should().Be(0);
    }

    [AvaloniaFact]
    public async Task An_invalid_expression_shows_its_message_and_keeps_the_last_page()
    {
        await using var database = await OpenAsync(CreateDatabase());
        var browser = Browser(database);
        await browser.LoadAsync();
        await browser.NextCommand.ExecuteAsync(null);
        var shown = browser.Results.Values.ToList();

        browser.FilterText = "$.age >";
        await browser.ApplyCommand.ExecuteAsync(null);

        browser.HasError.Should().BeTrue();
        browser.Error.Should().StartWith("The documents of people could not be loaded. ")
            .And.NotBe("The documents of people could not be loaded. ");
        browser.Results.Values.Should().Equal(shown);
        browser.Results.Caption.Should().Be("Documents 101–200 of 300");

        // Paging keeps the filter that last applied.
        await browser.NextCommand.ExecuteAsync(null);
        browser.Error.Should().BeNull();
        browser.Results.Caption.Should().Be("Documents 201–300 of 300");

        browser.SortText = "$.name ==";
        browser.FilterText = null;
        await browser.ApplyCommand.ExecuteAsync(null);
        browser.HasError.Should().BeTrue();
        browser.Results.Caption.Should().Be("Documents 201–300 of 300");
    }

    [AvaloniaFact]
    public async Task Changing_the_page_size_keeps_the_first_document_in_view()
    {
        await using var database = await OpenAsync(CreateDatabase());
        var browser = Browser(database);
        await browser.LoadAsync();
        await browser.NextCommand.ExecuteAsync(null);

        browser.PageSize = 50;
        await UiWait.UntilAsync(() => !browser.IsLoading);
        browser.Results.Caption.Should().Be("Documents 101–150 of 300");

        browser.PageSize = 500;
        await UiWait.UntilAsync(() => !browser.IsLoading);
        browser.Results.Caption.Should().Be("Documents 1–300 of 300");
        browser.NextCommand.CanExecute(null).Should().BeFalse();
    }

    [AvaloniaFact]
    public async Task Refresh_reads_the_page_again_and_clamps_it_to_the_pages_left()
    {
        var file = CreateDatabase();
        await using var database = await OpenAsync(file);
        var browser = Browser(database);
        await browser.LoadAsync();
        await browser.NextCommand.ExecuteAsync(null);
        await browser.NextCommand.ExecuteAsync(null);

        await database.Worker.RunAsync(db => db.GetCollection("people").DeleteMany("$._id > 150"));
        await browser.RefreshCommand.ExecuteAsync(null);

        browser.Results.Caption.Should().Be("Documents 101–150 of 150");
        browser.CurrentPage!.PageIndex.Should().Be(1);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_refresh_or_page_size_change_while_a_filter_loads_keeps_the_filter(bool pageSize)
    {
        await using var database = await OpenAsync(CreateDatabase());
        var browser = Browser(database);
        await browser.LoadAsync();
        await browser.NextCommand.ExecuteAsync(null);
        using var gate = new ManualResetEventSlim();
        Task? blocker = null;
        try
        {
            // Hold the worker so the filter is still loading when the second read arrives.
            blocker = database.Worker.RunAsync(() => gate.Wait());
            browser.FilterText = "$.age > 30";
            var applying = browser.ApplyCommand.ExecuteAsync(null);
            Task second;
            if (pageSize)
            {
                browser.PageSize = 500;
                second = Task.CompletedTask;
            }
            else
            {
                second = browser.RefreshCommand.ExecuteAsync(null);
            }

            gate.Set();
            await applying;
            await second;
            await UiWait.UntilAsync(() => !browser.IsLoading);

            browser.Error.Should().BeNull();
            browser.Results.Caption.Should().Be(pageSize ? "Documents 1–114 of 114" : "Documents 1–100 of 114");
            browser.Results.Values.Should().OnlyContain(value => value.AsDocument["age"].AsInt32 > 30);
            browser.PageSize.Should().Be(pageSize ? 500 : 100);
        }
        finally
        {
            gate.Set();
            if (blocker is not null)
            {
                await blocker;
            }
        }
    }

    [AvaloniaFact]
    public async Task An_expression_that_fails_on_the_worker_shows_its_message_and_keeps_the_last_page()
    {
        await using var database = await OpenAsync(CreateDatabase());
        var browser = Browser(database);
        browser.SortText = "SUBSTRING($.name, 7, 3)";
        await browser.LoadAsync();
        browser.Error.Should().BeNull();
        var shown = browser.Results.Values.ToList();

        // A name too short for the substring throws once the sort reaches it.
        await database.Worker.RunAsync(db => db.GetCollection("people").Insert(new BsonDocument { ["_id"] = 1000, ["name"] = "x", ["age"] = 1 }));
        await browser.ApplyCommand.ExecuteAsync(null);

        browser.Error.Should().StartWith("The documents of people could not be loaded. ")
            .And.NotBe("The documents of people could not be loaded. ");
        browser.Results.Values.Should().Equal(shown);
        browser.Results.Caption.Should().Be("Documents 1–100 of 300");
    }

    [AvaloniaFact]
    public async Task A_failed_page_size_change_puts_the_page_size_back()
    {
        await using var database = await OpenAsync(CreateDatabase());
        var browser = Browser(database);
        browser.FilterText = "SUBSTRING($.name, 7, 3) != ''";
        await browser.LoadAsync();
        browser.Results.Caption.Should().Be("Documents 1–100 of 300");

        await database.Worker.RunAsync(db => db.GetCollection("people").Insert(new BsonDocument { ["_id"] = 1000, ["name"] = "x", ["age"] = 1 }));
        browser.PageSize = 50;
        await UiWait.UntilAsync(() => !browser.IsLoading);

        browser.HasError.Should().BeTrue();
        browser.PageSize.Should().Be(100);
        browser.Results.Caption.Should().Be("Documents 1–100 of 300");
        browser.CurrentPage!.PageSize.Should().Be(100);
    }

    [AvaloniaFact]
    public async Task An_empty_collection_shows_no_documents()
    {
        await using var database = await OpenAsync(CreateDatabase());
        var browser = new CollectionBrowserViewModel(new SidebarNode(SidebarNodeKind.Collection, database, "missing"));

        await browser.LoadAsync();

        browser.Error.Should().BeNull();
        browser.Results.Caption.Should().Be("No documents");
        browser.NextCommand.CanExecute(null).Should().BeFalse();
        browser.PreviousCommand.CanExecute(null).Should().BeFalse();
    }

    [AvaloniaFact]
    public async Task Repoint_while_a_page_loads_reads_it_again_from_the_new_name()
    {
        await using var database = await OpenAsync(CreateDatabase());
        var browser = Browser(database);
        await browser.LoadAsync();
        await database.Worker.RunAsync(db => db.RenameCollection("people", "staff"));

        // Hold the worker so the refresh stays loading, from the old name, until Repoint has run.
        using var gate = new ManualResetEventSlim();
        var held = database.Worker.RunAsync(_ => gate.Wait());
        var refresh = browser.RefreshCommand.ExecuteAsync(null);
        browser.IsLoading.Should().BeTrue();

        browser.Repoint("staff");
        gate.Set();
        await held;
        await refresh;
        await UiWait.UntilAsync(() => !browser.IsLoading);

        browser.Error.Should().BeNull();
        browser.Title.Should().Be("staff");
        browser.Results.Count.Should().Be(100);
        browser.Results.Caption.Should().Be("Documents 1–100 of 300");
        browser.Indexes.Collection.Should().Be("staff");
    }

    [AvaloniaFact]
    public async Task It_browses_collections_only()
    {
        await using var database = new DatabaseService(new ConnectionOptions(_folder.File("unopened.db")));

        var system = () => new CollectionBrowserViewModel(new SidebarNode(SidebarNodeKind.SystemCollection, database, "$cols"));
        var root = () => new CollectionBrowserViewModel(new SidebarNode(SidebarNodeKind.Database, database));

        system.Should().Throw<ArgumentException>();
        root.Should().Throw<ArgumentException>();
    }

    private static CollectionBrowserViewModel Browser(DatabaseService database) =>
        new(new SidebarNode(SidebarNodeKind.Collection, database, "people"));

    /// <summary>300 people; those past 100 list their keys as _id, age, name.</summary>
    private string CreateDatabase()
    {
        var file = _folder.File("people.db");
        using var database = new LiteDatabase(file);
        database.GetCollection("people").Insert(BrowserQueryTests.People(300).Select(person =>
            person["_id"].AsInt32 <= 100
                ? person
                : new BsonDocument { ["_id"] = person["_id"], ["age"] = person["age"], ["name"] = person["name"] }));
        return file;
    }

    private static async Task<DatabaseService> OpenAsync(string file)
    {
        var database = new DatabaseService(new ConnectionOptions(file));
        await database.OpenAsync();
        return database;
    }
}
