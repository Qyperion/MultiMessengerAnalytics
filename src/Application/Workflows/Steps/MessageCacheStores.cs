using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Constants;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Models;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Services;

using System.Globalization;

namespace MultiMessengerAnalytics.Application.Workflows.Steps;

/// <summary>The one place a conversation's kind picks its cache stores. A user, a basic group and a channel can share a raw
/// numeric id, so each kind keeps its messages, counts and photos in stores of its own.</summary>
public static class MessageCacheStores
{
    public static string Chunks(ConversationKind kind) => kind switch
    {
        ConversationKind.Channel => CacheConstants.ChannelMessagesStoreName,
        ConversationKind.Group => CacheConstants.GroupMessagesStoreName,
        _ => CacheConstants.MessagesStoreName,
    };

    public static string Manifest(ConversationKind kind) => kind switch
    {
        ConversationKind.Channel => CacheConstants.ChannelMessagesMetaStoreName,
        ConversationKind.Group => CacheConstants.GroupMessagesMetaStoreName,
        _ => CacheConstants.MessagesMetaStoreName,
    };

    public static string Count(ConversationKind kind) => kind switch
    {
        ConversationKind.Channel => CacheConstants.ChannelMessagesCountStoreName,
        ConversationKind.Group => CacheConstants.GroupMessagesCountStoreName,
        _ => CacheConstants.MessagesCountStoreName,
    };

    public static string Photos(ConversationKind kind) => kind switch
    {
        ConversationKind.Channel => CacheConstants.ChannelPhotosStoreName,
        ConversationKind.Group => CacheConstants.GroupPhotosStoreName,
        _ => CacheConstants.PhotosStoreName,
    };

    /// <summary>Each store <paramref name="storeOf"/> picks for some kind, once, in the order of the kinds.</summary>
    public static IEnumerable<string> OfEveryKind(Func<ConversationKind, string> storeOf) => OfEveryKind(kind => [storeOf(kind)]);

    /// <inheritdoc cref="OfEveryKind(Func{ConversationKind, string})"/>
    public static IEnumerable<string> OfEveryKind(Func<ConversationKind, IEnumerable<string>> storesOf) =>
        Enum.GetValues<ConversationKind>().SelectMany(storesOf).Distinct();

    /// <summary>Starts with ChunkKeyPrefix, which is how a stale cache is dropped as a whole.</summary>
    public static string ChunkKey(DialogId conversationId, int chunkIndex) =>
        ChunkKeyPrefix(conversationId) + chunkIndex.ToString(CultureInfo.InvariantCulture);

    public static string ChunkKeyPrefix(DialogId conversationId) => $"{conversationId.Id}:";

    /// <summary>Null when the chat's messages are not kept, or are kept under another schema: a load discards those and
    /// downloads the chat in full.</summary>
    public static async Task<CachedMessagesManifest?> CurrentManifestAsync(
        ScopedAppState appState, ConversationKind kind, DialogId conversationId, CancellationToken cancellationToken)
    {
        if (appState.CacheFor(UserSettings.CacheMessages) is not { } cache)
            return null;

        var (found, entry) = await cache.TryGet(conversationId, Manifest(kind), cancellationToken).ConfigureAwait(false);
        return found && entry is CachedMessagesManifest { SchemaVersion: CachedMessagesManifest.CurrentSchemaVersion } manifest
            ? manifest
            : null;
    }

    /// <summary>How many messages of the chat are kept when all its manifest counts are there; null when any of them would
    /// have to be downloaded.</summary>
    public static async Task<int?> KeptWholeAsync(
        ScopedAppState appState, ConversationKind kind, DialogId conversationId, CancellationToken cancellationToken) =>
        appState.CacheFor(UserSettings.CacheMessages) is { } cache
        && await CurrentManifestAsync(appState, kind, conversationId, cancellationToken).ConfigureAwait(false) is { ChunkCount: > 0 } manifest
        && await FirstMissingChunkAsync(cache, kind, conversationId, manifest.ChunkCount, cancellationToken).ConfigureAwait(false) is null
            ? manifest.MessageCount
            : null;

    /// <summary>A chunk past the manifest's count is an interrupted top-up, not a gap.</summary>
    public static async Task<int?> FirstMissingChunkAsync(
        ICacheService cache, ConversationKind kind, DialogId conversationId, int chunkCount, CancellationToken cancellationToken)
    {
        var savedKeys = (await cache.GetIds(ChunkKeyPrefix(conversationId), Chunks(kind), cancellationToken).ConfigureAwait(false))
            .ToHashSet(StringComparer.Ordinal);

        for (var chunkIndex = 0; chunkIndex < chunkCount; chunkIndex++)
        {
            if (!savedKeys.Contains(ChunkKey(conversationId, chunkIndex)))
                return chunkIndex;
        }

        return null;
    }

    public static async Task SaveChunksAsync(
        ScopedAppState appState,
        ConversationDescriptor conversation,
        IReadOnlyList<MessageChunk> chunks,
        IReadOnlyCollection<int> chunkIndexes,
        CancellationToken cancellationToken)
    {
        if (chunkIndexes.Count == 0 || appState.CacheFor(UserSettings.CacheMessages) is not { } cache)
            return;

        foreach (var chunkIndex in chunkIndexes)
            await SaveAsync(cache, conversation, chunkIndex, chunks[chunkIndex].ToArray(), cancellationToken).ConfigureAwait(false);
    }

    public static async Task SaveChunkAsync(
        ScopedAppState appState,
        ConversationDescriptor conversation,
        int chunkIndex,
        DtoMessage[] messages,
        CancellationToken cancellationToken)
    {
        if (appState.CacheFor(UserSettings.CacheMessages) is { } cache)
            await SaveAsync(cache, conversation, chunkIndex, messages, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>How many chunks a later load reads, and the schema they are of: it drops those of another. Without a manifest,
    /// after a load cut short, it takes the chunks it finds as they are and downloads the rest, so every path that leaves a
    /// whole corpus in residency ends with this. Not cancellable: the chunks it counts are already saved.</summary>
    public static async Task SaveManifestAsync(ScopedAppState appState, ConversationDescriptor conversation)
    {
        if (appState.CacheFor(UserSettings.CacheMessages) is not { } cache)
            return;

        var chunks = appState.Residency.GetMessageChunks(conversation.ResidencyKey) ?? [];
        var manifest = new CachedMessagesManifest
        {
            SchemaVersion = CachedMessagesManifest.CurrentSchemaVersion,
            ChunkCount = chunks.Count,
            MessageCount = chunks.Sum(chunk => chunk.Count),
        };
        await cache.Save(conversation.Id, manifest, Manifest(conversation.Kind)).ConfigureAwait(false);
    }

    private static Task<bool> SaveAsync(
        ICacheService cache, ConversationDescriptor conversation, int chunkIndex, DtoMessage[] messages, CancellationToken cancellationToken) =>
        cache.Save(ChunkKey(conversation.Id, chunkIndex), messages, Chunks(conversation.Kind), cancellationToken);
}
