namespace MultiMessengerAnalytics.Domain.DataAnalysis.Global;

public sealed record ChatSummaryDailyCount
{
    public DateTime Date { get; init; }
    public int MessagesCount { get; init; }

    internal static List<ChatSummaryDailyCount> ListOf(IReadOnlyDictionary<DateTime, int> messagesByDay) =>
        messagesByDay
            .OrderBy(entry => entry.Key)
            .Select(entry => new ChatSummaryDailyCount { Date = entry.Key, MessagesCount = entry.Value })
            .ToList();
}
