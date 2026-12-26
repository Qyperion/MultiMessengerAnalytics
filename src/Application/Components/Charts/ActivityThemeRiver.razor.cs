using BlazorECharts.Options;
using BlazorECharts.Values;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;

namespace MultiMessengerAnalytics.Application.Components.Charts;

/// <summary>Not a centered themeRiver: the bands stack up from a shared zero line.</summary>
public class ActivityThemeRiverComponent : ComponentBase
{
    private const int ManyMonthsThreshold = 24;

    public const int ChartHeightPx = 400;

    protected static readonly string ChartHeight = CssPx.Of(ChartHeightPx);

    /// <summary>Room for the axis labels and the legend, which scrolls so it never wraps under the slider.</summary>
    private const int GridBottomPx = 65;

    private const int GridBottomWithSliderPx = 95;
    private const int SliderBottomPx = 36;
    private const int SliderHeightPx = 16;

    private const int LoneMonthDotSizePx = 9;

    // Under the shortest month, so the axis of a few months never steps by days, each named by its month again.
    private static readonly double ShortestMonthMs = TimeSpan.FromDays(28).TotalMilliseconds;

    /// <summary>Stacked and listed in the given order, so a fold of the rest given last stays last however busy it is.</summary>
    [Parameter, EditorRequired] public IReadOnlyList<ThemeRiverSeries> Series { get; set; } = [];

    /// <summary>Hangs the second of two bands below the zero line (layout only: axis and tooltip show absolute counts).</summary>
    [Parameter] public bool Mirrored { get; set; }

    [Parameter, EditorRequired] public IReadOnlyDictionary<string, string> UserNames { get; set; } = default!;
    [Parameter, EditorRequired] public IReadOnlyDictionary<string, string> UserColors { get; set; } = default!;

    protected ChartOptions? Options { get; private set; }

    private readonly ReferenceCached<(IReadOnlyList<ThemeRiverSeries> Series, IReadOnlyDictionary<string, string> Colors), ChartOptions?> _options = new();

    // Callers pass a new data or color map reference only on a real change, so an unrelated re-render issues no
    // new setOption.
    protected override void OnParametersSet() => Options = _options.Get((Series, UserColors), _ => Build());

    private ChartOptions? Build()
    {
        if (Series.Count == 0)
            return null;

        var allMonths = Series.SelectMany(band => band.MonthlyCounts.Keys).ToList();
        var months = MonthsBetween(allMonths.Min(), allMonths.Max());
        string? stack = Mirrored ? null : "total";

        var colors = new List<ZRColor?>();
        var legendNames = new List<LegendDataItem?>();
        var series = new List<SeriesOption>();

        for (int bandIndex = 0; bandIndex < Series.Count; bandIndex++)
        {
            var band = Series[bandIndex];
            colors.Add(ColorOf(band.EntityId));
            legendNames.Add(NameOf(band.EntityId));
            series.Add(BandSeries(band, months, Mirrored && bandIndex == 1 ? -1 : 1, stack));
        }

        bool manyMonths = months.Count > ManyMonthsThreshold;

        return new ChartOptions
        {
            UseUTC = true,
            Color = colors.ToArray(),
            Tooltip = new TooltipOption { Trigger = "axis", Formatter = ChartCallbacks.MonthStream },
            Legend = new ScrollableLegendOption { Data = [.. legendNames], Bottom = 0 },
            Grid = GridFor(manyMonths),
            XAxis = new XAxisTimeOption
            {
                MinInterval = ShortestMonthMs,
                AxisLabel = new TimeAxisLabelOption { Formatter = ChartCallbacks.MonthOfDate },
            },
            YAxis = new YAxisValueOption
            {
                MinInterval = 1,
                AxisLabel = new ValueAxisLabelOption { Formatter = ChartCallbacks.AbsoluteNumber },
            },
            DataZoom = DataZoomFor(manyMonths),
            Series = series.ToArray(),
        };
    }

    private LineSeriesOption BandSeries(ThemeRiverSeries band, IReadOnlyList<DateOnly> months, int sign, string? stack)
    {
        var data = new List<LineSeriesOptionDataItem?>(months.Count);
        foreach (var month in months)
        {
            band.MonthlyCounts.TryGetValue(month, out var count);
            data.Add(new OptionDataValue?[] { ChartTime.AxisMs(month.ToDateTime(TimeOnly.MinValue)), count * sign });
        }

        return new LineSeriesOption
        {
            Name = NameOf(band.EntityId),
            Stack = stack,
            Smooth = true,
            // A single month has no line to draw.
            ShowSymbol = months.Count == 1,
            Symbol = "circle",
            SymbolSize = LoneMonthDotSizePx,
            LineStyle = new LineStyleOption { Width = 1 },
            AreaStyle = new LineSeriesAreaStyleOption { Opacity = 0.65 },
            Emphasis = new LineSeriesOptionEmphasis { Focus = "series" },
            Data = [.. data],
        };
    }

    private static GridOption GridFor(bool manyMonths) =>
        new() { Left = 60, Right = 20, Top = 20, Bottom = manyMonths ? GridBottomWithSliderPx : GridBottomPx };

    private static DataZoomOption?[] DataZoomFor(bool manyMonths) => manyMonths
        ?
        [
            WheelZoom(),
            new SliderDataZoomOption
            {
                XAxisIndex = 0,
                Bottom = SliderBottomPx,
                Height = SliderHeightPx,
                MinValueSpan = EChartAxisStyle.NarrowestTimeZoomMs,
            },
        ]
        : [WheelZoom()];

    private static InsideDataZoomOption WheelZoom() => new() { XAxisIndex = 0, MinValueSpan = EChartAxisStyle.NarrowestTimeZoomMs };

    private static List<DateOnly> MonthsBetween(DateOnly first, DateOnly last)
    {
        var months = new List<DateOnly>();
        for (var month = first; month <= last; month = month.AddMonths(1))
            months.Add(month);
        return months;
    }

    private string NameOf(string userId) => MemberDisplayName.FromMap(UserNames, userId);

    private string ColorOf(string userId) => UserColorsPalette.MemberColorOrAggregate(UserColors, userId);
}
