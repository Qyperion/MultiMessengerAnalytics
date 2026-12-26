using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Constants;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Models;

using WorkflowCore.Interface;
using WorkflowCore.Models;

namespace MultiMessengerAnalytics.Application.Workflows.Steps;

/// <summary>Older posts keep their snapshot by design. Reactions are out of scope: <c>messages.getMessagesViews</c>
/// does not return them, so they refresh only for posts the delta re-downloads.</summary>
public class RefreshPostCountersStep(TimeProvider? clock = null) : ProviderStep
{
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;

    public ConversationDescriptor Conversation { get; set; } = default!;

    protected override async Task<ExecutionResult> RunAsync(IDataProvider provider, IStepExecutionContext context)
    {
        if (Conversation.Kind != ConversationKind.Channel || !AppState.Services.Tells(ProviderData.PostCounters))
            return ExecutionResult.Next();

        var chunks = AppState.Residency.GetMessageChunks(Conversation.ResidencyKey);
        if (chunks is null)
            return ExecutionResult.Next();

        var selected = SelectWindowedPosts(chunks);
        var modifiedChunks = new HashSet<int>();
        bool refreshedAll = selected.Count > 0;

        foreach (var batch in selected.Chunk(ProviderLimits.MessageCountersBatchSize))
        {
            var ids = batch.Select(entry => entry.Message.MessageId).ToList();

            // The lowest-value enrichment holds up no load: a flood on one batch hits the rest too, so a failed batch is
            // not asked again and ends the refresh on stale counters.
            var counters = await WorkflowRetryHelper.OptionalAsync(
                token => provider.GetMessageCounters(Conversation.InputPeer, ids, token),
                $"{nameof(RefreshPostCountersStep)}:{Conversation.Id}",
                "keeping stale counters",
                context.CancellationToken,
                maxAttempts: 1).ConfigureAwait(false);
            if (counters is null)
            {
                refreshedAll = false;
                break;
            }

            ApplyCounters(batch, counters, modifiedChunks);
        }

        await MessageCacheStores.SaveChunksAsync(AppState, Conversation, chunks, modifiedChunks, context.CancellationToken).ConfigureAwait(false);

        await StampRefreshedAtAsync(refreshedAll).ConfigureAwait(false);
        return ExecutionResult.Next();
    }

    private List<(int ChunkIndex, DtoMessage Message)> SelectWindowedPosts(IReadOnlyList<MessageChunk> chunks)
    {
        var cutoffUtc = _clock.GetUtcNow().UtcDateTime.AddDays(-AppState.StatisticsSettings.EffectiveCounterRefreshWindowDays);
        var windowed = new List<(int ChunkIndex, DtoMessage Message)>();
        for (var chunkIndex = 0; chunkIndex < chunks.Count; chunkIndex++)
            foreach (var message in chunks[chunkIndex])
                if (message.Views is not null && message.Date >= cutoffUtc)
                    windowed.Add((chunkIndex, message));

        return windowed
            .OrderByDescending(entry => entry.Message.Date)
            .Take(AppState.StatisticsSettings.EffectiveCounterRefreshMaxPosts)
            .ToList();
    }

    private static void ApplyCounters(
        IReadOnlyList<(int ChunkIndex, DtoMessage Message)> batch,
        IReadOnlyList<DtoMessageCounters> counters,
        HashSet<int> modifiedChunks)
    {
        var byId = counters.ToDictionary(counter => counter.MessageId);
        foreach (var (chunkIndex, message) in batch)
        {
            if (!byId.TryGetValue(message.MessageId, out var counter))
                continue;

            // The server omits some counters; a null it left out must not clobber a real one.
            var changed = false;
            if (counter.Views is not null && counter.Views != message.Views)
            {
                message.Views = counter.Views;
                changed = true;
            }

            if (counter.ForwardsCount is not null && counter.ForwardsCount != message.ForwardsCount)
            {
                message.ForwardsCount = counter.ForwardsCount;
                changed = true;
            }

            if (counter.CommentsCount is not null && counter.CommentsCount != message.CommentsCount)
            {
                message.CommentsCount = counter.CommentsCount;
                changed = true;
            }

            if (changed)
                modifiedChunks.Add(chunkIndex);
        }
    }

    private async Task StampRefreshedAtAsync(bool refreshedAll)
    {
        if (AppState.CacheFor(UserSettings.CacheMessages) is not { } cache)
            return;

        // A refresh cut short, or with no post recent enough to ask for, leaves older counters, so the date it would claim
        // is not theirs. The first load has just downloaded them all: without a date from it the page would claim the
        // moment of every later visit.
        if (!refreshedAll && (await cache.TryGet(Conversation.Id, CacheConstants.ChannelCountersMetaStoreName).ConfigureAwait(false)).Found)
            return;

        var manifest = new ChannelCountersManifest { RefreshedAtUtc = _clock.GetUtcNow().UtcDateTime };
        await cache.Save(Conversation.Id, manifest, CacheConstants.ChannelCountersMetaStoreName).ConfigureAwait(false);
    }
}
