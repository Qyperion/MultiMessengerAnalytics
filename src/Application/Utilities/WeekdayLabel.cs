namespace MultiMessengerAnalytics.Application.Utilities;

/// <summary>Only the display is Monday first; the data stays indexed by DayOfWeek, Sunday = 0.</summary>
public static class WeekdayLabel
{
    public static IReadOnlyList<DayOfWeek> MondayFirst { get; } =
    [
        DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday,
        DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday,
    ];

    /// <summary>ApexCharts draws the first series at the bottom, so Sunday goes first to put Monday on top.</summary>
    public static IReadOnlyList<DayOfWeek> HeatmapRows { get; } = [.. Enumerable.Reverse(MondayFirst)];

    public static int Position(DayOfWeek day) => ((int)day + 6) % 7;

    public static string Short(DayOfWeek day) => CalendarNames.ShortDaysSundayFirst[(int)day];

    public static string Full(DayOfWeek day) => CalendarNames.DaysSundayFirst[(int)day];
}
