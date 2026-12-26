using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

namespace MultiMessengerAnalytics.ConversationProvider.FileImport.Corpus;

/// <summary>What a chat's row of the list tells of the chat's rows, counted anew whenever the corpus writes them.</summary>
/// <param name="Messages">Every row, service messages included.</param>
/// <param name="MembersCount">Of a group; null to keep the row's own.</param>
internal sealed record ExportRowCounts(
    int? Messages, int ServiceMessages, int MemberEvents, string? LastMessageId, DateTime? LastMessageDate, string? ContentStamp,
    int? MembersCount = null)
{
    /// <summary>The row's own count and last message, with the kinds of its rows and its stamp.</summary>
    public static ExportRowCounts Of(IConversationSource source, string contentStamp, int serviceMessages, int memberEvents) =>
        new(source.MessagesCount, serviceMessages, memberEvents, source.LastMessageId, source.LastMessageDate, contentStamp);
}

internal static class ExportRows
{
    extension<TSource>(TSource source) where TSource : class, IConversationSource
    {
        public TSource WithCounts(ExportRowCounts counts)
        {
            IConversationSource counted = source switch
            {
                DtoDialog dialog => dialog with
                {
                    MessagesCount = counts.Messages,
                    ServiceMessagesCount = counts.ServiceMessages,
                    MemberEventsCount = counts.MemberEvents,
                    LastMessageId = counts.LastMessageId,
                    LastMessageDate = counts.LastMessageDate,
                    ContentStamp = counts.ContentStamp,
                },
                DtoChat chat => chat with
                {
                    MessagesCount = counts.Messages,
                    ServiceMessagesCount = counts.ServiceMessages,
                    MemberEventsCount = counts.MemberEvents,
                    LastMessageId = counts.LastMessageId,
                    LastMessageDate = counts.LastMessageDate,
                    ContentStamp = counts.ContentStamp,
                    MembersCount = counts.MembersCount ?? chat.MembersCount,
                },
                DtoChannel channel => channel with
                {
                    MessagesCount = counts.Messages,
                    ServiceMessagesCount = counts.ServiceMessages,
                    MemberEventsCount = counts.MemberEvents,
                    LastMessageId = counts.LastMessageId,
                    LastMessageDate = counts.LastMessageDate,
                    ContentStamp = counts.ContentStamp,
                },
                _ => throw new InvalidOperationException($"A chat of the list cannot be a {source.GetType().Name}."),
            };

            return (TSource)counted;
        }
    }
}
