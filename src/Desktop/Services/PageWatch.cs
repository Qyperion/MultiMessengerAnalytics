using Microsoft.AspNetCore.Components.Server.Circuits;

using System.Collections.Concurrent;

namespace MultiMessengerAnalytics.Desktop.Services;

/// <summary>Tells when the window has lost its page. PhotinoX does not say that the browser control's page process has
/// died, and the window would keep a picture nothing answers in; but the page's connection to the server ends with it,
/// and no other page comes.</summary>
internal sealed class PageWatch : CircuitHandler
{
    /// <summary>What a page takes to give way to the next one, with room to spare on a slow computer.</summary>
    private static readonly TimeSpan TimeForTheNextPage = TimeSpan.FromSeconds(5);

    private readonly ConcurrentDictionary<string, bool> _connected = new(StringComparer.Ordinal);

    private Action? _reload;

    public void OnPageLost(Action reload) => _reload = reload;

    public override Task OnConnectionUpAsync(Circuit circuit, CancellationToken cancellationToken)
    {
        _connected[circuit.Id] = true;
        return Task.CompletedTask;
    }

    public override Task OnConnectionDownAsync(Circuit circuit, CancellationToken cancellationToken)
    {
        if (_connected.TryRemove(circuit.Id, out _) && _connected.IsEmpty)
            _ = TellUnlessAnotherComesAsync();
        return Task.CompletedTask;
    }

    private async Task TellUnlessAnotherComesAsync()
    {
        await Task.Delay(TimeForTheNextPage).ConfigureAwait(false);
        if (_connected.IsEmpty)
            _reload?.Invoke();
    }
}
