namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;

/// <summary><see cref="CountsByWeekday"/> is indexed by <see cref="DayOfWeek"/>, Sunday first.</summary>
public sealed record WeekdayYearActivity
{
    public int Year { get; init; }
    public required IReadOnlyList<int> CountsByWeekday { get; init; }
    public int TotalForYear { get; init; }
}
