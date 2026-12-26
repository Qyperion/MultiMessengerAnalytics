using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Time;

namespace MultiMessengerAnalytics.Application.Models;

/// <summary>Weekdays run Monday first, hours 0–23 on the clock. The stacks add up to the whole conversation in every
/// hour and on every weekday.</summary>
public sealed record WeekdayHourActivity(IReadOnlyList<IReadOnlyList<int>> Cells, IReadOnlyList<WeekdayHourStack> Stacks)
{
    public IReadOnlyList<int> HourTotals { get; } =
        [.. Enumerable.Range(0, HourWeekdayGrid.HourBins).Select(hour => Cells.Sum(weekday => weekday[hour]))];

    public IReadOnlyList<int> WeekdayTotals { get; } = [.. Cells.Select(weekday => weekday.Sum())];

    public int BusiestCell { get; } = Cells.Max(weekday => weekday.Max());

    public bool HasMessages => BusiestCell > 0;

    /// <param name="members">Drawn in this order; whatever of <paramref name="whole"/> they leave out becomes one
    /// last stack named <paramref name="restName"/>.</param>
    public static WeekdayHourActivity Of(
        DateStatistics whole,
        IReadOnlyList<(string Name, string Color, DateStatistics Dates)> members,
        string restName,
        string restColor)
    {
        var cells = WeekdayLabel.MondayFirst
            .Select(day => (IReadOnlyList<int>)[.. Enumerable.Range(0, HourWeekdayGrid.HourBins).Select(hour => CellOf(whole, day, hour))])
            .ToList();

        var stacks = members
            .Select(member => new WeekdayHourStack(member.Name, member.Color, HourClock.MessagesOf(member.Dates), WeekdaysOf(member.Dates)))
            .ToList();

        var restByHour = Rest(HourClock.MessagesOf(whole), stacks.Select(stack => stack.ByHour));
        var restByWeekday = Rest(WeekdaysOf(whole), stacks.Select(stack => stack.ByWeekday));
        if (restByHour.Any(count => count > 0))
            stacks.Add(new WeekdayHourStack(restName, restColor, restByHour, restByWeekday));

        return new WeekdayHourActivity(cells, stacks);
    }

    // A scope without messages has no bins at all.
    private static int CellOf(DateStatistics dates, DayOfWeek day, int hour) =>
        dates.GroupedByDaysAndHours.Count == 0 ? 0 : dates.GroupedByDaysAndHours[HourWeekdayGrid.IndexOf(day, hour)].MessagesCount;

    private static int[] WeekdaysOf(DateStatistics dates) =>
        [.. WeekdayLabel.MondayFirst.Select(day => dates.GroupedByDays.Count == 0 ? 0 : dates.GroupedByDays[(int)day])];

    private static int[] Rest(IReadOnlyList<int> whole, IEnumerable<IReadOnlyList<int>> parts)
    {
        int[] rest = [.. whole];
        foreach (var part in parts)
            for (int i = 0; i < rest.Length; i++)
                rest[i] -= part[i];
        return rest;
    }
}

public sealed record WeekdayHourStack(string Name, string Color, IReadOnlyList<int> ByHour, IReadOnlyList<int> ByWeekday);
