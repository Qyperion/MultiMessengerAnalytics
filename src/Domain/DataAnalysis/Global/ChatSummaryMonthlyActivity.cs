namespace MultiMessengerAnalytics.Domain.DataAnalysis.Global;

public sealed record ChatSummaryMonthlyActivity
{
    public int Year { get; init; }
    public int Month { get; init; }
    public DateTime MonthStart => new(Year, Month, 1);
    public int MessagesCount { get; init; }

    /// <summary>Non-forwarded text messages, as <see cref="ChatSummaryTotals.CharsCount"/>.</summary>
    public long CharsCount { get; init; }

    internal static List<ChatSummaryMonthlyActivity> ListOf(
        IReadOnlyDictionary<(int Year, int Month), int> messagesByMonth,
        IReadOnlyDictionary<(int Year, int Month), long> charsByMonth) =>
        messagesByMonth
            .OrderBy(entry => entry.Key.Year).ThenBy(entry => entry.Key.Month)
            .Select(entry => new ChatSummaryMonthlyActivity
            {
                Year = entry.Key.Year,
                Month = entry.Key.Month,
                MessagesCount = entry.Value,
                CharsCount = charsByMonth.GetValueOrDefault(entry.Key),
            })
            .ToList();
}
