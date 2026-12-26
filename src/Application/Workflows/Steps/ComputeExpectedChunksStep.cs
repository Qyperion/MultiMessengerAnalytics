using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Constants;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Models;

using Serilog;

using WorkflowCore.Interface;
using WorkflowCore.Models;

namespace MultiMessengerAnalytics.Application.Workflows.Steps;

/// <summary>Stored once so the While-loop predicate stays stable across iterations.</summary>
public class ComputeExpectedChunksStep : StepBodyAsync, IAppStateStep
{
    public ScopedAppState AppState { get; set; } = default!;
    public ConversationDescriptor Conversation { get; set; } = default!;

    public override async Task<ExecutionResult> RunAsync(IStepExecutionContext context)
    {
        var fullChunks = DialogLoadingWorkflow.ChunksOf(Conversation.MessagesCount ?? 0);

        var cachedChunkCount = await TryGetCachedChunkCountAsync().ConfigureAwait(false);

        var expectedChunks = cachedChunkCount ?? fullChunks;
        var networkChunks = cachedChunkCount is { } cached
            ? Math.Max(0, fullChunks - cached)
            : fullChunks;

        AppState.Residency.SetExpectedChunks(Conversation.ResidencyKey, expectedChunks, networkChunks);

        if (expectedChunks == 0 && Conversation.MessagesCount is not null)
            Log.Warning("ComputeExpectedChunksStep: conversation {ConversationId} reports 0 messages; skipping message chunk loop", Conversation.Id);

        return ExecutionResult.Next();
    }

    private async Task<int?> TryGetCachedChunkCountAsync()
    {
        if (AppState.CacheFor(UserSettings.CacheMessages) is not { } cache)
            return null;

        var (found, entry) = await cache.TryGet(Conversation.Id, MessageCacheStores.Manifest(Conversation.Kind)).ConfigureAwait(false);
        if (!found)
            return null;

        if (entry is not CachedMessagesManifest { SchemaVersion: CachedMessagesManifest.CurrentSchemaVersion } manifest)
        {
            Log.Information(
                "ComputeExpectedChunksStep: conversation {ConversationId} has a schema v{CachedVersion} message cache; current is v{CurrentVersion} — discarding cached chunks and re-downloading fully",
                Conversation.Id, (entry as CachedMessagesManifest)?.SchemaVersion, CachedMessagesManifest.CurrentSchemaVersion);
        }
        else if (await MessageCacheStores.FirstMissingChunkAsync(
                     cache, Conversation.Kind, Conversation.Id, manifest.ChunkCount, CancellationToken.None).ConfigureAwait(false) is { } missing)
        {
            // A missing chunk would be fetched by its offset from today's newest message, a different stretch of history.
            Log.Warning(
                "ComputeExpectedChunksStep: conversation {ConversationId} lacks cached chunk {ChunkIndex} of {ChunkCount} — discarding cached chunks and re-downloading fully",
                Conversation.Id, missing, manifest.ChunkCount);
        }
        else
        {
            return manifest.ChunkCount;
        }

        // WorkflowStepCachingMiddleware serves chunk entries without checking the schema, so left in place they would
        // come back as cache hits and the manifest would be re-stamped as current.
        await cache.DeleteByPrefix(MessageCacheStores.ChunkKeyPrefix(Conversation.Id), MessageCacheStores.Chunks(Conversation.Kind)).ConfigureAwait(false);
        await cache.Delete(Conversation.Id, MessageCacheStores.Manifest(Conversation.Kind)).ConfigureAwait(false);
        // The posts come back with today's counters, which the date of the discarded ones would call old.
        if (Conversation.Kind == ConversationKind.Channel)
            await cache.Delete(Conversation.Id, CacheConstants.ChannelCountersMetaStoreName).ConfigureAwait(false);
        return null;
    }
}
