using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models.Wrapped;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;

using System.Globalization;

namespace MultiMessengerAnalytics.Application.Components.Visual.WrappedSlides;

public class YearCalendarComponent : ComponentBase
{
    private const int Cell = 14;
    private const int Pitch = Cell + 3;
    private const int DaysInWeek = 7;
    private const int MonthLabelGap = 26;
    private const int LevelCount = 4;

    [Parameter, EditorRequired] public int Year { get; set; }

    /// <summary>Days with messages, by statistics day.</summary>
    [Parameter, EditorRequired] public IReadOnlyList<WrappedDay> Days { get; set; } = default!;

    [Parameter] public DateTime? Peak { get; set; }
    [Parameter] public TimePeriod? Streak { get; set; }
    [Parameter] public IReadOnlyCollection<DateTime>? OutlinedDays { get; set; }

    [Parameter] public string Color { get; set; } = WrappedColors.Owner;

    [Parameter] public string OutlineColor { get; set; } = WrappedColors.Peak;

    public readonly record struct CalendarCell(int Column, int Row);

    protected sealed record DayCell(string X, string Y, string OutlineX, string OutlineY, string? Class, string? Title, bool IsOutlined);

    protected sealed record MonthLabel(string X, string Label);

    protected static string CellSize => WrappedCss.Number(Cell);
    protected static string OutlineSize => WrappedCss.Number(Cell + 3);
    protected static string MonthLabelY => WrappedCss.Number(DaysInWeek * Pitch + MonthLabelGap);

    protected IReadOnlyList<DayCell> Cells { get; private set; } = [];
    protected IReadOnlyList<MonthLabel> Months { get; private set; } = [];

    protected string ViewBox => string.Create(CultureInfo.InvariantCulture,
        $"0 0 {ColumnCount(Year) * Pitch - 3} {DaysInWeek * Pitch + MonthLabelGap + 6}");

    protected string CalendarStyle => $"--wr-calendar: {Color}; --wr-calendar-outline: {OutlineColor};";

    protected string AriaLabel => $"Days with messages in {Year.ToString(CultureInfo.InvariantCulture)}";

    protected override void OnParametersSet()
    {
        var messagesByDay = Days.ToDictionary(day => day.Day.Date, day => day.Messages);
        var thresholds = LevelThresholds(messagesByDay.Values);
        var outlined = OutlinedDays?.Select(day => day.Date).ToHashSet() ?? [];
        var first = new DateTime(Year, 1, 1);

        Cells = Enumerable.Range(0, DateTime.IsLeapYear(Year) ? 366 : 365)
            .Select(offset =>
            {
                var day = first.AddDays(offset);
                var (column, row) = CellOf(day);
                int messages = messagesByDay.GetValueOrDefault(day);
                bool isOutlined = outlined.Contains(day) || (Streak is { } streak && day >= streak.StartOfPeriod.Date && day <= streak.EndOfPeriod.Date);
                return new DayCell(
                    WrappedCss.Number(column * Pitch),
                    WrappedCss.Number(row * Pitch),
                    WrappedCss.Number(column * Pitch - 1.5),
                    WrappedCss.Number(row * Pitch - 1.5),
                    messages == 0 ? null : day == Peak?.Date ? "is-peak" : string.Create(CultureInfo.InvariantCulture, $"is-level-{Level(messages, thresholds)}"),
                    messages == 0 ? null : $"{PeriodLabel.DayAndMonth(day)}: {NumberFormat.Quantity(messages, "message")}",
                    isOutlined);
            })
            .ToList();

        Months = Enumerable.Range(1, 12)
            .Select(month => new DateTime(Year, month, 1))
            .Select(start => new MonthLabel(
                WrappedCss.Number(CellOf(start).Column * Pitch),
                CalendarNames.ShortMonth(start.Month)))
            .ToList();
    }

    public static CalendarCell CellOf(DateTime day)
    {
        int index = WeekdayLabel.Position(new DateTime(day.Year, 1, 1).DayOfWeek) + day.DayOfYear - 1;
        return new CalendarCell(index / DaysInWeek, index % DaysInWeek);
    }

    public static int ColumnCount(int year) =>
        CellOf(new DateTime(year, 12, 31)).Column + 1;

    /// <summary>Quartiles of the year's own active days, so the shades spread whatever its scale.</summary>
    public static IReadOnlyList<int> LevelThresholds(IEnumerable<int> dayMessages)
    {
        var sorted = dayMessages.Where(messages => messages > 0).Order().ToList();
        if (sorted.Count == 0)
            return [];

        return Enumerable.Range(1, LevelCount - 1)
            .Select(quarter => sorted[(int)Math.Ceiling(sorted.Count * quarter / (double)LevelCount) - 1])
            .ToList();
    }

    /// <summary>1 for the quietest quarter, up to 4 for the busiest.</summary>
    public static int Level(int messages, IReadOnlyList<int> thresholds)
    {
        int below = thresholds.TakeWhile(threshold => messages > threshold).Count();
        return below + 1;
    }
}
