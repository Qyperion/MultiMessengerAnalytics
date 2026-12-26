using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.Domain.Utilities.Extensions;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Time;

/// <summary>Days, streaks and silences follow the day boundary; hour and weekday groupings keep to the clock.</summary>
public sealed class DateStatistics
{
    private readonly DayBoundary _dayBoundary;

    /// <param name="window">Days of a longer history to span instead of first-to-last message; widened to cover every
    /// message.</param>
    public DateStatistics(MessagesCache cache, DayBoundary dayBoundary, TimePeriod? window = null)
    {
        _dayBoundary = dayBoundary;
        if (cache.AllMessages.IsEmpty())
            return;

        CalculateStats(cache.AllMessages, window);
    }

    public DateTime FirstMessageDate { get; private set; }
    public DateTime LastMessageDate { get; private set; }

    public DateTime FirstMessageDay { get; private set; }

    /// <summary>A last message at 02:00 on 1 January ends 31 December.</summary>
    public DateTime LastMessageDay { get; private set; }

    public int CommunicationDuration { get; private set; }
    public int DaysWithMessages { get; private set; }
    public int DaysWithoutMessages { get; private set; }
    public double AvgMessageCountPerDay { get; private set; }

    private readonly List<DateStat> _groupedByHours = [];
    private readonly List<DateStat> _groupedByDaysAndHours = [];

    public IReadOnlyList<DateStat> GroupedByHours => _groupedByHours;

    /// <summary>Messages per <see cref="DayOfWeek"/>, Sunday first; empty without messages.</summary>
    public IReadOnlyList<int> GroupedByDays { get; private set; } = [];

    public IReadOnlyList<DateStat> GroupedByDaysAndHours => _groupedByDaysAndHours;

    public TimePeriod? MaxPeriodWithMessages { get; private set; }
    public TimePeriod? MaxPeriodWithoutMessages { get; private set; }

    public IReadOnlyList<TimePeriod> TopPeriodsWithMessages { get; private set; } = [];
    public IReadOnlyList<TimePeriod> TopPeriodsWithoutMessages { get; private set; } = [];

    public TimePeriod? CurrentStreak { get; private set; }
    public int CurrentStreakDays => CurrentStreak?.PeriodDuration ?? 0;

    private void CalculateStats(IReadOnlyCollection<Message> messages, TimePeriod? window)
    {
        FirstMessageDate = messages.Min(x => x.Date);
        LastMessageDate = messages.Max(x => x.Date);
        FirstMessageDay = _dayBoundary.DayOf(FirstMessageDate);
        LastMessageDay = _dayBoundary.DayOf(LastMessageDate);
        var spannedDays = SpannedDays(window);
        var daysWithMessages = messages
            .Select(message => _dayBoundary.DayOf(message.Date))
            .Distinct()
            .Order()
            .ToList();

        var streaks = DayRuns.Of(daysWithMessages);

        CalculateBaseStats(messages.Count, daysWithMessages.Count, spannedDays);
        CalculateMaxPeriods(daysWithMessages, streaks, spannedDays);
        if (streaks.Count > 0)
            CurrentStreak = streaks[^1];
        GroupByTime(messages);
    }

    private void CalculateBaseStats(int messagesCount, int daysWithMessages, TimePeriod spannedDays)
    {
        CommunicationDuration = spannedDays.PeriodDuration;
        DaysWithMessages = daysWithMessages;
        DaysWithoutMessages = CommunicationDuration - DaysWithMessages;
        AvgMessageCountPerDay = (double)messagesCount / CommunicationDuration;
    }

    private void CalculateMaxPeriods(List<DateTime> datesWithMessages, List<TimePeriod> streaks, TimePeriod spannedDays)
    {
        var datesWithMessagesSet = datesWithMessages.ToHashSet();

        var datesWithoutMessages = new List<DateTime>();
        for (DateTime date = spannedDays.StartOfPeriod; date <= spannedDays.EndOfPeriod; date = date.AddDays(1))
        {
            if (!datesWithMessagesSet.Contains(date))
                datesWithoutMessages.Add(date);
        }

        TopPeriodsWithoutMessages = LongestFirst(DayRuns.Of(datesWithoutMessages)).ToList();
        TopPeriodsWithMessages = LongestFirst(streaks).ToList();

        MaxPeriodWithoutMessages = TopPeriodsWithoutMessages.FirstOrDefault();
        MaxPeriodWithMessages = TopPeriodsWithMessages.FirstOrDefault();
    }

    // The window is already in days of the boundary; only the messages' moments need mapping onto their days.
    private TimePeriod SpannedDays(TimePeriod? window)
    {
        var first = FirstMessageDay;
        var last = LastMessageDay;
        if (window is null)
            return new TimePeriod(first, last);

        var windowFirst = window.StartOfPeriod.Date;
        var windowLast = window.EndOfPeriod.Date;
        return new TimePeriod(windowFirst < first ? windowFirst : first, windowLast > last ? windowLast : last);
    }

    // A stable sort, so of equally long runs the earliest comes first.
    private static IEnumerable<TimePeriod> LongestFirst(List<TimePeriod> runs) =>
        runs.OrderByDescending(run => run.PeriodDuration);

    private void GroupByTime(IReadOnlyCollection<Message> messages)
    {
        var hourCounts = new int[HourWeekdayGrid.HourBins];
        var dayCounts = new int[HourWeekdayGrid.WeekdayBins];
        var dayHourCounts = new int[HourWeekdayGrid.WeekdayBins, HourWeekdayGrid.HourBins];

        foreach (var message in messages)
        {
            int hour = message.Date.Hour;
            int day = (int)message.Date.DayOfWeek;

            hourCounts[hour]++;
            dayCounts[day]++;
            dayHourCounts[day, hour]++;
        }

        for (int hour = 0; hour < HourWeekdayGrid.HourBins; hour++)
            _groupedByHours.Add(new DateStat(hourCounts[hour], hour));

        GroupedByDays = dayCounts;

        for (DayOfWeek dayOfWeek = DayOfWeek.Sunday; dayOfWeek <= DayOfWeek.Saturday; dayOfWeek++)
        {
            for (int hour = 0; hour < HourWeekdayGrid.HourBins; hour++)
                _groupedByDaysAndHours.Add(new DateStat(dayHourCounts[(int)dayOfWeek, hour], hour));
        }
    }
}
