using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Constants;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Models;

namespace MultiMessengerAnalytics.Infrastructure.DAL.Caching.Services;

public sealed class GlobalChatSelectionStore(Func<ICacheService?> cacheServiceAccessor) : IGlobalChatSelectionStore
{
    // One entry per user; the cache already scopes ids by session/user, so a fixed id is enough.
    private const string EntryId = "selection";

    private ICacheService Cache => cacheServiceAccessor()
        ?? throw new InvalidOperationException("The selection store requires the authenticated circuit cache, which is not available yet.");

    public async Task<IReadOnlyList<GlobalSelectionOverride>> Get(CancellationToken cancellationToken = default)
    {
        var (found, value) = await Cache.TryGet(EntryId, CacheConstants.GlobalSelectionStoreName, cancellationToken).ConfigureAwait(false);
        return found && value is CachedGlobalChatSelection cached ? cached.ToOverrides() : [];
    }

    public Task Save(IReadOnlyList<GlobalSelectionOverride> overrides, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(overrides);

        var cached = CachedGlobalChatSelection.FromOverrides(overrides);
        return Cache.Save(EntryId, cached, CacheConstants.GlobalSelectionStoreName, cancellationToken);
    }
}
