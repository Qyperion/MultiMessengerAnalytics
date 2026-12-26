using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Membership;

namespace MultiMessengerAnalytics.Application.Models.Global;

/// <param name="DrawnTo">Where the bar ends on the axis: the end of the last day, or later for a span too short to see.</param>
public sealed record ChatLifeline(
    string Name, DateTime FirstDay, DateTime LastDay, int Messages, RecencyClass Recency, DateTime DrawnTo);

/// <summary>A bar per chat from the day of its first message to the day of its last, the oldest chat on top.</summary>
/// <param name="ChatCount">Every chat with messages, the ones left out of <paramref name="Lines"/> included.</param>
public sealed record ChatLifelines(IReadOnlyList<ChatLifeline> Lines, int ChatCount)
{
    /// <summary>A row per chat: past this many the card would run over several screens.</summary>
    public const int BusiestShown = 30;

    public static ChatLifelines Empty { get; } = new([], 0);

    public bool LeavesChatsOut => Lines.Count < ChatCount;

    /// <param name="chats">Busiest first.</param>
    /// <param name="mostLines">Null for every chat; chats that start on the same day keep the order they came in.</param>
    public static ChatLifelines Of(IReadOnlyList<ChatLifespanPoint> chats, DayBoundary dayBoundary, int? mostLines)
    {
        var shown = chats
            .Take(mostLines ?? chats.Count)
            .Select(chat => (Chat: chat, FirstDay: dayBoundary.DayOf(chat.FirstMessageDate), LastDay: dayBoundary.DayOf(chat.LastMessageDate)))
            .OrderBy(chat => chat.FirstDay)
            .ToList();
        if (shown.Count == 0)
            return Empty;

        var narrowestSpan = MemberLifelines.NarrowestSpan(shown[0].FirstDay, shown.Max(chat => chat.LastDay));
        return new ChatLifelines(
        [
            .. shown.Select(chat => new ChatLifeline(
                chat.Chat.Name, chat.FirstDay, chat.LastDay, chat.Chat.MessagesCount, chat.Chat.Recency,
                MemberLifelines.DrawnEnd(chat.FirstDay, chat.LastDay, narrowestSpan))),
        ],
            chats.Count);
    }
}
