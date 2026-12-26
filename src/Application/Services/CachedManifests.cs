using MultiMessengerAnalytics.Application.Workflows.Steps;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Models;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Services;

namespace MultiMessengerAnalytics.Application.Services;

public static class CachedManifests
{
    /// <summary>The cache decrypts every manifest it reads, so callers run this off the circuit.</summary>
    public static async Task<IReadOnlyDictionary<string, CachedMessagesManifest>> ReadAsync(ICacheService cache, string storeName)
    {
        ArgumentNullException.ThrowIfNull(cache);

        var manifests = new Dictionary<string, CachedMessagesManifest>(StringComparer.Ordinal);
        foreach (var (id, entry) in await cache.GetAll(string.Empty, storeName).ConfigureAwait(false))
        {
            if (entry is CachedMessagesManifest { SchemaVersion: CachedMessagesManifest.CurrentSchemaVersion, ChunkCount: > 0 } manifest)
                manifests[id] = manifest;
        }

        return manifests;
    }

    /// <summary>Each kind's from its own store, as a user, a group and a channel can share a raw id. Runs off the circuit,
    /// as <see cref="ReadAsync"/> does.</summary>
    public static async Task<IReadOnlyDictionary<ConversationKind, IReadOnlyDictionary<string, CachedMessagesManifest>>> ReadEachAsync(
        ICacheService cache, params ConversationKind[] kinds)
    {
        var manifests = new Dictionary<ConversationKind, IReadOnlyDictionary<string, CachedMessagesManifest>>();
        foreach (var kind in kinds)
            manifests[kind] = await ReadAsync(cache, MessageCacheStores.Manifest(kind)).ConfigureAwait(false);

        return manifests;
    }

    /// <inheritdoc cref="ReadEachAsync"/>
    public static async Task<IReadOnlyDictionary<ConversationKind, IReadOnlySet<string>>> ReadIdsOfEachAsync(
        ICacheService cache, params ConversationKind[] kinds) =>
        (await ReadEachAsync(cache, kinds).ConfigureAwait(false))
            .ToDictionary(pair => pair.Key, IReadOnlySet<string> (pair) => pair.Value.Keys.ToHashSet(StringComparer.Ordinal));
}
