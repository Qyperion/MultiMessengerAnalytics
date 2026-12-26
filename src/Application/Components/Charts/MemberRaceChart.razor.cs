using BlazorECharts.Events;
using BlazorECharts.Options;
using BlazorECharts.Runtime;
using BlazorECharts.Values;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.Application.Styling;

namespace MultiMessengerAnalytics.Application.Components.Charts;

/// <summary>Horizontal bars of the members' running totals that reorder as the steps play. The browser plays it by
/// itself — a timeline with an option per step and a bar series sorted in real time — so nothing travels to the
/// server per frame; the chart opens on the last step, the totals of the whole history.</summary>
public class MemberRaceChartComponent : ComponentBase, IAsyncDisposable
{
    private const int GridLeftPx = 180;
    private const int GridRightPx = 80;
    private const int GridTopPx = 10;
    private const int GridBottomPx = 96;
    private const int BarPitchPx = 36;
    private const int MinPlotHeightPx = 180;
    private const int NameWidthPx = 160;

    private const int TimelineBottomPx = 8;
    private const int TimelineHeightPx = 44;
    private const int TimelineSidePx = 40;

    // The whole race takes about a minute at most; a short one keeps a pace the eye can follow.
    private const double SlowestStepMs = 700;
    private const double FastestStepMs = 150;
    private const double LongestRaceMs = 60_000;

    // A bar finishes its move just before the next step starts.
    private const double MoveShareOfStep = 0.9;
    private const double ReorderMs = 300;

    private const string BarWidth = "68%";
    private const string StepNameColor = ChartNeutrals.BackdropLabel;
    private const int StepNameFontSize = 30;

    [Parameter, EditorRequired] public MemberRace Race { get; set; } = default!;

    [Inject] protected IJSInvoker JsInvoker { get; set; } = default!;

    protected ChartOptions? Options { get; private set; }

    protected string ChartHeight { get; private set; } = "0px";

    private MemberRace? _builtFrom;
    private bool? _reducedMotion;
    private ChartSubscription? _playChanged;

    // The tab passes a new race only for new statistics or another granularity, so an unrelated re-render issues no
    // new setOption and a running race plays on.
    protected override void OnParametersSet()
    {
        if (ReferenceEquals(_builtFrom, Race))
            return;

        _builtFrom = Race;
        var height = GridTopPx + GridBottomPx + Math.Max(MinPlotHeightPx, Race.Runners.Count * BarPitchPx);
        ChartHeight = CssPx.Of(height);
        Rebuild();
    }

    // The motion preference lives in the browser, so the chart is first drawn once it is known.
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!firstRender)
            return;

        UseMotionPreference(await JsInvoker.PrefersReducedMotion());
        StateHasChanged();
    }

    protected void UseMotionPreference(bool reducedMotion)
    {
        _reducedMotion = reducedMotion;
        Rebuild();
    }

    private void Rebuild() =>
        Options = _reducedMotion is { } reducedMotion && Race.CanPlay ? Build(Race, reducedMotion) : null;

    // The chart rests on its last step, where ECharts would stop a play at once: Play there starts the race over.
    protected async Task OnChartReady(EChartInstance chart)
    {
        await DisposeSubscriptionAsync();
        _playChanged = await chart.SubscribeAsync(ChartEvents.TimelinePlayChanged, ChartCallbacks.RestartAtEnd);
    }

    public ValueTask DisposeAsync() => DisposeSubscriptionAsync();

    private async ValueTask DisposeSubscriptionAsync()
    {
        if (_playChanged is { } subscription)
            await subscription.DisposeAsync();
        _playChanged = null;
    }

    private static ChartOptions Build(MemberRace race, bool reducedMotion)
    {
        double stepMs = Math.Clamp(LongestRaceMs / race.Steps.Count, FastestStepMs, SlowestStepMs);
        int lastStep = race.Steps.Count - 1;
        return new ChartOptions
        {
            BaseOption = new ChartOptions
            {
                Timeline = [Timeline(race, stepMs, lastStep)],
                Color = [.. race.Runners.Select(runner => runner.Color)],
                Animation = !reducedMotion,
                AnimationDuration = 0,
                AnimationDurationUpdate = reducedMotion ? 0 : stepMs * MoveShareOfStep,
                AnimationEasing = "linear",
                AnimationEasingUpdate = "linear",
                Grid = new GridOption { Left = GridLeftPx, Right = GridRightPx, Top = GridTopPx, Bottom = GridBottomPx },
                Title = new TitleOption
                {
                    Right = GridRightPx,
                    Bottom = GridBottomPx + 8,
                    TextStyle = new TitleTextStyleOption { Color = StepNameColor, FontSize = StepNameFontSize, FontWeight = 600 },
                },
                XAxis = new XAxisValueOption
                {
                    Max = "dataMax",
                    MinInterval = 1,
                    // The axis ends on the leader's total, which sits right next to the last round tick; its bar names it.
                    AxisLabel = new ValueAxisLabelOption
                    {
                        Color = ChartNeutrals.AxisLabel,
                        Formatter = ChartCallbacks.AbsoluteNumber,
                        ShowMaxLabel = false,
                    },
                    SplitLine = EChartAxisStyle.SplitLine(),
                },
                YAxis = NameAxis(race, reducedMotion),
                Series = new SeriesOption[]
                {
                    new BarSeriesOption
                    {
                        RealtimeSort = true,
                        ColorBy = "data",
                        BarWidth = BarWidth,
                        Label = new BarLabelOption
                        {
                            Show = true,
                            Position = "right",
                            ValueAnimation = !reducedMotion,
                            Formatter = ChartCallbacks.BarTotal,
                        },
                    },
                },
            },
            Options = [.. Enumerable.Range(0, race.Steps.Count).Select(step => Step(race, step))],
        };
    }

    private static YAxisCategoryOption NameAxis(MemberRace race, bool reducedMotion) => new()
    {
        Data = [.. race.Runners.Select(runner => (CategoryAxisDataItemOption?)runner.Name)],
        Inverse = true,
        AnimationDuration = reducedMotion ? 0 : ReorderMs,
        AnimationDurationUpdate = reducedMotion ? 0 : ReorderMs,
        AxisTick = new CategoryAxisTickOption { Show = false },
        AxisLabel = new CategoryAxisLabelOption { Color = ChartNeutrals.Label, Width = NameWidthPx, Overflow = "truncate", Ellipsis = "…" },
    };

    private static SliderTimelineOption Timeline(MemberRace race, double stepMs, int lastStep) => new()
    {
        AxisType = "category",
        Data = [.. race.Steps.Select(step => (TimelineDataItem?)step)],
        CurrentIndex = lastStep,
        AutoPlay = false,
        Loop = false,
        PlayInterval = stepMs,
        Left = TimelineSidePx,
        Right = TimelineSidePx,
        Bottom = TimelineBottomPx,
        Height = TimelineHeightPx,
        Symbol = "none",
        Label = new TimelineLabelOption { Color = ChartNeutrals.AxisLabel },
        ControlStyle = new TimelineControlStyle { ShowPrevBtn = false, ShowNextBtn = false },
        Tooltip = new TimelineTooltipOption { Show = false },
    };

    private static ChartOptions Step(MemberRace race, int step) => new()
    {
        Title = new TitleOption { Text = race.Steps[step] },
        Series = new SeriesOption[]
        {
            new BarSeriesOption { Data = [.. race.Runners.Select(runner => (BarSeriesOptionDataItem?)runner.Totals[step])] },
        },
    };
}
