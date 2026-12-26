using MultiMessengerAnalytics.Application.Workflows.Steps;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Constants;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Services;

namespace MultiMessengerAnalytics.Application.Services;

/// <summary>Leaves the persisted-analytics stores out on purpose: only the Cache page clears them.</summary>
internal static class CacheStoreSelection
{
    public static IReadOnlyList<string> CacheStoresFor(UserSettings flags)
    {
        var stores = new List<string>();

        if (flags.HasFlag(UserSettings.CacheBasicUserInfo))
            stores.Add(CacheConstants.BasicUserInfoStoreName);

        if (flags.HasFlag(UserSettings.CacheConversationsList))
            stores.Add(CacheConstants.ConversationsListStoreName);

        if (flags.HasFlag(UserSettings.CachePhotos))
        {
            stores.AddRange(MessageCacheStores.OfEveryKind(MessageCacheStores.Photos));
            stores.Add(CacheConstants.StickersStoreName);
            stores.Add(CacheConstants.MediaPreviewsStoreName);
        }

        if (flags.HasFlag(UserSettings.CacheMessagesCount))
            stores.AddRange(MessageCacheStores.OfEveryKind(MessageCacheStores.Count));

        if (flags.HasFlag(UserSettings.CacheMessages))
        {
            stores.AddRange(MessageCacheStores.OfEveryKind(kind => [MessageCacheStores.Chunks(kind), MessageCacheStores.Manifest(kind)]));
            stores.Add(CacheConstants.ChannelCountersMetaStoreName);
        }

        return stores;
    }

    /// <summary>Takes the session-scoped cache: the raw DI one would wipe every account's rows.</summary>
    public static async Task ClearAsync(ICacheService? sessionCache, UserSettings flags)
    {
        if (sessionCache is null)
            return;

        foreach (var storeName in CacheStoresFor(flags))
            await sessionCache.ClearAll(storeName).ConfigureAwait(false);
    }
}
