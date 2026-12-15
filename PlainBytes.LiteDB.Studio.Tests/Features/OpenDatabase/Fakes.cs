using PlainBytes.LiteDB.Studio.Features.OpenDatabase;
using PlainBytes.LiteDB.Studio.Services;

namespace PlainBytes.LiteDB.Studio.Tests.Features.OpenDatabase;

/// <summary>Records what it is asked to open, and fails with <see cref="Error"/> if it is set.</summary>
internal sealed class FakeOpener : IDatabaseOpener
{
    public List<ConnectionOptions> Opened { get; } = [];

    public Exception? Error { get; set; }

    public Task OpenAsync(ConnectionOptions options)
    {
        Opened.Add(options);
        return Error is null ? Task.CompletedTask : Task.FromException(Error);
    }
}

/// <summary>Opens with a real <see cref="DatabaseService"/>, as the workspace will, and closes them all on dispose.</summary>
internal sealed class ServiceOpener : IDatabaseOpener, IAsyncDisposable
{
    private readonly List<DatabaseService> _services = [];

    public async Task OpenAsync(ConnectionOptions options)
    {
        var service = new DatabaseService(options);
        await service.OpenAsync();
        _services.Add(service);
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var service in _services)
        {
            await service.DisposeAsync();
        }
    }
}

internal sealed class FakeFilePicker(string? path) : IFilePicker
{
    public List<string> Calls { get; } = [];

    public Task<string?> PickExistingAsync()
    {
        Calls.Add("existing");
        return Task.FromResult(path);
    }

    public Task<string?> PickNewAsync()
    {
        Calls.Add("new");
        return Task.FromResult(path);
    }
}
