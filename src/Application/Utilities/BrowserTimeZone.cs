namespace MultiMessengerAnalytics.Application.Utilities;

/// <summary>A sign-in starts in the browser's zone, so a host elsewhere does not shift every day and hour.</summary>
public static class BrowserTimeZone
{
    public static TimeZoneInfo Resolve(string? ianaId)
    {
        if (string.IsNullOrWhiteSpace(ianaId))
            return TimeZoneInfo.Local;

        // Windows lists its own ids, and the Settings picker offers exactly those: an IANA id would leave it blank.
        var systemId = OperatingSystem.IsWindows() && TimeZoneInfo.TryConvertIanaIdToWindowsId(ianaId, out var windowsId)
            ? windowsId
            : ianaId;

        return TimeZoneInfo.TryFindSystemTimeZoneById(systemId, out var zone) ? Listed(zone) : TimeZoneInfo.Local;
    }

    // Linux finds a retired alias such as Europe/Kiev without listing it; the listed zone of the same rules stands in.
    private static TimeZoneInfo Listed(TimeZoneInfo zone)
    {
        var listed = TimeZoneInfo.GetSystemTimeZones();
        return listed.FirstOrDefault(candidate => candidate.Id == zone.Id) ?? listed.FirstOrDefault(zone.HasSameRules) ?? zone;
    }
}
