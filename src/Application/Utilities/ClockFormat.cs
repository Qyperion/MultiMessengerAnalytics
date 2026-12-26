using System.Globalization;

namespace MultiMessengerAnalytics.Application.Utilities;

/// <summary>The whole hours of an axis, a heatmap or a range, the same in every regional format; a moment's time is
/// <see cref="DateFormat.Time(DateTime)"/>.</summary>
public static class ClockFormat
{
    public static string HourOfDay(int hour) => hour.ToString("00", CultureInfo.InvariantCulture);

    public static string Hour(int hour) => $"{HourOfDay(hour)}:00";
}
