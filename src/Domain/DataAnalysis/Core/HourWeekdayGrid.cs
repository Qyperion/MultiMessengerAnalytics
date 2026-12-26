namespace MultiMessengerAnalytics.Domain.DataAnalysis.Core;

/// <summary>Global summaries persist this layout, so the cell order must never change.</summary>
public static class HourWeekdayGrid
{
    public const int HourBins = 24;
    public const int WeekdayBins = 7;
    public const int Cells = WeekdayBins * HourBins;

    public static int IndexOf(DayOfWeek weekday, int hour) => (int)weekday * HourBins + hour;
}
