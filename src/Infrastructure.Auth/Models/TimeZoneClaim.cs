namespace MultiMessengerAnalytics.Infrastructure.Auth.Models;

public static class TimeZoneClaim
{
    public static string ValueOf(TimeZoneInfo zone) => zone.Id;

    /// <returns><see langword="null"/> without a value; the host's zone for a value this host cannot resolve.</returns>
    public static TimeZoneInfo? Parse(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        return TimeZoneInfo.TryFindSystemTimeZoneById(value, out var zone) ? zone : TimeZoneInfo.Local;
    }
}
