namespace MultiMessengerAnalytics.E2ETests.Infrastructure;

/// <summary>The test host with the made-up live messenger, shared by the classes that sign in to it and started by the
/// first of them: a run of the file providers' classes alone starts none.</summary>
public sealed class SyntheticHost : IAsyncDisposable
{
    private readonly AppHost _host = new(HostProject.Synthetic);
    private readonly Lock _startLock = new();
    private Task? _start;

    public async Task<AppHost> StartedAsync()
    {
        lock (_startLock)
            _start ??= _host.InitializeAsync().AsTask();

        await _start;
        return _host;
    }

    public ValueTask DisposeAsync() => _host.DisposeAsync();
}
