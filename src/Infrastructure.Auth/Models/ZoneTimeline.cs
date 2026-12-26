namespace MultiMessengerAnalytics.Infrastructure.Auth.Models;

/// <summary>The zone each moment is shown in: a period's zone on its days, the default zone on every other day. Without
/// periods it is the default zone alone.</summary>
public sealed class ZoneTimeline
{
    private readonly Stretch[] _stretches;

    /// <exception cref="ArgumentException">A period ends before it starts, or two periods share a day.</exception>
    public ZoneTimeline(TimeZoneInfo defaultZone, IEnumerable<ZonePeriod>? periods = null)
    {
        Default = defaultZone;
        Periods = [.. (periods ?? []).OrderBy(period => period.FirstDay)];

        if (Periods.FirstOrDefault(period => period.EndsBeforeItStarts) is { } backwards)
            throw new ArgumentException($"The period {backwards.FirstDay:O}..{backwards.LastDay:O} ends before it starts.", nameof(periods));

        for (var index = 1; index < Periods.Count; index++)
        {
            if (Periods[index].Overlaps(Periods[index - 1]))
                throw new ArgumentException($"Two periods share {Periods[index].FirstDay:O}.", nameof(periods));
        }

        _stretches = [.. Periods.Select((period, index) => StretchOf(period, Periods.ElementAtOrDefault(index + 1)))];
        Key = ZonePeriodsClaim.ValueOf(Periods) is { } periodsKey
            ? $"{TimeZoneClaim.ValueOf(Default)}{KeySeparator}{periodsKey}"
            : TimeZoneClaim.ValueOf(Default);
    }

    private const char KeySeparator = ';';

    public static ZoneTimeline Utc { get; } = new(TimeZoneInfo.Utc);

    /// <returns><see langword="null"/> without a default zone.</returns>
    public static ZoneTimeline? FromClaims(string? defaultZone, string? periods) =>
        TimeZoneClaim.Parse(defaultZone) is { } zone ? new ZoneTimeline(zone, ZonePeriodsClaim.Parse(periods)) : null;

    public TimeZoneInfo Default { get; }

    /// <summary>By their first day.</summary>
    public IReadOnlyList<ZonePeriod> Periods { get; }

    /// <summary>Names the whole timeline, so two with the same key show every moment alike. The default zone's id alone
    /// without periods.</summary>
    public string Key { get; }

    public TimeZoneInfo ZoneAt(DateTime utc)
    {
        foreach (var stretch in _stretches)
        {
            if (utc < stretch.StartUtc)
                break;

            if (utc < stretch.EndUtc)
                return stretch.Zone;
        }

        return Default;
    }

    // A period runs from the start of its first day to the end of its last, both in its own zone. One that the next
    // follows on the very next day hands over at the next one's start instead: their zones' midnights differ by hours,
    // which would otherwise fall to both periods or to the default zone.
    private static Stretch StretchOf(ZonePeriod period, ZonePeriod? next)
    {
        var start = StartOfDayUtc(period.FirstDay, period.Zone);
        var end = period.LastDay == DateOnly.MaxValue ? DateTime.MaxValue : StartOfDayUtc(period.LastDay.AddDays(1), period.Zone);
        if (next is null)
            return new Stretch(start, end, period.Zone);

        var nextStart = StartOfDayUtc(next.FirstDay, next.Zone);
        var followsOnTheNextDay = period.LastDay != DateOnly.MaxValue && next.FirstDay == period.LastDay.AddDays(1);
        return new Stretch(start, followsOnTheNextDay || nextStart < end ? nextStart : end, period.Zone);
    }

    private static DateTime StartOfDayUtc(DateOnly day, TimeZoneInfo zone)
    {
        var midnight = day.ToDateTime(TimeOnly.MinValue);
        var ticks = Math.Clamp(midnight.Ticks - zone.GetUtcOffset(midnight).Ticks, DateTime.MinValue.Ticks, DateTime.MaxValue.Ticks);
        return new DateTime(ticks, DateTimeKind.Utc);
    }

    private readonly record struct Stretch(DateTime StartUtc, DateTime EndUtc, TimeZoneInfo Zone);
}
