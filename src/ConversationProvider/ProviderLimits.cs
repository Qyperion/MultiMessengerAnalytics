namespace MultiMessengerAnalytics.ConversationProvider;

/// <summary>The sizes every provider serves by, whatever its source. The paging ones are Telegram's, the first
/// provider's, and loading counts on them: a message page shorter than <see cref="MessagePageSize"/> is the last one, and
/// a page's offset is its index times that size.</summary>
public static class ProviderLimits
{
    // Telegram's messages.getHistory returns at most this many messages per call. What an import keeps its messages by
    // is a size of its own.
    public const int MessagePageSize = 100;

    // Telegram documents neither: by its answers, messages.getHistory goes through about this many times in a window (now
    // and then twice as many), and the FLOOD_WAIT after that lasts to the window's end.
    public const int MessagePagesPerWindow = 30;
    public static readonly TimeSpan MessagePagesWindow = TimeSpan.FromSeconds(30);

    // Telegram's messages.getMessagesViews accepts at most this many ids per call.
    public const int MessageCountersBatchSize = 100;

    // Telegram documents no limit; it refuses messages.getMessagesViews for the rest of a minute past about this many ids.
    public const int MessageCountersPerMinute = 400;

    // Telegram's users.getUsers names no limit; a group's authors outside its member list stay far below this.
    public const int MessageAuthorsBatchSize = 100;

    // The app analyzes groups up to this size by design; an import passes over a larger one.
    public const int MaxGroupMembers = 100;
}
