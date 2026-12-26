using MultiMessengerAnalytics.ConversationProvider;

using Serilog;

namespace MultiMessengerAnalytics.Application.Services;

/// <summary>Process-wide, so every circuit of a session (another tab, a reload) reuses one provider.</summary>
public sealed class DataProviderCacheService : IDataProviderCacheService, IDisposable
{
    private const string CachedProviderDisposeFailure = "Failed to dispose cached IDataProvider";

    // One lock for taking a provider and for closing, so a provider is either taken before the close releases
    // everything or refused after it; providers are released outside it.
    private readonly Lock _lock = new();
    private readonly Dictionary<string, IDataProvider> _providers = [];
    private bool _disposed;

    public DataProviderCacheService(IHostApplicationLifetime lifetime)
    {
        // A disposed provider writes its session once more through a new DI scope, so the providers go on
        // ApplicationStopped, while the container still serves that write.
        lifetime.ApplicationStopped.Register(Dispose);
    }

    public IDataProvider? LoadDataProvider(string sessionId)
    {
        if (string.IsNullOrEmpty(sessionId))
            return null;

        lock (_lock)
            return _disposed ? null : _providers.GetValueOrDefault(sessionId);
    }

    public bool TrySaveDataProvider(IDataProvider dataProvider, string sessionId)
    {
        ArgumentNullException.ThrowIfNull(dataProvider);
        ArgumentException.ThrowIfNullOrEmpty(sessionId);

        IDataProvider? replaced;
        lock (_lock)
        {
            if (_disposed)
                return false;

            _providers.TryGetValue(sessionId, out replaced);
            _providers[sessionId] = dataProvider;
        }

        if (replaced is not null && !ReferenceEquals(replaced, dataProvider))
            TryDispose(replaced, CachedProviderDisposeFailure);

        return true;
    }

    public void RemoveDataProvider(string sessionId)
    {
        if (string.IsNullOrEmpty(sessionId))
            return;

        IDataProvider? provider;
        lock (_lock)
        {
            if (!_providers.Remove(sessionId, out provider))
                return;
        }

        TryDispose(provider, CachedProviderDisposeFailure);
    }

    public void Dispose()
    {
        IDataProvider[] providers;
        lock (_lock)
        {
            if (_disposed)
                return;

            _disposed = true;
            providers = [.. _providers.Values];
            _providers.Clear();
        }

        foreach (var provider in providers)
            TryDispose(provider, CachedProviderDisposeFailure);
    }

    internal static void TryDispose(IDataProvider provider, string failureMessage)
    {
        if (provider is not IDisposable disposable)
            return;

        try
        {
            disposable.Dispose();
        }
        catch (Exception ex)
        {
            Log.Warning(ex, failureMessage);
        }
    }
}
