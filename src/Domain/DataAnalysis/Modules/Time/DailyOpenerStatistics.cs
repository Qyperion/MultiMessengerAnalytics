using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.Domain.Utilities.Extensions;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Time;

/// <summary>
/// Only people's messages count: a service line neither opens nor closes a day, nor makes one. Average times are
/// <see cref="DayBoundary.MeanTimeOfDay"/>; the hour distributions keep to the clock.
/// </summary>
public sealed class DailyOpenerStatistics
{
    public int TotalDays { get; }
    public IReadOnlyList<DailyOpenerResult> UsersResults { get; } = [];

    public IReadOnlyList<int> FirstMessageHourDistribution { get; } = new int[HourWeekdayGrid.HourBins];

    public IReadOnlyList<int> LastMessageHourDistribution { get; } = new int[HourWeekdayGrid.HourBins];

    public DailyOpenerStatistics(
        IReadOnlyList<Message> orderedMessages,
        IReadOnlyCollection<User> users,
        DayBoundary dayBoundary)
    {
        ArgumentNullException.ThrowIfNull(orderedMessages);
        ArgumentNullException.ThrowIfNull(users);

        if (orderedMessages.IsEmpty())
            return;

        var byDay = orderedMessages
            .Where(m => m.IsAuthored)
            .GroupBy(m => dayBoundary.DayOf(m.Date))
            .Select(g => (First: g.First(), Last: g.Last()))
            .ToList();

        TotalDays = byDay.Count;

        var openers = byDay.ToLookup(day => day.First.FromId, day => day.First.Date, StringComparer.Ordinal);
        var closers = byDay.ToLookup(day => day.Last.FromId, day => day.Last.Date, StringComparer.Ordinal);

        var firstHours = new int[HourWeekdayGrid.HourBins];
        var lastHours = new int[HourWeekdayGrid.HourBins];

        foreach (var (first, last) in byDay)
        {
            firstHours[first.Date.Hour]++;
            lastHours[last.Date.Hour]++;
        }

        FirstMessageHourDistribution = firstHours;
        LastMessageHourDistribution = lastHours;

        UsersResults = users
            .Select(user =>
            {
                var opened = openers[user.Id];
                var closed = closers[user.Id];
                int daysOpened = opened.Count();
                int daysClosed = closed.Count();
                return new DailyOpenerResult
                {
                    UserId = user.Id,
                    Username = user.FullName,
                    DaysOpened = daysOpened,
                    DaysClosed = daysClosed,
                    OpenerPercentage = PercentageShares.Of(daysOpened, TotalDays),
                    CloserPercentage = PercentageShares.Of(daysClosed, TotalDays),
                    AverageFirstMessageTime = dayBoundary.MeanTimeOfDay(opened),
                    AverageLastMessageTime = dayBoundary.MeanTimeOfDay(closed),
                };
            })
            .OrderByDescending(r => r.DaysOpened)
            .ThenByDescending(r => r.DaysClosed)
            .ToList();
    }
}
