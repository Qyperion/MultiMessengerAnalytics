namespace MultiMessengerAnalytics.Application.Utilities;

/// <summary>Draws a component again once a second while it counts down, and not at all otherwise.</summary>
public sealed class CountdownTicker(TimeProvider clock, Func<Task> render) : IDisposable
{
    private static readonly TimeSpan Second = TimeSpan.FromSeconds(1);

    private ITimer? _timer;

    public void Keep(bool counting)
    {
        if (counting)
            _timer ??= clock.CreateTimer(_ => _ = render(), null, Second, Second);
        else
            Dispose();
    }

    public void Dispose()
    {
        _timer?.Dispose();
        _timer = null;
    }
}
