namespace MultiMessengerAnalytics.Application.Utilities;

public static class HourRange
{
    public static string Of(int hour) => Between(hour, hour + 1);

    public static string Between(int start, int endExclusive) => $"{ClockFormat.Hour(start % 24)} – {ClockFormat.Hour(endExclusive % 24)}";
}
