using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Constants;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Services;

namespace MultiMessengerAnalytics.Application.Services;

/// <summary>What the app keeps of a conversation beyond a circuit — its Global summary or the mark that a run found it
/// empty — goes with the conversation when newly read data no longer holds it. A kept conversation with other content
/// needs nothing here: its summary or mark reads as stale by the conversation's content stamp.</summary>
public static class RemovedConversations
{
    /// <param name="sessionCache">Scoped to the session the conversations belong to.</param>
    public static async Task ForgetAsync(ICacheService sessionCache, ConversationChanges changes)
    {
        ArgumentNullException.ThrowIfNull(sessionCache);
        ArgumentNullException.ThrowIfNull(changes);

        // Global statistics cover no channels.
        foreach (var conversation in changes.Removed.Where(conversation => conversation.Kind != ConversationKind.Channel))
        {
            var kind = conversation.Kind.ToDialogKind();
            await sessionCache.Delete(conversation.Id, CacheConstants.SummaryStoreOf(kind)).ConfigureAwait(false);
            await sessionCache.Delete(CacheConstants.EmptyChatKey(kind, conversation.Id), CacheConstants.EmptyChatsStoreName).ConfigureAwait(false);
        }
    }
}
