using static MultiMessengerAnalytics.Domain.DataAnalysis.StatisticsConstants.PeriodChanges;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Global;

/// <param name="BeganInPrevious">The chat's first day where it falls inside the window before, which then holds only a
/// part of its days.</param>
public sealed record ChatChange(string DialogId, int Before, int Now, DateTime? BeganInPrevious = null)
{
    public int Delta => Now - Before;

    /// <summary>Null when the window before had no messages, or held only a part of its days: against a few weeks a
    /// steady year reads as a growth of hundreds of percent.</summary>
    public double? ChangePercentage => PeriodChanges.ChangePercentage(Before, Now, BeganInPrevious);
}

/// <summary>
/// The scope's last days against as many days right before them, chat by chat from the messages per statistics day; the
/// window closes on the scope's last active day, never the clock. Unlike the signals, a burst counts as a change here.
/// Computed on display, never stored.
/// </summary>
public sealed class PeriodChanges
{
    private const double ShortestWindowBucketDays = 3;
    private const double LongerWindowBucketDays = 7;

    public int Days { get; }
    public DateTime WindowStart { get; }
    public DateTime WindowEnd { get; }
    public DateTime PreviousStart { get; }
    public DateTime PreviousEnd { get; }

    public int MessagesNow { get; }
    public int MessagesBefore { get; }
    public int ActiveChatsNow { get; }
    public int ActiveChatsBefore { get; }

    /// <summary>The scope's first day where it falls inside the window before, which then holds only a part of its
    /// days.</summary>
    public DateTime? PreviousCoveredFrom { get; }

    /// <summary>Null as <see cref="ChatChange.ChangePercentage"/> is.</summary>
    public double? MessagesChangePercentage => ChangePercentage(MessagesBefore, MessagesNow, PreviousCoveredFrom);

    internal static double? ChangePercentage(int before, int now, DateTime? previousCoveredFrom) =>
        before > 0 && previousCoveredFrom is null ? 100.0 * (now - before) / before : null;

    /// <summary>Chats whose first message falls in the window, the busiest first.</summary>
    public IReadOnlyList<ChatChange> NewChats { get; }

    /// <summary>Never a new chat, which has its own list.</summary>
    public IReadOnlyList<ChatChange> Risers { get; }

    public IReadOnlyList<ChatChange> Fallers { get; }

    public IReadOnlyList<ChatChange> JoinedTop { get; }

    public IReadOnlyList<ChatChange> LeftTop { get; }

    public static bool WentSilent(ChatChange change) => change.Now == 0 && change.Before >= SilentFloor;

    /// <param name="unranked">Chats counted in the totals but named in no list, such as bots.</param>
    public PeriodChanges(IEnumerable<ChatSummary> chats, IReadOnlySet<string> unranked, DateTime lastActiveDay, int days)
    {
        ArgumentNullException.ThrowIfNull(chats);
        ArgumentNullException.ThrowIfNull(unranked);
        ArgumentOutOfRangeException.ThrowIfLessThan(days, 1);

        Days = days;
        WindowEnd = lastActiveDay.Date;
        WindowStart = WindowEnd.AddDays(1 - days);
        PreviousEnd = WindowStart.AddDays(-1);
        PreviousStart = WindowStart.AddDays(-days);

        var summaries = chats.ToList();
        var changes = summaries
            .Select(chat => new ChatChange(
                chat.DialogId,
                chat.All.MessagesBetween(PreviousStart, PreviousEnd),
                chat.All.MessagesBetween(WindowStart, WindowEnd),
                chat.All.MessagesPerDay is [var first, ..] ? InsidePrevious(first.Date) : null))
            .ToList();

        var firstDays = summaries.Select(chat => chat.All.MessagesPerDay).Where(days => days.Count > 0).Select(days => days[0].Date).ToList();
        PreviousCoveredFrom = firstDays.Count > 0 ? InsidePrevious(firstDays.Min()) : null;

        MessagesNow = changes.Sum(change => change.Now);
        MessagesBefore = changes.Sum(change => change.Before);
        ActiveChatsNow = changes.Count(change => change.Now > 0);
        ActiveChatsBefore = changes.Count(change => change.Before > 0);

        var newChatIds = summaries
            .Where(chat => chat.All.MessagesPerDay is [var first, ..] && first.Date >= WindowStart && first.Date <= WindowEnd)
            .Select(chat => chat.DialogId)
            .ToHashSet(StringComparer.Ordinal);
        var ranked = changes.Where(change => !unranked.Contains(change.DialogId)).ToList();

        NewChats = Ordered(ranked.Where(change => newChatIds.Contains(change.DialogId)), change => -change.Now);
        var movers = ranked.Where(change => Math.Max(change.Before, change.Now) >= MoverFloor).ToList();
        Risers = Ordered(movers.Where(change => change.Delta > 0 && !newChatIds.Contains(change.DialogId)), change => -change.Delta, TopMoversCount);
        Fallers = Ordered(movers.Where(change => change.Delta < 0), change => change.Delta, TopMoversCount);

        var topNow = Top(ranked, change => change.Now);
        var topBefore = Top(ranked, change => change.Before);
        JoinedTop = Ordered(ranked.Where(change => topNow.Contains(change.DialogId) && !topBefore.Contains(change.DialogId)), change => -change.Now);
        LeftTop = Ordered(ranked.Where(change => topBefore.Contains(change.DialogId) && !topNow.Contains(change.DialogId)), change => -change.Before);
    }

    // A history that began on the window's first day covers all of it.
    private DateTime? InsidePrevious(DateTime firstDay) => firstDay > PreviousStart && firstDay <= PreviousEnd ? firstDay : null;

    /// <summary>How many parts a chat's trend splits each window into: about three days each in the shortest window, about
    /// a week in the longer ones.</summary>
    public int TrendBucketsPerWindow =>
        Math.Max(1, (int)Math.Round(Days / (Days <= WindowDays[0] ? ShortestWindowBucketDays : LongerWindowBucketDays)));

    /// <summary>
    /// The chat's messages per day in each part of the window before, then of the window. A window's parts share its days
    /// out evenly and a part is an average, so a part a day shorter than the rest never reads as a dip.
    /// </summary>
    public IReadOnlyList<double> TrendOf(ChatSummary chat)
    {
        ArgumentNullException.ThrowIfNull(chat);

        int buckets = TrendBucketsPerWindow;
        var messages = new int[2 * buckets];
        foreach (var day in chat.All.MessagesPerDay)
        {
            if (day.Date < PreviousStart || day.Date > WindowEnd)
                continue;

            int offset = (int)(day.Date - PreviousStart).TotalDays;
            messages[offset / Days * buckets + offset % Days * buckets / Days] += day.MessagesCount;
        }

        return [.. messages.Select((count, index) => (double)count / DaysInBucket(index % buckets, buckets))];
    }

    private int DaysInBucket(int bucket, int buckets) => FirstDayOf(bucket + 1, buckets) - FirstDayOf(bucket, buckets);

    private int FirstDayOf(int bucket, int buckets) => (bucket * Days + buckets - 1) / buckets;

    private static HashSet<string> Top(IEnumerable<ChatChange> changes, Func<ChatChange, int> messages) =>
    [
        .. changes
            .Where(change => messages(change) > 0)
            .OrderByDescending(messages)
            .ThenBy(change => change.DialogId, StringComparer.Ordinal)
            .Take(TopChatsCount)
            .Select(change => change.DialogId),
    ];

    private static List<ChatChange> Ordered(IEnumerable<ChatChange> changes, Func<ChatChange, int> order, int count = int.MaxValue) =>
    [
        .. changes
            .OrderBy(order)
            .ThenBy(change => change.DialogId, StringComparer.Ordinal)
            .Take(count),
    ];
}
