namespace MultiMessengerAnalytics.Application.Utilities;

/// <summary>
/// The two largest of d / h / m / s ("3m 50s", "1h"); lower units are cut off, not rounded, so a duration never reads
/// longer than it was.
/// </summary>
public static class DurationFormat
{
    private const long SecondsPerMinute = 60;
    private const long SecondsPerHour = 3_600;
    private const long SecondsPerDay = 86_400;

    public static string FromSeconds(long totalSeconds)
    {
        if (totalSeconds < 0)
            return "−" + FromSeconds(-totalSeconds);

        return totalSeconds switch
        {
            < SecondsPerMinute => $"{totalSeconds}s",
            < SecondsPerHour => TwoUnits(totalSeconds / SecondsPerMinute, "m", totalSeconds % SecondsPerMinute, "s"),
            < SecondsPerDay => TwoUnits(totalSeconds / SecondsPerHour, "h", totalSeconds % SecondsPerHour / SecondsPerMinute, "m"),
            _ => TwoUnits(totalSeconds / SecondsPerDay, "d", totalSeconds % SecondsPerDay / SecondsPerHour, "h"),
        };
    }

    public static string FromSeconds(double totalSeconds) => FromSeconds((long)Math.Round(totalSeconds, MidpointRounding.ToEven));

    public static string FromMinutes(double totalMinutes) => FromSeconds(totalMinutes * SecondsPerMinute);

    private static string TwoUnits(long major, string majorUnit, long minor, string minorUnit) =>
        minor == 0 ? $"{NumberFormat.Integer(major)}{majorUnit}" : $"{NumberFormat.Integer(major)}{majorUnit} {minor}{minorUnit}";
}
