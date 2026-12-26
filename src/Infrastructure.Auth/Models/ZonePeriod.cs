namespace MultiMessengerAnalytics.Infrastructure.Auth.Models;

/// <summary>Both days belong to the period, each read on the calendar of the period's own zone.</summary>
public sealed record ZonePeriod(DateOnly FirstDay, DateOnly LastDay, TimeZoneInfo Zone)
{
    public bool EndsBeforeItStarts => LastDay < FirstDay;

    public bool Overlaps(ZonePeriod other) => FirstDay <= other.LastDay && other.FirstDay <= LastDay;
}
