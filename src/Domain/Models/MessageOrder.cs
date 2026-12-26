using System.Globalization;

namespace MultiMessengerAnalytics.Domain.Models;

/// <summary>The order messages were sent in. Messages of one second share a date, and a provider's ids grow with time,
/// so the id keeps their order: as a number, an id that is not one after those that are, and then as text. Providers page
/// history newest first, so a date alone leaves a command behind the bot's answer of the same second. An id may be below
/// zero: a Telegram group's messages from before it became a supergroup.</summary>
public static class MessageOrder
{
    public static IComparer<Message> Sent { get; } = Comparer<Message>.Create(CompareSent);

    extension(IEnumerable<Message> messages)
    {
        public IOrderedEnumerable<Message> InSentOrder() => messages.Order(Sent);
    }

    private static int CompareSent(Message? x, Message? y)
    {
        if (ReferenceEquals(x, y))
            return 0;
        if (x is null)
            return -1;
        if (y is null)
            return 1;

        int byDate = x.Date.CompareTo(y.Date);
        if (byDate != 0)
            return byDate;

        int byNumber = NumericId(x).CompareTo(NumericId(y));
        return byNumber != 0 ? byNumber : string.CompareOrdinal(x.MessageId, y.MessageId);
    }

    private static long NumericId(Message message) =>
        long.TryParse(message.MessageId, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var id) ? id : long.MaxValue;
}
