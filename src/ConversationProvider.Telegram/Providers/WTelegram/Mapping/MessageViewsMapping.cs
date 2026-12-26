using MultiMessengerAnalytics.ConversationProvider.Models.Base;

using TL;

namespace MultiMessengerAnalytics.ConversationProvider.Telegram.Providers.WTelegram.Mapping;

/// <summary>Views align with the requested ids by position; a null counter leaves the cached value untouched.</summary>
public static class MessageViewsMapping
{
    public static IReadOnlyList<DtoMessageCounters> Map(IReadOnlyList<string> requestedIds, MessageViews[] views)
    {
        if (requestedIds is null || views is null)
            return [];

        var count = Math.Min(requestedIds.Count, views.Length);
        var result = new List<DtoMessageCounters>(count);
        for (var index = 0; index < count; index++)
        {
            var view = views[index];
            result.Add(new DtoMessageCounters(
                MessageId: requestedIds[index],
                Views: view.flags.HasFlag(MessageViews.Flags.has_views) ? view.views : null,
                ForwardsCount: view.flags.HasFlag(MessageViews.Flags.has_forwards) ? view.forwards : null,
                CommentsCount: view.flags.HasFlag(MessageViews.Flags.has_replies)
                    && view.replies is { } replies
                    && replies.flags.HasFlag(MessageReplies.Flags.comments)
                    ? replies.replies
                    : null));
        }

        return result;
    }
}
