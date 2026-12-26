using BlazorECharts.Events;
using BlazorECharts.Options;
using BlazorECharts.Runtime;
using BlazorECharts.Values;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Styling;

namespace MultiMessengerAnalytics.Application.Components.Charts;

/// <summary>Periods across, places down, the first on top: a member or a chat is a line in its color with a dot in each
/// period it has a place in and its name at the line's end. Hovering a line lights its whole path.</summary>
public class PeriodRanksChartComponent : ComponentBase, IAsyncDisposable
{
    private const int GridLeftPx = 50;
    private const int GridTopPx = 20;
    private const int GridBottomPx = 44;

    // A windowed chart adds a legend above, since a name at a line's end leaves with the line, and a slider below.
    private const int WindowedGridTopPx = 44;
    private const int WindowedGridBottomPx = 84;
    private const int SliderHeightPx = 22;
    private const int SliderBottomPx = 16;

    // Room for the longest name at a line's end.
    private const int GridRightPx = 190;
    private const int NameWidthPx = 170;
    private const int NameGapPx = 10;

    private const int PlacePitchPx = 40;
    private const int MinPlotHeightPx = 240;

    // The dots of the first and the last place would otherwise sit on the axis line.
    private const int AxisOffsetPx = 16;

    private const double LineSmoothness = 0.35;
    private const int LineWidthPx = 4;
    private const int DotSizePx = 13;

    // Past this many periods the dots of neighbouring periods would touch at 1920×1080.
    private const int RoomyPeriodCount = 36;
    private const int DenseLineWidthPx = 3;
    private const int DenseDotSizePx = 8;

    /// <summary>Without places the chart renders nothing: the host says why.</summary>
    [Parameter, EditorRequired] public PeriodRanks Ranks { get; set; } = default!;

    protected ChartOptions? Options { get; private set; }

    protected string ChartHeight { get; private set; } = "0px";

    private PeriodRanks? _builtFrom;
    private IReadOnlyList<bool> _namedLines = [];
    private ChartSubscription? _zoom;

    // The tab passes new ranks only for new statistics or another granularity.
    protected override void OnParametersSet()
    {
        if (ReferenceEquals(_builtFrom, Ranks))
            return;

        _builtFrom = Ranks;
        int periods = Ranks.Periods.Count;
        _namedLines = NamedLines(Ranks, Math.Max(0, periods - StatisticsDisplayConstants.Trends.RankedPeriodsWindow), periods - 1);
        Options = Ranks.HasPlaces ? Build(Ranks, _namedLines) : null;
        int frame = Ranks.NeedsWindow ? WindowedGridTopPx + WindowedGridBottomPx : GridTopPx + GridBottomPx;
        ChartHeight = CssPx.Of(frame + Math.Max(MinPlotHeightPx, (Ranks.Depth - 1) * PlacePitchPx));
    }

    // Without a slider too: another granularity may bring one to the same chart.
    protected async Task OnChartReady(EChartInstance chart)
    {
        await DisposeAsync();
        _zoom = await chart.SubscribeAsync(ChartEvents.DataZoom, zoom => NameLinesOfWindowAsync(chart, zoom));
    }

    // Only the names are merged in, line by line: a full setOption would put the slider back at the end. A drag reports
    // many windows; most name the same lines and send nothing.
    private async Task NameLinesOfWindowAsync(EChartInstance chart, DataZoomEvent zoom)
    {
        if (ShownPeriods(zoom.Batch is [var first, ..] ? first : zoom, Ranks.Periods.Count) is not { } shown)
            return;

        var named = NamedLines(Ranks, shown.First, shown.Last);
        if (named.SequenceEqual(_namedLines))
            return;

        _namedLines = named;
        await chart.SetOptionAsync(NamesOf(Ranks, named));
    }

    /// <summary>ECharts puts the name of a line that has no point in the window at the window's edge, beside a line that
    /// is not there.</summary>
    internal static IReadOnlyList<bool> NamedLines(PeriodRanks ranks, int firstPeriod, int lastPeriod) =>
        [.. ranks.Lines.Select(line => line.HasPlaceIn(firstPeriod, lastPeriod))];

    // The slider and the wheel report the window in percent of the axis, which ECharts rounds to whole categories.
    internal static (int First, int Last)? ShownPeriods(DataZoomEvent window, int periodsCount) =>
        window is { Start: { } start, End: { } end } ? (PeriodAt(start, periodsCount), PeriodAt(end, periodsCount)) : null;

    private static int PeriodAt(double percent, int periodsCount) =>
        (int)Math.Round(percent / 100 * (periodsCount - 1), MidpointRounding.AwayFromZero);

    internal static ChartOptions NamesOf(PeriodRanks ranks, IReadOnlyList<bool> named) => new()
    {
        Series =
        [
            .. ranks.Lines.Select((line, index) => (SeriesOption)new LineSeriesOption
            {
                Name = line.Name,
                EndLabel = new LineEndLabelOption { Show = named[index] },
            }),
        ],
    };

    public async ValueTask DisposeAsync()
    {
        if (_zoom is { } zoom)
            await zoom.DisposeAsync();
        _zoom = null;
    }

    private static ChartOptions Build(PeriodRanks ranks, IReadOnlyList<bool> namedLines)
    {
        int window = StatisticsDisplayConstants.Trends.RankedPeriodsWindow;
        bool isDense = Math.Min(ranks.Periods.Count, window) > RoomyPeriodCount;
        bool windowed = ranks.NeedsWindow;
        return new ChartOptions
        {
            Tooltip = new TooltipOption { Trigger = "item", Formatter = ChartCallbacks.PlaceInPeriod },
            Grid = new GridOption
            {
                Left = GridLeftPx,
                Right = GridRightPx,
                Top = windowed ? WindowedGridTopPx : GridTopPx,
                Bottom = windowed ? WindowedGridBottomPx : GridBottomPx,
            },
            Legend = windowed
                ? new ScrollableLegendOption
                {
                    Data = [.. ranks.Lines.Select(line => (LegendDataItem?)line.Name)],
                    Top = 0,
                    Left = "center",
                    SelectedMode = false,
                }
                : null,
            DataZoom = windowed ? Window(ranks, window) : null,
            XAxis = new XAxisCategoryOption
            {
                Data = [.. ranks.Periods.Select(period => (CategoryAxisDataItemOption?)period)],
                BoundaryGap = false,
                Offset = AxisOffsetPx,
                AxisLine = new AxisLineOption { Show = false },
                AxisTick = new CategoryAxisTickOption { Show = false },
                AxisLabel = new CategoryAxisLabelOption { Color = ChartNeutrals.AxisLabel },
                SplitLine = EChartAxisStyle.ShownSplitLine(ChartNeutrals.FaintSplitLine),
            },
            YAxis = new YAxisValueOption
            {
                Inverse = true,
                Min = 1,
                // The worst place taken in the shown periods, not the count of lines: a line may hold no place there.
                Max = ChartCallbacks.WorstShownPlace,
                Interval = 1,
                AxisLine = new AxisLineOption { Show = false },
                AxisTick = new AxisTickOption { Show = false },
                SplitLine = new SplitLineOption { Show = false },
                AxisLabel = new ValueAxisLabelOption { Color = ChartNeutrals.AxisLabel, Formatter = ChartCallbacks.PlaceTick },
            },
            Series =
            [
                .. ranks.Lines.Select((line, index) =>
                    (SeriesOption)Line(line, ranks, isDense, isNamed: namedLines[index], quietBands: index == 0 ? QuietBands(ranks) : null)),
            ],
        };
    }

    // Opens on the last periods; the window cannot widen past them, or the places would tangle again.
    private static DataZoomOption?[] Window(PeriodRanks ranks, int window)
    {
        string first = ranks.Periods[^window];
        string last = ranks.Periods[^1];
        return
        [
            new SliderDataZoomOption
            {
                XAxisIndex = 0,
                StartValue = first,
                EndValue = last,
                MaxValueSpan = window - 1,
                Height = SliderHeightPx,
                Bottom = SliderBottomPx,
                ShowDetail = false,
            },
            new InsideDataZoomOption
            {
                XAxisIndex = 0,
                StartValue = first,
                EndValue = last,
                MaxValueSpan = window - 1,
                ZoomOnMouseWheel = "ctrl",
            },
        ];
    }

    // A point is [period, place, messages]. One without a place still names its period: a bare null falls out of a slider's
    // window that does not begin at the first period, and the line would run on over the gap.
    private static LineSeriesOption Line(PeriodRankLine line, PeriodRanks ranks, bool isDense, bool isNamed, MarkAreaOption? quietBands) => new()
    {
        Name = line.Name,
        ConnectNulls = false,
        Smooth = LineSmoothness,
        // Without it a curve between two neighbours on the last place bulges below the scale.
        SmoothMonotone = "x",
        Symbol = "circle",
        SymbolSize = isDense ? DenseDotSizePx : DotSizePx,
        LineStyle = new LineStyleOption { Width = isDense ? DenseLineWidthPx : LineWidthPx, Color = line.Color },
        ItemStyle = new ItemStyleOption { Color = line.Color },
        EndLabel = new LineEndLabelOption
        {
            Show = isNamed,
            Formatter = "{a}",
            Color = line.Color,
            FontSize = 12,
            Distance = NameGapPx,
            Width = NameWidthPx,
            Overflow = "truncate",
            Ellipsis = "…",
            // A line that ends before the last period has its name over the lines that go on.
            BackgroundColor = ChartNeutrals.NameBackdrop,
            Padding = [1, 3],
            BorderRadius = 2,
        },
        LabelLayout = new LabelLayoutOption { MoveOverlap = "shiftY" },
        Emphasis = new LineSeriesOptionEmphasis { Focus = "series" },
        MarkArea = quietBands,
        Data =
        [
            .. line.Places.Select((place, index) =>
                (LineSeriesOptionDataItem?)new OptionDataValue?[] { ranks.Periods[index], place?.Rank, place?.Messages }),
        ],
    };

    // Lines break between the last period before a quiet run and the first one after it, so the band spans that gap.
    private static MarkAreaOption? QuietBands(PeriodRanks ranks) => ranks.QuietRuns.Count == 0
        ? null
        : new MarkAreaOption
        {
            Silent = true,
            ItemStyle = new StaticItemStyleOption { Color = ChartNeutrals.QuietBand },
            Data =
            [
                .. ranks.QuietRuns.Select(run => (MarkAreaOptionDataItem?)MarkArea2DDataItemOption.Create(
                    start: new MarkArea2DDataItemDimOption { XAxis = ranks.Periods[run.Start - 1] },
                    end: new MarkArea2DDataItemDimOption { XAxis = ranks.Periods[run.End + 1] })),
            ],
        };
}
