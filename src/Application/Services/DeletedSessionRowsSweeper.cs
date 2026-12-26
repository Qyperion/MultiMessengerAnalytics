using MultiMessengerAnalytics.Infrastructure.Auth.Services;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Constants;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Services;

using Serilog;

namespace MultiMessengerAnalytics.Application.Services;

/// <summary>A deleted session's key went with it: nothing reads its rows, and nothing else deletes them.</summary>
public sealed class DeletedSessionRowsSweeper(ISessionStore sessions, IServiceScopeFactory scopeFactory)
{
    /// <returns>Sessions swept, counted once per store.</returns>
    public async Task<int> SweepAsync(CancellationToken cancellationToken = default)
    {
        using var scope = scopeFactory.CreateScope();
        var cache = scope.ServiceProvider.GetRequiredService<ICacheService>();

        int swept = 0;
        foreach (var storeName in CacheConstants.AllStoreNames)
        {
            var ids = await cache.GetIds(SessionScopedCacheService.AnySessionPrefix, storeName, cancellationToken).ConfigureAwait(false);
            var sessionIds = ids
                .Select(SessionScopedCacheService.SessionIdOf)
                .OfType<string>()
                .Distinct(StringComparer.Ordinal);

            foreach (var sessionId in sessionIds)
            {
                // Asked per session rather than listed once: the other host may have created this session since.
                if (sessions.Get(sessionId) is not null)
                    continue;

                await cache.DeleteByPrefix(SessionScopedCacheService.BuildPrefix(sessionId), storeName, cancellationToken).ConfigureAwait(false);
                swept++;
                Log.Information("Deleted the {StoreName} rows of session {SessionId}, which no longer exists", storeName, sessionId);
            }
        }

        return swept;
    }
}
