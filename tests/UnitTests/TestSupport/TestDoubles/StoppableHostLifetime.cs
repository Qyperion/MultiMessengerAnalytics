using Microsoft.Extensions.Hosting;

namespace MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

internal sealed class StoppableHostLifetime : IHostApplicationLifetime
{
    private readonly CancellationTokenSource _stopped = new();

    public CancellationToken ApplicationStarted => CancellationToken.None;
    public CancellationToken ApplicationStopping => CancellationToken.None;
    public CancellationToken ApplicationStopped => _stopped.Token;

    public void StopApplication() => throw new NotSupportedException();

    public void Stop() => _stopped.Cancel();
}
