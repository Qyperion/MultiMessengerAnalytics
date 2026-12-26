using System.Globalization;

namespace MultiMessengerAnalytics.UnitTests.TestSupport;

internal static class TestTimeZones
{
    public static TimeZoneInfo Kyiv => System(windowsId: "FLE Standard Time", ianaId: "Europe/Kyiv");

    /// <summary>Two zones of one set of rules, known by different names.</summary>
    public static (TimeZoneInfo Zone, TimeZoneInfo Twin) Twins =>
        (System(windowsId: "FLE Standard Time", ianaId: "Europe/Helsinki"), System(windowsId: "GTB Standard Time", ianaId: "Europe/Mariehamn"));

    public static TimeZoneInfo System(string windowsId, string ianaId)
        => TimeZoneInfo.FindSystemTimeZoneById(OperatingSystem.IsWindows() ? windowsId : ianaId);

    /// <summary>A system zone, so its id alone resolves back to it, unlike <see cref="Fixed"/>.</summary>
    public static TimeZoneInfo WholeHours(int hoursEastOfUtc)
        => TimeZoneInfo.FindSystemTimeZoneById(string.Create(CultureInfo.InvariantCulture, $"Etc/GMT{-hoursEastOfUtc:+0;-0}"));

    public static TimeZoneInfo Fixed(TimeSpan offset, string? id = null)
    {
        id ??= $"Test UTC{(offset < TimeSpan.Zero ? '-' : '+')}{offset.ToString(@"hh\:mm", CultureInfo.InvariantCulture)}";
        return TimeZoneInfo.CreateCustomTimeZone(id, offset, id, id);
    }
}
