using Microsoft.Extensions.Options;

namespace MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

internal sealed class StaticOptionsMonitor<TOptions>(TOptions options) : IOptionsMonitor<TOptions>
{
    public TOptions CurrentValue => options;

    public TOptions Get(string? name) => options;

    public IDisposable OnChange(Action<TOptions, string> listener) => NoopDisposable.Instance;

    private sealed class NoopDisposable : IDisposable
    {
        public static readonly NoopDisposable Instance = new();

        public void Dispose()
        {
        }
    }
}
