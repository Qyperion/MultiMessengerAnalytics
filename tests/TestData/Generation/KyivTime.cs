namespace MultiMessengerAnalytics.TestData.Generation;

/// <summary>The wall clock of the world's people. Worked out from the rule Ukraine keeps rather than read from the
/// machine's time zones, so a world comes out the same on every machine: summer time from 01:00 UTC on the last Sunday
/// of March to 01:00 UTC on the last Sunday of October.</summary>
public static class KyivTime
{
    public const string ZoneId = "Europe/Kyiv";

    private static readonly TimeSpan Standard = TimeSpan.FromHours(2);
    private static readonly TimeSpan Summer = TimeSpan.FromHours(3);

    /// <summary>A time the clock skips reads as the hour after it; one it shows twice, as the earlier of the two.</summary>
    public static DateTime ToUtc(DateTime local)
    {
        var inSummer = DateTime.SpecifyKind(local - Summer, DateTimeKind.Utc);
        return IsSummer(inSummer) ? inSummer : DateTime.SpecifyKind(local - Standard, DateTimeKind.Utc);
    }

    public static DateTime ToLocal(DateTime utc) =>
        DateTime.SpecifyKind(utc + (IsSummer(utc) ? Summer : Standard), DateTimeKind.Unspecified);

    public static bool IsSummer(DateTime utc) => utc >= ShiftOf(utc.Year, ClockShift.Forward) && utc < ShiftOf(utc.Year, ClockShift.Back);

    public static DateOnly ShiftDay(int year, ClockShift shift) => DateOnly.FromDateTime(ShiftOf(year, shift));

    private static DateTime ShiftOf(int year, ClockShift shift)
    {
        var month = (int)shift;
        var lastDay = new DateTime(year, month, DateTime.DaysInMonth(year, month), 1, 0, 0, DateTimeKind.Utc);
        return lastDay.AddDays(-(int)lastDay.DayOfWeek);
    }
}

/// <summary>A day the clock moves, by the month it falls in.</summary>
public enum ClockShift
{
    Forward = 3,
    Back = 10,
}
