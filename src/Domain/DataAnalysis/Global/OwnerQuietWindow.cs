using MultiMessengerAnalytics.Domain.Utilities.Extensions;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Global;

/// <summary>
/// The owner's nightly silence across every chat of the scope: for two neighbouring statistical days that both hold
/// the owner's messages, from the last message of the first to the first message of the second. Silence is not sleep:
/// travel, time zones and other messengers look the same. A night starting on Friday or Saturday is a weekend one.
/// </summary>
public sealed class OwnerQuietWindow
{
    public const int MinutesPerDay = 24 * 60;

    public QuietWindowFigures? AllTime { get; }
    public QuietWindowFigures? Weekdays { get; }
    public QuietWindowFigures? Weekends { get; }

    /// <summary>The weekend windows' median midpoint minus the weekdays'; positive is later.</summary>
    public double? WeekendShiftMinutes { get; }

    /// <summary>By the year of the night's first day, ascending.</summary>
    public IReadOnlyList<QuietWindowYear> ByYear { get; } = [];

    public OwnerQuietWindow(IEnumerable<ChatSummary> summaries)
    {
        ArgumentNullException.ThrowIfNull(summaries);

        var days = new Dictionary<DateTime, (int First, int Last)>();
        foreach (var day in summaries.SelectMany(summary => summary.OwnerDays))
        {
            days[day.Day] = days.TryGetValue(day.Day, out var known)
                ? (Math.Min(known.First, day.FirstMinute), Math.Max(known.Last, day.LastMinute))
                : (day.FirstMinute, day.LastMinute);
        }

        var nights = days
            .Where(day => days.ContainsKey(day.Key.AddDays(1)))
            .Select(day => new QuietNight(day.Key, day.Value.Last, days[day.Key.AddDays(1)].First))
            .ToList();
        if (QuietWindowFigures.Of(nights) is not { } allTime)
            return;

        AllTime = allTime;
        Weekdays = QuietWindowFigures.Of([.. nights.Where(night => !night.IsWeekend)]);
        Weekends = QuietWindowFigures.Of([.. nights.Where(night => night.IsWeekend)]);
        if (Weekdays is { } weekdays && Weekends is { } weekends)
            WeekendShiftMinutes = weekends.MidpointMinute - weekdays.MidpointMinute;

        ByYear =
        [
            .. nights
                .GroupBy(night => night.Day.Year)
                .OrderBy(year => year.Key)
                .Select(year => QuietWindowFigures.Of([.. year]) is { } figures ? new QuietWindowYear(year.Key, figures) : null)
                .OfType<QuietWindowYear>(),
        ];
    }
}

internal sealed record QuietNight(DateTime Day, int QuietFromMinute, int WritesAgainMinute)
{
    public bool IsWeekend => Day.DayOfWeek is DayOfWeek.Friday or DayOfWeek.Saturday;

    public int DurationMinutes => OwnerQuietWindow.MinutesPerDay - QuietFromMinute + WritesAgainMinute;

    public double MidpointMinute => QuietFromMinute + DurationMinutes / 2.0;
}

/// <param name="QuietFromMinute">Median, in minutes from the first day's boundary.</param>
/// <param name="WritesAgainMinute">Median, in minutes from the second day's boundary.</param>
/// <param name="MidpointMinute">Median, in minutes from the first day's boundary; past a day it runs into the next.</param>
public sealed record QuietWindowFigures(
    int NightsCount, double QuietFromMinute, double WritesAgainMinute, double DurationMinutes, double MidpointMinute)
{
    internal static QuietWindowFigures? Of(IReadOnlyList<QuietNight> nights) => nights.Count == 0
        ? null
        : new QuietWindowFigures(
            nights.Count,
            nights.Median(night => (double)night.QuietFromMinute),
            nights.Median(night => (double)night.WritesAgainMinute),
            nights.Median(night => (double)night.DurationMinutes),
            nights.Median(night => night.MidpointMinute));
}

public sealed record QuietWindowYear(int Year, QuietWindowFigures Figures);
