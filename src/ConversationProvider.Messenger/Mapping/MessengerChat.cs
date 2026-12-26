using MultiMessengerAnalytics.ConversationProvider.MetaExport.Mapping;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;

namespace MultiMessengerAnalytics.ConversationProvider.Messenger.Mapping;

/// <param name="SenderName">As the chat names its author.</param>
internal readonly record struct ChatMessage<TPayload>(string SenderName, long TimestampMs, TPayload Payload);

internal static class MessengerChat
{
    /// <param name="oldestFirst">The messages kept.</param>
    /// <param name="map">A message with the id of its author and its own id, or the trace of a message its author took
    /// back.</param>
    public static MetaChat Assemble<TPayload>(
        MetaChatRoles roles, MetaChatPeople people, IReadOnlyList<ChatMessage<TPayload>> oldestFirst, Func<ChatMessage<TPayload>, string, string, DtoMessage> map)
    {
        var messages = new MetaChatMessages(oldestFirst.Count);
        foreach (var message in oldestFirst)
        {
            var fromId = people.IdOf(message.SenderName);
            var mapped = map(message, fromId, messages.NextIdAt(message.TimestampMs));
            if (mapped.ServiceEvent is null)
                messages.Add(mapped);
            else
                messages.AddEvent(mapped);
        }

        return MetaChat.Of(roles, people, messages);
    }

    /// <summary>The name a file has in the archive: Meta names it anew, so only its extension is the sender's.</summary>
    public static string FileNameOf(string uri) => uri[(uri.LastIndexOf('/') + 1)..];
}
