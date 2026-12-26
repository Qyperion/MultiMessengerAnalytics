namespace MultiMessengerAnalytics.ConversationProvider.Telegram.Services;

/// <summary>Capped so a large flood cannot freeze the pipeline; the retry layer honours the exact penalty.</summary>
public sealed class FloodWaitCoordinator(TimeProvider? timeProvider = null)
{
    private static readonly TimeSpan MaxCooldown = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan MaxSingleDelay = TimeSpan.FromSeconds(5);

    private readonly TimeProvider _time = timeProvider ?? TimeProvider.System;
    private long _resumeAtTicks;

    public void RegisterFlood(int seconds)
    {
        if (seconds <= 0)
            return;

        var capped = TimeSpan.FromSeconds(Math.Min(seconds, MaxCooldown.TotalSeconds));
        var candidate = _time.GetUtcNow().Add(capped).UtcTicks;

        // Keep the furthest resume point so a shorter, later flood never shortens an active cooldown.
        long current;
        do
        {
            current = Interlocked.Read(ref _resumeAtTicks);
            if (candidate <= current)
                return;
        }
        while (Interlocked.CompareExchange(ref _resumeAtTicks, candidate, current) != current);
    }

    public async Task WaitAsync(CancellationToken cancellationToken)
    {
        while (true)
        {
            var resumeAt = new DateTimeOffset(Interlocked.Read(ref _resumeAtTicks), TimeSpan.Zero);
            var remaining = resumeAt - _time.GetUtcNow();
            if (remaining <= TimeSpan.Zero)
                return;

            // In slices, so a later, longer flood can extend the wait.
            await Task.Delay(remaining < MaxSingleDelay ? remaining : MaxSingleDelay, _time, cancellationToken).ConfigureAwait(false);
        }
    }
}
