using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using AwesomeAssertions;
using PlainBytes.LiteDB.Studio.Features;
using PlainBytes.LiteDB.Studio.Services;
using PlainBytes.LiteDB.Studio.Shell;
using PlainBytes.LiteDB.Studio.Tests.Services;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Shell;

public sealed class CloseAllTests : IDisposable
{
    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public async Task Guards_that_answer_at_once_are_asked_once()
    {
        var host = new DocumentHostViewModel();
        var first = new GuardedDocumentViewModel { AllowClose = true };
        var second = new GuardedDocumentViewModel { AllowClose = true };
        host.Open(first);
        host.Open(second);

        (await host.CanCloseAllAsync()).Should().BeTrue();

        (first.Asked, second.Asked).Should().Be((1, 1));
    }

    [Fact]
    public async Task After_a_guard_waited_every_guard_is_asked_again()
    {
        var host = new DocumentHostViewModel();
        var waiting = new GuardedDocumentViewModel { Answer = new TaskCompletionSource<bool>() };
        var quick = new GuardedDocumentViewModel { AllowClose = true };
        host.Open(waiting);
        host.Open(quick);

        var asking = host.CanCloseAllAsync();
        asking.IsCompleted.Should().BeFalse();
        waiting.Answer!.SetResult(true);

        (await asking).Should().BeTrue();
        (waiting.Asked, quick.Asked).Should().Be((2, 2), "the first pass waited, so a second one checks nothing changed meanwhile");
    }

    [Fact]
    public async Task A_document_opened_while_a_guard_waits_is_asked_and_can_stop_the_close()
    {
        var host = new DocumentHostViewModel();
        var waiting = new GuardedDocumentViewModel { Answer = new TaskCompletionSource<bool>() };
        host.Open(waiting);

        var asking = host.CanCloseAllAsync();
        var opened = new GuardedDocumentViewModel { AllowClose = false };
        host.Open(opened);
        waiting.Answer!.SetResult(true);

        (await asking).Should().BeFalse("the document opened meanwhile refused");
        opened.Asked.Should().Be(1);
        host.Documents.Should().Equal(waiting, opened);
    }

    [Fact]
    public async Task A_refusal_on_any_pass_stops_at_once()
    {
        var host = new DocumentHostViewModel();
        var waiting = new GuardedDocumentViewModel { Answer = new TaskCompletionSource<bool>() };
        var refusing = new GuardedDocumentViewModel { AllowClose = false };
        host.Open(waiting);
        host.Open(refusing);

        var asking = host.CanCloseAllAsync();
        waiting.Answer!.SetResult(true);

        (await asking).Should().BeFalse();
        (waiting.Asked, refusing.Asked).Should().Be((1, 1));
    }

    [Fact]
    public async Task A_cancelled_close_tells_every_guard_and_an_agreed_one_hears_nothing()
    {
        var host = new DocumentHostViewModel();
        var agreeing = new CountingGuard(true);
        var refusing = new CountingGuard(false);
        host.Open(agreeing);
        host.Open(refusing);

        (await host.CanCloseAllAsync()).Should().BeFalse();
        (agreeing.Cancelled, refusing.Cancelled).Should().Be((1, 1));

        (await host.CloseAsync(refusing)).Should().BeFalse();
        refusing.Cancelled.Should().Be(2, "a single tab that refuses hears it too");

        refusing.Allow = true;
        (await host.CanCloseAllAsync()).Should().BeTrue();
        (agreeing.Cancelled, refusing.Cancelled).Should().Be((1, 2), "a close that goes on cancels nothing");
    }

    private sealed class CountingGuard(bool allow) : IDocument, ICloseGuard
    {
        public bool Allow { get; set; } = allow;

        public int Cancelled { get; private set; }

        public string Title => "Counting";

        public Task<bool> CanCloseAsync() => Task.FromResult(Allow);

        public void CloseCancelled() => Cancelled++;
    }

    [AvaloniaFact]
    public async Task A_document_refused_after_it_was_created_is_disposed()
    {
        var feature = new RefusedFeature();
        var shell = new MainWindowViewModel([feature]);
        try
        {
            await shell.OpenAsync(new ConnectionOptions(_folder.CreateDatabase("orders.db")));
            var database = shell.Workspace.Databases[0].Database;
            feature.Database = database;

            // A guard that waits keeps the database closing.
            var guard = new WaitingDatabaseDocument(database);
            shell.OpenDocument(guard);
            var closing = shell.CloseDatabaseAsync(database);
            Dispatcher.UIThread.RunJobs();
            closing.IsCompleted.Should().BeFalse();

            FluentActions.Invoking(() => shell.OpenDocument(RefusedFeature.AsyncKind))
                .Should().Throw<InvalidOperationException>().WithMessage(MainWindowViewModel.DatabaseClosingMessage);
            FluentActions.Invoking(() => shell.OpenDocument(RefusedFeature.SyncKind))
                .Should().Throw<InvalidOperationException>().WithMessage(MainWindowViewModel.DatabaseClosingMessage);
            Dispatcher.UIThread.RunJobs();

            feature.Created.Should().HaveCount(2);
            feature.Created.Should().AllSatisfy(document => document.IsDisposed.Should().BeTrue());
            shell.Documents.Should().NotContain(feature.Created);

            guard.Answer.SetResult(true);
            (await closing).Should().BeTrue();
        }
        finally
        {
            await shell.ShutdownAsync();
        }
    }

    private interface IRefusedDocument : IDatabaseDocument, IDocument
    {
        bool IsDisposed { get; }
    }

    /// <summary>Creates its documents on the database it is given, whatever node they open on.</summary>
    private sealed class RefusedFeature : IStudioFeature
    {
        public const string AsyncKind = "refused-async";
        public const string SyncKind = "refused-sync";

        public DatabaseService? Database { get; set; }

        public List<IRefusedDocument> Created { get; } = [];

        public void Register(IStudioRegistrar registrar)
        {
            registrar.AddDocument(AsyncKind, _ => Add(new AsyncDocument(Database!)));
            registrar.AddDocument(SyncKind, _ => Add(new SyncDocument(Database!)));
        }

        private IDocument Add(IRefusedDocument document)
        {
            Created.Add(document);
            return document;
        }
    }

    private sealed class AsyncDocument(DatabaseService database) : IRefusedDocument, IAsyncDisposable
    {
        public DatabaseService Database { get; } = database;

        public string Title => "Async";

        public bool IsDisposed { get; private set; }

        public async ValueTask DisposeAsync()
        {
            await Task.Yield();
            IsDisposed = true;
        }
    }

    private sealed class SyncDocument(DatabaseService database) : IRefusedDocument, IDisposable
    {
        public DatabaseService Database { get; } = database;

        public string Title => "Sync";

        public bool IsDisposed { get; private set; }

        public void Dispose() => IsDisposed = true;
    }

    private sealed class WaitingDatabaseDocument(DatabaseService database) : IDocument, IDatabaseDocument, ICloseGuard
    {
        public DatabaseService Database { get; } = database;

        public string Title => "Waiting";

        public TaskCompletionSource<bool> Answer { get; } = new();

        public Task<bool> CanCloseAsync() => Answer.Task;
    }
}
