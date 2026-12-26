namespace MultiMessengerAnalytics.Application.Utilities;

/// <summary>A throttled tick may be the last, so whoever finishes the work publishes unconditionally.</summary>
public sealed class NotificationThrottle(TimeSpan interval, TimeProvider time)
{
    private long _lastTicks;

    public bool TryEnter()
    {
        var now = time.GetUtcNow().UtcTicks;
        var last = Interlocked.Read(ref _lastTicks);
        if (now - last < interval.Ticks)
            return false;

        return Interlocked.CompareExchange(ref _lastTicks, now, last) == last;
    }
}
