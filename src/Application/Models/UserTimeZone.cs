namespace MultiMessengerAnalytics.Application.Models;

public record UserTimeZone(string DisplayName, string TimeZoneId)
{
    public static IReadOnlyList<UserTimeZone> All { get; } = TimeZoneInfo.GetSystemTimeZones()
        .Select(zone => new UserTimeZone(zone.DisplayName, zone.Id))
        .ToList();
}
