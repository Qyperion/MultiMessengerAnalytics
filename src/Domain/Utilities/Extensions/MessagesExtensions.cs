using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Domain.Utilities.Extensions;

public static class MessagesExtensions
{
    extension<TSource>(IEnumerable<TSource> source)
    {
        public bool IsEmpty() => !source.Any();
    }

    extension(Message message)
    {
        public int ReactionsCount =>
            message.Reactions is { Count: > 0 } reactions ? reactions.Sum(reaction => reaction.Count) : 0;
    }

    extension(IEnumerable<Message> messages)
    {
        public IEnumerable<Message> WithText()
        {
            return messages.Where(message => message.IsTextMessage);
        }
    }
}
