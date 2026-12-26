namespace MultiMessengerAnalytics.Domain.DataAnalysis.Core;

/// <summary>Day D runs from D at <see cref="StartHour"/> to D + 1 at the same hour. Only counts of days follow it —
/// hours, weekdays, weeks, months and years keep to the clock.</summary>
public readonly record struct DayBoundary
{
    public DayBoundary(int startHour)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(startHour);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(startHour, 23);

        StartHour = startHour;
    }

    public int StartHour { get; }

    public static DayBoundary Midnight { get; } = new(0);

    public static DayBoundary Default { get; } = new(StatisticsConstants.Days.DefaultStartHour);

    /// <summary>A moment in the first hours of <see cref="DateTime.MinValue"/> — an unset date — has no previous day,
    /// so it keeps its own.</summary>
    public DateTime DayOf(DateTime moment) =>
        moment.Ticks < StartHour * TimeSpan.TicksPerHour ? moment.Date : moment.AddHours(-StartHour).Date;

    public DateTime StartOf(DateTime day) => day.Date.AddHours(StartHour);

    /// <summary>Zero at <see cref="StartHour"/>, just under a day right before the next start.</summary>
    public TimeSpan SinceStart(TimeSpan timeOfDay)
    {
        long ticks = (timeOfDay.Ticks - StartHour * TimeSpan.TicksPerHour) % TimeSpan.TicksPerDay;
        return TimeSpan.FromTicks(ticks < 0 ? ticks + TimeSpan.TicksPerDay : ticks);
    }

    public TimeSpan ClockTimeAt(TimeSpan sinceStart) =>
        TimeSpan.FromTicks((StartHour * TimeSpan.TicksPerHour + sinceStart.Ticks) % TimeSpan.TicksPerDay);

    /// <summary>The mean of the times since the day start, as a clock time: past a 04:00 start 23:00 and 01:00 average to
    /// 00:00, while 03:00 and 05:00, the end of one day and the start of the next, average to 16:00. Zero without
    /// moments.</summary>
    public TimeSpan MeanTimeOfDay(IEnumerable<DateTime> moments)
    {
        var sum = TimeSpan.Zero;
        int count = 0;
        foreach (var moment in moments)
        {
            sum += SinceStart(moment.TimeOfDay);
            count++;
        }

        return count == 0 ? TimeSpan.Zero : ClockTimeAt(sum / count);
    }
}
