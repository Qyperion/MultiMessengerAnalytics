using BlazorECharts.Options;
using BlazorECharts.Values;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.Models;

using System.Globalization;

namespace MultiMessengerAnalytics.Application.Components.Charts;

public class CalendarHeatmapComponent : ComponentBase
{
    private static readonly string[] ShortMonths = [.. CalendarNames.ShortMonths];

    private static readonly string[] ShortDays = [.. CalendarNames.ShortDaysSundayFirst];

    private const int CellSizePx = 14;
    private const int YearBlockStride = 170;
    private const int CalendarBelowTitlePx = 25;
    private const int TitleLeftPx = 8;
    private const int CalendarLeftPx = 60;
    private const int CalendarRightPx = 30;
    private const int TopMargin = 20;
    private const int BottomMargin = 70;

    private const int ScaleBottomPx = 15;

    private static readonly string[] ScaleColors =
        [Lighten(UserColorsPalette.Primary, 0.85), Lighten(UserColorsPalette.Primary, 0.45), UserColorsPalette.Primary];

    private static string Lighten(string color, double ratio) =>
        HexColor.Parse(color).TowardWhite(ratio, MidpointRounding.ToZero).ToString();

    [Parameter, EditorRequired] public IReadOnlyCollection<Message> Messages { get; set; } = default!;
    [Parameter, EditorRequired] public DayBoundary DayBoundary { get; set; }

    protected ChartOptions? Options { get; private set; }
    protected string? ChartHeight { get; private set; }

    private readonly ReferenceCached<
        (IReadOnlyCollection<Message> Messages, DayBoundary DayBoundary), (ChartOptions? Options, string? Height)> _built = new();

    protected override void OnParametersSet() => (Options, ChartHeight) = _built.Get((Messages, DayBoundary), _ => Build());

    private (ChartOptions? Options, string? Height) Build()
    {
        var countsByDay = CountByDay();
        if (countsByDay.Count == 0)
            return default;

        var years = countsByDay.Keys.Select(day => day.Year).Distinct().Order().ToList();
        var calendars = new List<CalendarOption>();
        var titles = new List<TitleOption>();
        var series = new List<SeriesOption>();

        for (int i = 0; i < years.Count; i++)
        {
            int titleTop = TopMargin + i * YearBlockStride;

            // The cells fill the width, so a year cut at today would be drawn in cells of its own size.
            var rangeStart = new DateOnly(years[i], 1, 1);
            var rangeEnd = new DateOnly(years[i], 12, 31);

            titles.Add(YearTitle(years[i], titleTop));
            calendars.Add(YearCalendar(rangeStart, rangeEnd, titleTop));
            series.Add(YearSeries(i, rangeStart, rangeEnd, countsByDay));
        }

        var options = new ChartOptions
        {
            Tooltip = new TooltipOption { Trigger = "item", Formatter = ChartCallbacks.CalendarDay },
            VisualMap = HeatVisualMap(countsByDay.Values.Max()),
            Calendar = calendars.ToArray(),
            Title = titles.ToArray(),
            Series = series.ToArray(),
        };
        return (options, CssPx.Of(TopMargin + years.Count * YearBlockStride + BottomMargin));
    }

    private Dictionary<DateOnly, int> CountByDay() => Messages
        .Where(message => message.IsAuthored)
        .GroupBy(message => DateOnly.FromDateTime(DayBoundary.DayOf(message.Date)))
        .ToDictionary(group => group.Key, group => group.Count());

    private static TitleOption YearTitle(int year, int top) => new()
    {
        Text = year.ToString(CultureInfo.InvariantCulture),
        Left = TitleLeftPx,
        Top = top,
        TextStyle = new TitleTextStyleOption { FontSize = 14, FontWeight = 600 },
    };

    private static CalendarOption YearCalendar(DateOnly start, DateOnly end, int titleTop) => new()
    {
        Top = titleTop + CalendarBelowTitlePx,
        Left = CalendarLeftPx,
        Right = CalendarRightPx,
        CellSize = new NumberOrAuto?[] { "auto", CellSizePx },
        Range = new OptionDataValue?[] { start, end },
        ItemStyle = new StaticItemStyleOption { BorderWidth = 0.5, BorderColor = ChartNeutrals.Background },
        SplitLine = new CalendarOptionSplitLine { Show = true, LineStyle = new LineStyleOption { Color = ChartNeutrals.CalendarDivider, Width = 1 } },
        YearLabel = new CalendarOptionYearLabel { Show = false },
        MonthLabel = new CalendarOptionMonthLabel { NameMap = ShortMonths, Color = ChartNeutrals.CalendarMonthLabel },
        DayLabel = new CalendarOptionDayLabel { FirstDay = 1, NameMap = ShortDays, Color = ChartNeutrals.CalendarDayLabel },
    };

    private static HeatmapSeriesOption YearSeries(int calendarIndex, DateOnly start, DateOnly end, Dictionary<DateOnly, int> countsByDay) => new()
    {
        CoordinateSystem = "calendar",
        CalendarIndex = calendarIndex,
        Data = BuildYearData(start, end, countsByDay),
    };

    private static ContinuousVisualMapOption HeatVisualMap(int maxCount) => new()
    {
        Min = 1,
        Max = maxCount,
        Calculable = true,
        Orient = "horizontal",
        Left = "center",
        Bottom = ScaleBottomPx,
        InRange = new VisualMapChannelsOption { Color = ScaleColors },
        Text = ["more", "fewer"],
    };

    /// <summary>Silent days are omitted so they render as empty cells, not the scale's lowest tint.</summary>
    private static HeatmapSeriesOptionDataItem?[] BuildYearData(DateOnly start, DateOnly end, Dictionary<DateOnly, int> countsByDay)
    {
        var data = new List<HeatmapSeriesOptionDataItem?>();
        for (var day = start; day <= end; day = day.AddDays(1))
        {
            if (countsByDay.TryGetValue(day, out var count) && count > 0)
                data.Add(new OptionDataValue?[] { day, count });
        }
        return [.. data];
    }
}
