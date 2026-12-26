using BlazorECharts.Events;
using BlazorECharts.Options;
using BlazorECharts.Runtime;
using BlazorECharts.Values;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Styling;

namespace MultiMessengerAnalytics.Application.Components.Charts;

/// <summary>Messages per month with the longest streaks and silences laid over them as bands. The axis runs in UTC and
/// every day is written as that day's UTC midnight, so a band sits on its own days whatever the browser's time zone,
/// and a click's position converts back to the same day.</summary>
public class StreakTimelineComponent : ComponentBase, IAsyncDisposable
{
    public const int ChartHeightPx = 406;

    public const string StreaksName = "Longest streaks";
    public const string SilencesName = "Longest silences";

    protected static readonly string ChartHeight = CssPx.Of(ChartHeightPx);

    // A third of its month, so the bands behind the bars stay visible between them.
    private const string MonthBarWidth = "34%";
    private const int MonthBarMaxWidthPx = 9;
    private const int BandLabelFontSize = 11;
    private const int BandLabelRowHeightPx = 13;
    private const int BandLabelRows = 4;

    private const int GridLeftPx = 60;
    private const int GridRightPx = 30;
    private const int GridBottomPx = 78;

    // Above the plot: the legend, two rows of streak labels, then two rows of silence labels.
    private const int LegendAndFirstLabelRowPx = 44;
    private const int GridTopPx = LegendAndFirstLabelRowPx + (BandLabelRows - 1) * BandLabelRowHeightPx;

    // Clears the counts of a few hundred a month; ECharts moves the name further out past wider ones.
    private const int AxisNameGapPx = 42;

    [Parameter, EditorRequired] public StreakTimelineModel Model { get; set; } = default!;
    [Parameter, EditorRequired] public string EmptyText { get; set; } = default!;

    [Parameter] public EventCallback<StreakTimelineBand> OnBandClicked { get; set; }

    protected ChartOptions? Options { get; private set; }

    private StreakTimelineModel? _builtFrom;
    private StreakTimelineLayout? _layout;
    private ChartSubscription? _click;
    private ChartSubscription? _zoom;

    // The tab passes a new model only for new statistics or another top count, so an unrelated re-render issues no
    // new setOption and keeps the zoom.
    protected override void OnParametersSet()
    {
        if (ReferenceEquals(_builtFrom, Model))
            return;

        _builtFrom = Model;
        _layout = Model.HasMessages ? Model.LayoutFor() : null;
        Options = _layout is { } layout ? Build(Model, layout) : null;
    }

    protected async Task OnChartReady(EChartInstance chart)
    {
        await DisposeSubscriptionsAsync();
        _click = await chart.SubscribeAsync(ZrEvents.Click, click => ReportClickedBandAsync(chart, click));
        _zoom = await chart.SubscribeAsync(ChartEvents.DataZoom, zoom => RedrawBandsForWindowAsync(chart, zoom));
    }

    // A band is widened against the visible window, so zooming in puts a short band back on its own days. Only the
    // band series are merged in: a full setOption would reset the zoom. A drag reports many windows; most change
    // no band and send nothing.
    private async Task RedrawBandsForWindowAsync(EChartInstance chart, DataZoomEvent zoom)
    {
        if (VisibleDays(zoom.Batch is [var first, ..] ? first : zoom) is not { } visibleDays || _layout is not { } drawn)
            return;

        var layout = Model.LayoutFor(visibleDays);
        if (layout.DrawsLike(drawn))
            return;

        _layout = layout;
        await chart.SetOptionAsync(new ChartOptions { Series = BandSeries(layout) });
    }

    // A series click would miss the part of a band its month bars cover; ZRender reports a click anywhere and drops
    // one that ends a drag.
    private async Task ReportClickedBandAsync(EChartInstance chart, ZrEvent click)
    {
        if (!await chart.ContainPixelAsync(ChartFinder.Select("grid", index: 0), [click.OffsetX, click.OffsetY]))
            return;

        var position = await chart.ConvertFromPixelAsync(ChartFinder.Select("xAxis", index: 0), click.OffsetX);
        if (position.Scalar is { } axisMs && _layout?.BandAt(DateTime.UnixEpoch.AddMilliseconds(axisMs)) is { } band)
            await InvokeAsync(() => OnBandClicked.InvokeAsync(band));
    }

    // The slider and the wheel report the window in percent of the axis, a dispatched zoom may report it in values.
    private double? VisibleDays(DataZoomEvent window)
    {
        if (window is { Start: { } start, End: { } end })
            return (end - start) / 100 * Model.Days;

        if (window.StartValue is { } from && from.TryGetNumber(out double fromMs)
            && window.EndValue is { } to && to.TryGetNumber(out double toMs))
            return TimeSpan.FromMilliseconds(toMs - fromMs).TotalDays;

        return null;
    }

    public ValueTask DisposeAsync() => DisposeSubscriptionsAsync();

    private async ValueTask DisposeSubscriptionsAsync()
    {
        if (_click is { } click)
            await click.DisposeAsync();
        if (_zoom is { } zoom)
            await zoom.DisposeAsync();
        (_click, _zoom) = (null, null);
    }

    private static ChartOptions Build(StreakTimelineModel model, StreakTimelineLayout layout) => new()
    {
        UseUTC = true,
        Tooltip = new TooltipOption
        {
            Trigger = "axis",
            AxisPointer = new TooltipAxisPointerOption { Type = "shadow" },
            Formatter = ChartCallbacks.UtcMonthMessages,
        },
        Legend = new LegendOption
        {
            Top = 0,
            Right = EChartSaving.ButtonWidthPx,
            Data =
            [
                LegendEntry(SilencesName, StreakPalette.SilenceLegend),
                LegendEntry(StreaksName, StreakPalette.StreakLegend),
            ],
        },
        Grid = new GridOption { Left = GridLeftPx, Right = GridRightPx, Top = GridTopPx, Bottom = GridBottomPx },
        XAxis = new XAxisTimeOption
        {
            Min = ChartTime.AxisMs(model.From),
            Max = ChartTime.AxisMs(model.To),
            AxisLine = EChartAxisStyle.Line(),
            AxisLabel = EChartAxisStyle.TimeLabel(),
        },
        // Along the axis, so the rows above the plot are the band labels' alone.
        YAxis = new YAxisValueOption
        {
            Name = "Messages per month",
            NameLocation = "middle",
            NameRotate = 90,
            NameGap = AxisNameGapPx,
            NameTextStyle = new AxisNameTextStyleOption { Color = ChartNeutrals.SecondaryLabel },
            MinInterval = 1,
            AxisLabel = new ValueAxisLabelOption { Color = ChartNeutrals.AxisLabel, Formatter = ChartCallbacks.AbsoluteNumber },
            SplitLine = EChartAxisStyle.SplitLine(),
        },
        DataZoom = EChartAxisStyle.TimeZoom(),
        Series = (SeriesOption[])[MonthBars(model), .. BandSeries(layout)],
    };

    // Named, so a merge finds them by name and leaves the month bars alone. Every label stands above the plot, where
    // no month bar covers it: a silence's next to the plot, a streak's two rows further up.
    private static SeriesOption[] BandSeries(StreakTimelineLayout layout) =>
    [
        Bands(SilencesName, layout.Silences, StreakPalette.SilenceBand, StreakPalette.SilenceLabel, firstLabelRow: 0),
        Bands(StreaksName, layout.Streaks, StreakPalette.StreakBand, StreakPalette.StreakLabel, firstLabelRow: 2),
    ];

    private static DataItem LegendEntry(string name, string color) =>
        new() { Name = name, Icon = "roundRect", ItemStyle = new LegendItemStyleOption { Color = color } };

    private static BarSeriesOption MonthBars(StreakTimelineModel model) => new()
    {
        BarWidth = MonthBarWidth,
        BarMaxWidth = MonthBarMaxWidthPx,
        ItemStyle = new BarItemStyleOption { Color = UserColorsPalette.Primary },
        Data =
        [
            .. model.Months.Select(month => (BarSeriesOptionDataItem?)new BarDataItemOption
            {
                Value = new OptionDataValue?[] { ChartTime.AxisMs(MiddleOf(month.PeriodStart)), (double)month.Value },
                AdditionalProperties = { [ChartCallbacks.TooltipLinesField] = EChartsValue.From<string[]>([.. model.BandLinesIn(month.PeriodStart)]) },
            }),
        ],
    };

    // A series without data of its own: it only gives its bands a legend entry that shows and hides them. A line, as
    // another bar series would take a share of every month's width and push the month bars off their months.
    private static LineSeriesOption Bands(
        string name, IReadOnlyList<DrawnStreakBand> bands, string fill, string labelColor, int firstLabelRow) => new()
        {
            Name = name,
            Data = [],
            MarkArea = new MarkAreaOption
            {
                Data = [.. bands.Select(band => (MarkAreaOptionDataItem?)BandArea(band, fill, labelColor, firstLabelRow))],
            },
        };

    private static MarkArea2DDataItemOption BandArea(DrawnStreakBand band, string fill, string labelColor, int firstLabelRow) =>
        MarkArea2DDataItemOption.Create(
            start: new MarkArea2DDataItemDimOption
            {
                Name = band.Label,
                XAxis = ChartTime.AxisMs(band.From),
                ItemStyle = new StaticItemStyleOption { Color = fill },
                // Show and the shift are written for every band: a merged-in layout would otherwise keep their old values.
                Label = new SeriesLabelOption
                {
                    Show = band.LabelRow is not null,
                    Color = labelColor,
                    FontSize = BandLabelFontSize,
                    Offset = [0, -(firstLabelRow + (band.LabelRow ?? 0)) * BandLabelRowHeightPx],
                },
            },
            end: new MarkArea2DDataItemDimOption { XAxis = ChartTime.AxisMs(band.To) });

    // A bar is centered on its value, so it stands in the middle of its month, not on the month's first day.
    private static DateTime MiddleOf(DateTime monthStart) =>
        monthStart.AddDays(DateTime.DaysInMonth(monthStart.Year, monthStart.Month) / 2.0);
}
