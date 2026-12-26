using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Workflows.Steps;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;

using Serilog;

namespace MultiMessengerAnalytics.Application.Services;

/// <summary>The chats whose messages are already on this computer: opening one fetches only what is new.</summary>
public static class CachedConversations
{
    /// <returns>Null while the post-auth cache has not arrived or its manifests could not be read: ask again later.</returns>
    public static async Task<IReadOnlySet<string>?> ReadIdsAsync(ScopedAppState appState, ConversationKind kind)
    {
        if (appState.Services.CacheService is not { } cache)
            return null;

        if (!appState.Caches(UserSettings.CacheMessages))
            return new HashSet<string>();

        var storeName = MessageCacheStores.Manifest(kind);
        try
        {
            var manifests = await Task.Run(() => CachedManifests.ReadAsync(cache, storeName)).ConfigureAwait(false);
            return manifests.Keys.ToHashSet(StringComparer.Ordinal);
        }
        catch (Exception ex)
        {
            // The mark is a hint; a failed manifest read must not take its page down with it.
            Log.Warning(ex, "Failed to read cached-message manifests from {StoreName}", storeName);
            return null;
        }
    }
}
