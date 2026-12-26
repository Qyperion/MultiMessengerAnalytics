using System.Globalization;

namespace MultiMessengerAnalytics.Application.Utilities;

/// <summary>The culture is read on every call, never cached: each circuit has its user's own.</summary>
public static class DateFormat
{
    private static CultureInfo Culture => CultureInfo.CurrentCulture;

    public static string Day(DateTime date) => date.ToString("d", Culture);

    public static string? Day(DateTime? date) => date is { } day ? Day(day) : null;

    public static string Day(DateOnly date) => date.ToString("d", Culture);

    public static string? Day(DateOnly? date) => date is { } day ? Day(day) : null;

    public static string DayAndTime(DateTime moment) => moment.ToString("g", Culture);

    public static string? DayAndTime(DateTime? moment) => moment is { } value ? DayAndTime(value) : null;

    public static string Time(DateTime moment) => moment.ToString("t", Culture);

    public static string Time(TimeSpan timeOfDay) => Time(DateTime.MinValue + timeOfDay);
}
