using System.Globalization;

namespace MultiMessengerAnalytics.Application.Utilities;

/// <summary>English names whatever the regional format.</summary>
public static class CalendarNames
{
    private static DateTimeFormatInfo Names => CultureInfo.InvariantCulture.DateTimeFormat;

    public static IReadOnlyList<string> ShortMonths { get; } = [.. Enumerable.Range(1, 12).Select(Names.GetAbbreviatedMonthName)];

    public static IReadOnlyList<string> Months { get; } = [.. Enumerable.Range(1, 12).Select(Names.GetMonthName)];

    public static IReadOnlyList<string> ShortDaysSundayFirst { get; } = [.. Names.AbbreviatedDayNames];

    public static IReadOnlyList<string> DaysSundayFirst { get; } = [.. Names.DayNames];

    /// <param name="month">Numbered from 1.</param>
    public static string ShortMonth(int month) => ShortMonths[month - 1];

    /// <param name="month">Numbered from 1.</param>
    public static string Month(int month) => Months[month - 1];
}
