using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Services;

using Serilog;

namespace MultiMessengerAnalytics.Application.Services;

/// <summary>Pictures and names the provider was asked for, kept by key in one store of the session's cache, and only
/// where the session caches photos.</summary>
internal sealed class CachedProviderBytes(ScopedAppState appState, string storeName)
{
    private ICacheService? Cache => appState.CacheFor(UserSettings.CachePhotos);

    public async Task<byte[]?> GetAsync(string key)
    {
        if (Cache is not { } cache)
            return null;

        var (found, value) = await cache.TryGet(key, storeName).ConfigureAwait(false);
        return found && value is byte[] { Length: > 0 } bytes ? bytes : null;
    }

    public async Task KeepAsync(string key, byte[] bytes)
    {
        if (Cache is { } cache)
            await cache.Save(key, bytes, storeName).ConfigureAwait(false);
    }

    // A picture that cannot be drawn is not worth failing a page over: what stands in for it is shown instead.
    public static async Task<T?> AskAsync<T>(Func<Task<T>> call, string subject)
    {
        try
        {
            return await call().ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            Log.Warning(exception, "Could not get {Subject} from the provider", subject);
            return default;
        }
    }
}
