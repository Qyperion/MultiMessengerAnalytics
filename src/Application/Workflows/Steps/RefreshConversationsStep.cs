using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Constants;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Services;

using WorkflowCore.Interface;
using WorkflowCore.Models;

namespace MultiMessengerAnalytics.Application.Workflows.Steps;

/// <summary>The only path to new chats once <see cref="MyConversationsStep"/>'s result is cached. A scouted count stays
/// cached only while its chat's top message is unchanged.</summary>
public class RefreshConversationsStep(TimeProvider? clock = null) : ProviderStep
{
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;

    protected override async Task<ExecutionResult> RunAsync(IDataProvider provider, IStepExecutionContext context)
    {
        // Optional: WorkflowCore retries a throwing step forever, leaving every list page locked on "refreshing".
        if (await WorkflowRetryHelper.OptionalAsync(
                token => provider.GetUserConversations(token),
                nameof(RefreshConversationsStep),
                "keeping the current list",
                context.CancellationToken).ConfigureAwait(false) is not { } fetched)
            return ExecutionResult.Next();

        var lists = FetchedConversations.Of(fetched);
        var (dialogs, chats, channels) = lists;
        var fetchedAtUtc = _clock.GetUtcNow().UtcDateTime;

        if (AppState.Services.CacheService is { } cache)
        {
            if (AppState.Caches(UserSettings.CacheConversationsList))
                await cache.Save(CacheConstants.ConversationsListEntryId, lists.ToCacheRecord(fetchedAtUtc), CacheConstants.ConversationsListStoreName, context.CancellationToken).ConfigureAwait(false);

            await DropOutdatedCountsAsync(cache, AppState.Dialogs, dialogs, dialog => dialog.Id?.Id, MessageCacheStores.Count(ConversationKind.Private), context.CancellationToken).ConfigureAwait(false);
            await DropOutdatedCountsAsync(cache, AppState.Chats, chats, chat => chat.Id, MessageCacheStores.Count(ConversationKind.Group), context.CancellationToken).ConfigureAwait(false);
            await DropOutdatedCountsAsync(cache, AppState.Channels, channels, channel => channel.Id, MessageCacheStores.Count(ConversationKind.Channel), context.CancellationToken).ConfigureAwait(false);
        }

        lock (AppState.Lock)
        {
            // The queue holds the retired DTOs; QueueDialogScoutingStep refills it from the new array.
            AppState.DialogScoutingQueue.Clear();
            AppState.Dialogs = dialogs;
            AppState.Chats = chats;
            AppState.Channels = channels;
            AppState.ConversationsFetchedAtUtc = fetchedAtUtc;
            AppState.IsConversationListLoaded = true;
        }

        return ExecutionResult.Next();
    }

    /// <summary>Groups list only a top-message date; with nothing to compare, a chat counts as changed.</summary>
    internal static bool HasTopMessageChanged(IConversationSource before, IConversationSource after)
    {
        var canCompareIds = !string.IsNullOrEmpty(before.LastMessageId) && !string.IsNullOrEmpty(after.LastMessageId);
        var canCompareDates = before.LastMessageDate.HasValue && after.LastMessageDate.HasValue;
        if (!canCompareIds && !canCompareDates)
            return true;

        return (canCompareIds && before.LastMessageId != after.LastMessageId)
            || (canCompareDates && before.LastMessageDate != after.LastMessageDate);
    }

    private static async Task DropOutdatedCountsAsync<TConversation>(
        ICacheService cache,
        IEnumerable<TConversation> previous,
        IEnumerable<TConversation> current,
        Func<TConversation, string?> idOf,
        string countStoreName,
        CancellationToken cancellationToken)
        where TConversation : IConversationSource
    {
        var previousById = new Dictionary<string, TConversation>(StringComparer.Ordinal);
        foreach (var conversation in previous)
        {
            if (idOf(conversation) is { Length: > 0 } id)
                previousById[id] = conversation;
        }

        foreach (var conversation in current)
        {
            if (idOf(conversation) is not { Length: > 0 } id)
                continue;

            if (!previousById.TryGetValue(id, out var before) || HasTopMessageChanged(before, conversation))
                await cache.Delete(id, countStoreName, cancellationToken).ConfigureAwait(false);
        }
    }
}
