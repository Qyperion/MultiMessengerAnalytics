using System.Globalization;

namespace MultiMessengerAnalytics.Infrastructure.Auth.Models;

/// <summary><c>2019-09-01..2021-06-30=GMT Standard Time;2023-07-10..2023-07-24=Central Standard Time</c>.</summary>
public static class ZonePeriodsClaim
{
    private const char PeriodSeparator = ';';
    private const char ZoneSeparator = '=';
    private const string DaySeparator = "..";
    private const string DayFormat = "yyyy-MM-dd";

    /// <returns><see langword="null"/> without periods: the claim is then left out.</returns>
    public static string? ValueOf(IEnumerable<ZonePeriod> periods)
    {
        var written = periods
            .OrderBy(period => period.FirstDay)
            .Select(period => $"{Day(period.FirstDay)}{DaySeparator}{Day(period.LastDay)}{ZoneSeparator}{TimeZoneClaim.ValueOf(period.Zone)}")
            .ToList();
        return written.Count == 0 ? null : string.Join(PeriodSeparator, written);
    }

    /// <summary>Leaves out what a timeline cannot hold: an entry that does not read, a zone this host does not know, a
    /// period that ends before it starts or shares a day with one already taken.</summary>
    public static IReadOnlyList<ZonePeriod> Parse(string? value)
    {
        var periods = new List<ZonePeriod>();
        foreach (var entry in (value ?? string.Empty).Split(PeriodSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (ParseOne(entry) is { EndsBeforeItStarts: false } period && !periods.Exists(period.Overlaps))
                periods.Add(period);
        }

        return periods;
    }

    private static ZonePeriod? ParseOne(string entry)
    {
        var zoneAt = entry.IndexOf(ZoneSeparator, StringComparison.Ordinal);
        if (zoneAt < 0)
            return null;

        var days = entry[..zoneAt].Split(DaySeparator);
        return days.Length == 2
               && TryDay(days[0], out var firstDay)
               && TryDay(days[1], out var lastDay)
               && TimeZoneInfo.TryFindSystemTimeZoneById(entry[(zoneAt + 1)..], out var zone)
            ? new ZonePeriod(firstDay, lastDay, zone)
            : null;
    }

    private static string Day(DateOnly day) => day.ToString(DayFormat, CultureInfo.InvariantCulture);

    private static bool TryDay(string text, out DateOnly day) =>
        DateOnly.TryParseExact(text, DayFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out day);
}
