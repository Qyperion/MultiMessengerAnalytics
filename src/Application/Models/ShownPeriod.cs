using MultiMessengerAnalytics.Domain.DataAnalysis.Core;

namespace MultiMessengerAnalytics.Application.Models;

/// <param name="Today">The statistics day running now, in the zone the message dates are shown in; the day the data ends
/// where the history does not go on.</param>
/// <param name="HistoryGoesOn">False for an imported export, which gets no newer messages.</param>
public sealed record ShownPeriod(AnalysisPeriod Period, DateOnly Today, bool HistoryGoesOn = true)
{
    public static ShownPeriod AllTimeAsOf(DateOnly today, bool historyGoesOn = true) => new(AnalysisPeriod.AllTime, today, historyGoesOn);

    public bool IsAllTime => Period is AllTimePeriod;

    public bool ReachesToday => Period.Bounds(Today) is not { } bounds || DateOnly.FromDateTime(bounds.To) > Today;

    /// <summary>Today is not over, so a run that stopped yesterday is not broken yet.</summary>
    public bool StillRuns(DateTime lastDay) => ReachesToday && DateOnly.FromDateTime(lastDay) >= Today.AddDays(-1);

    public CoveredDays CoveredDays(DateTime firstCoveredDay)
    {
        var today = Today.ToDateTime(TimeOnly.MinValue);
        return Period.Bounds(Today) is { } bounds && bounds.To <= today
            ? new CoveredDays(firstCoveredDay, bounds.To, LastDay: bounds.To.AddDays(-1))
            : new CoveredDays(firstCoveredDay, today, HistoryGoesOn ? null : today);
    }

    /// <summary>Whether a step of a time axis — a week, a month, a quarter, a year — holds a day of the period. The
    /// period's last day runs past midnight up to the day boundary, so its messages can open a step without a single day
    /// of it: such a step is no step of the period, and no axis draws it.</summary>
    /// <param name="stepStart">Of a step the period's own messages fall in, so it does not end before the period.</param>
    public bool HoldsADayOf(DateTime stepStart) => Period.Bounds(Today) is not { } bounds || stepStart < bounds.To;

    public bool HoldsADayOf(int year) =>
        Period.Bounds(Today) is not { } bounds || bounds.Overlaps(new DateTime(year, 1, 1), new DateTime(year + 1, 1, 1));

    public IReadOnlyList<TStep> StepsOf<TStep>(IReadOnlyList<TStep> axis, Func<TStep, DateTime> startOf) =>
        IsAllTime ? axis : [.. axis.Where(step => HoldsADayOf(startOf(step)))];

    public string InPeriod => $"in {Period.InSentence}";

    public string InPeriodOr(string allTimeWording) => IsAllTime ? allTimeWording : InPeriod;
}
