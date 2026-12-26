using AntDesign;

using BlazorECharts.Events;
using BlazorECharts.Options;
using BlazorECharts.Runtime;
using BlazorECharts.Values;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Components.Charts;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.Utilities.Extensions;

namespace MultiMessengerAnalytics.Application.Pages.Dialogs;

/// <summary>Only reports picks; the page owns the period, the slice the tabs show and the timeline's folding.</summary>
public class PeriodFilterComponent : ComponentBase, IAsyncDisposable
{
    private static readonly string BrushFill = HexColor.Parse(UserColorsPalette.Primary).ToRgba(0.12);
    private static readonly string BrushBorder = HexColor.Parse(UserColorsPalette.Primary).ToRgba(0.6);

    // The cursor the timeline takes over must draw the brush the option declares, or a drag selects nothing.
    private static readonly BrushTypeUncertain TimelineBrushType = "lineX";
    private static readonly BrushMode TimelineBrushMode = "single";

    private const int TimelineHeightPx = 100;

    protected static readonly string TimelineHeight = CssPx.Of(TimelineHeightPx);

    [Parameter, EditorRequired] public DialogAnalysisResult History { get; set; } = default!;

    [Parameter, EditorRequired] public AnalysisPeriod Period { get; set; } = default!;

    [Parameter] public EventCallback<AnalysisPeriod> PeriodChanged { get; set; }

    /// <summary>The statistics day running now.</summary>
    [Parameter] public DateOnly Today { get; set; }

    [Parameter] public bool IsTimelineCollapsed { get; set; }

    [Parameter] public EventCallback<bool> IsTimelineCollapsedChanged { get; set; }

    private readonly ReferenceCached<(DialogAnalysisResult History, DateOnly Today), PeriodAvailability> _availability = new();

    protected PeriodAvailability Availability => _availability.Get(
        (History, Today), sources => PeriodAvailability.Of(sources.History.Messages, sources.Today, sources.History.Configuration.DayBoundary));

    // Set by OnParametersSet before the first render reads it.
    protected ChartOptions TimelineOptions { get; private set; } = default!;

    protected SafeEChart? Timeline { get; set; }

    private (PeriodAvailability Availability, AnalysisPeriod Period)? _timelineOf;

    // The option the brush cursor was last taken over; a new option drops it.
    private ChartOptions? _armedOptions;

    // Folding the timeline away disposes the chart and these subscriptions with it.
    private ChartSubscription[] _picker = [];

    // A period compares by value: an address read anew brings an equal period, and the drawn timeline stays.
    protected override void OnParametersSet()
    {
        var availability = Availability;
        if (_timelineOf is { } built && ReferenceEquals(built.Availability, availability) && built.Period == Period)
            return;

        _timelineOf = (availability, Period);
        TimelineOptions = BuildTimelineOption();
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (Timeline?.Instance is { } chart && _armedOptions is not null && !ReferenceEquals(_armedOptions, TimelineOptions))
            await ArmTimelineAsync(chart);
    }

    protected bool IsPicked(AnalysisPeriod preset) => preset == Period;

    protected string? DisabledHint(AnalysisPeriod preset) => Availability.HasMessages(preset)
        ? null
        : $"No messages in {preset.InSentence}; the last one was on {DateFormat.Day(Availability.LastMessageDay)}.";

    protected string Summary => Period is AllTimePeriod
        ? $"{Period.Label} · {NumberFormat.Quantity(Availability.MessagesCount, "message")}"
        : $"{Period.Label} · {NumberFormat.Integer(Availability.MessagesIn(Period))} of "
          + NumberFormat.Quantity(Availability.MessagesCount, "message");

    protected DateTime?[]? PickedMonths => Period is MonthRangePeriod range
        ? [range.FirstMonth.ToDateTime(TimeOnly.MinValue), range.LastMonth.ToDateTime(TimeOnly.MinValue)]
        : null;

    protected bool IsMonthOutsideHistory(DateTime month)
    {
        var months = Availability.Months;
        var monthStart = DateOnly.FromDateTime(month).StartOfMonth();
        return months.Count == 0 || monthStart < months[0].Month || monthStart > months[^1].Month;
    }

    protected Task OnMonthsPicked(DateRangeChangedEventArgs<DateTime?[]> change) => change.Dates is [{ } first, { } last]
        ? Pick(AnalysisPeriod.OfMonths(DateOnly.FromDateTime(first), DateOnly.FromDateTime(last)))
        : Task.CompletedTask;

    protected Task Pick(AnalysisPeriod period) => period == Period ? Task.CompletedTask : PeriodChanged.InvokeAsync(period);

    protected Task ToggleTimeline() => IsTimelineCollapsedChanged.InvokeAsync(!IsTimelineCollapsed);

    protected async Task OnTimelineReady(EChartInstance chart)
    {
        await DisposePickerAsync();
        _picker =
        [
            await chart.SubscribeAsync(ChartEvents.BrushEnd, PickBrushedMonthsAsync),
            await chart.SubscribeAsync(ZrEvents.Click, click => PickClickedMonthAsync(chart, click)),
        ];
        await ArmTimelineAsync(chart);
    }

    private Task PickBrushedMonthsAsync(BrushEndEvent brush) =>
        brush.Areas is [{ CoordRange: { } range }, ..] && range.TryGetNumbers(out var indices) && indices is [var first, var last]
            ? PickMonthsAsync(first, last)
            : Task.CompletedTask;

    // A series click misses the empty column above a short bar and the drawn brush range; ZRender reports a click
    // anywhere and drops one that ends a drag.
    private async Task PickClickedMonthAsync(EChartInstance chart, ZrEvent click)
    {
        if (!await chart.ContainPixelAsync(ChartFinder.Select("grid", index: 0), [click.OffsetX, click.OffsetY]))
            return;

        var category = await chart.ConvertFromPixelAsync(ChartFinder.Select("xAxis", index: 0), click.OffsetX);
        if (category.Scalar is { } index)
            await PickMonthsAsync(index, index);
    }

    // A drag past either end of the axis reports an index outside it, which clamps onto it.
    private Task PickMonthsAsync(double first, double last)
    {
        var months = Availability.Months;
        if (months.Count == 0)
            return Task.CompletedTask;

        var firstMonth = months[Math.Clamp((int)Math.Round(first, MidpointRounding.ToEven), 0, months.Count - 1)].Month;
        var lastMonth = months[Math.Clamp((int)Math.Round(last, MidpointRounding.ToEven), 0, months.Count - 1)].Month;
        return InvokeAsync(() => Pick(AnalysisPeriod.OfMonths(firstMonth, lastMonth)));
    }

    // Queued on the chart after the option it follows, so the cursor is taken over the brush that option draws.
    private async Task ArmTimelineAsync(EChartInstance chart)
    {
        _armedOptions = TimelineOptions;
        await chart.DispatchActionAsync(new TakeGlobalCursorAction
        {
            Key = "brush",
            BrushOption = new ChartBrushCursorOption { BrushType = TimelineBrushType, BrushMode = TimelineBrushMode },
        });
    }

    public ValueTask DisposeAsync() => DisposePickerAsync();

    private async ValueTask DisposePickerAsync()
    {
        foreach (var subscription in _picker)
            await subscription.DisposeAsync();
        _picker = [];
    }

    private ChartOptions BuildTimelineOption()
    {
        var bounds = Period.Bounds(Today);
        var months = Availability.Months.Select(month => month.Month).ToList();

        return new ChartOptions
        {
            Animation = false,
            Grid = new GridOption { Left = 16, Right = 16, Top = 6, Bottom = 20 },
            Tooltip = new TooltipOption
            {
                Trigger = "axis",
                AxisPointer = new TooltipAxisPointerOption { Type = "shadow" },
                Formatter = ChartCallbacks.MonthMessages,
            },
            XAxis = new XAxisCategoryOption
            {
                Data = [.. months.Select(month => (CategoryAxisDataItemOption?)PeriodLabel.Month(month.ToDateTime(TimeOnly.MinValue)))],
                AxisTick = new CategoryAxisTickOption { Show = false },
                AxisLine = EChartAxisStyle.Line(),
                AxisLabel = new CategoryAxisLabelOption
                {
                    Color = ChartNeutrals.TimelineLabel,
                    CustomValues = YearLabelIndices(months),
                    Formatter = ChartCallbacks.YearOfMonth,
                },
            },
            YAxis = new YAxisValueOption { Show = false },
            Toolbox = new ToolboxComponentOption { Show = false },
            Brush = new BrushOption
            {
                Toolbox = [],
                XAxisIndex = 0,
                BrushType = TimelineBrushType,
                BrushMode = TimelineBrushMode,
                BrushStyle = new BrushOptionBrushStyle { BorderWidth = 1, Color = BrushFill, BorderColor = BrushBorder },
            },
            Series = new BarSeriesOption
            {
                BarCategoryGap = "12%",
                Cursor = "pointer",
                Data =
                [
                    .. Availability.Months.Select(month => (BarSeriesOptionDataItem?)new BarDataItemOption
                    {
                        Value = month.Messages,
                        ItemStyle = new StaticBarItemStyleOption
                        {
                            Color = IsInPeriod(month.Month, bounds) ? UserColorsPalette.Primary : ChartNeutrals.OutOfPeriod,
                        },
                    }),
                ],
            },
        };
    }

    // The label is the month's own, cut to its year by the formatter.
    private static OptionDataValue?[] YearLabelIndices(IReadOnlyList<DateOnly> months) =>
    [
        .. MonthAxisYearLabels.Of(months)
            .Select((label, index) => (label, index))
            .Where(month => month.label.Length > 0)
            .Select(month => (OptionDataValue?)month.index),
    ];

    private static bool IsInPeriod(DateOnly month, PeriodBounds? bounds) =>
        bounds is not { } period
        || period.Overlaps(month.ToDateTime(TimeOnly.MinValue), month.AddMonths(1).ToDateTime(TimeOnly.MinValue));
}
