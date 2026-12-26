using BlazorECharts.Events;
using BlazorECharts.Options;
using BlazorECharts.Values;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;

namespace MultiMessengerAnalytics.Application.Components.Charts;

/// <summary>Every call as a mark: its day across, its time of day down, its length as the mark's size. The axis runs
/// in UTC and a day is written as its UTC midnight, so a mark sits on its own day whatever the browser's time zone.</summary>
public class CallMapChartComponent : ComponentBase
{
    public const int ChartHeightPx = 420;

    protected static readonly string ChartHeight = CssPx.Of(ChartHeightPx);

    private const int GridLeftPx = 60;
    private const int GridRightPx = 30;
    private const int GridTopPx = 44;
    private const int GridBottomPx = 40;

    private const int HoursPerTick = 3;

    // A mark's area, not its width, follows the length of the call; an unanswered call keeps the smallest mark.
    private const double SmallestMarkPx = 9;
    private const double MarkPxPerRootMinute = 1.7;
    private const double MarkOpacity = 0.75;

    // Past this many calls the marks overlap whatever their size: they shrink and lose the white rim between them.
    internal const int DenseFromCalls = 1000;
    private const double DenseMarkScale = 0.6;

    private const string FirstCallerSymbol = "circle";
    private const string SecondCallerSymbol = "diamond";

    [Parameter, EditorRequired] public CallMap Map { get; set; } = CallMap.Empty;

    [Parameter] public EventCallback<CallMapPoint> OnCallClicked { get; set; }

    protected ChartOptions Options { get; private set; } = new();

    private readonly ReferenceCached<CallMap, ChartOptions> _options = new();

    protected override void OnParametersSet() => Options = _options.Get(Map, Build);

    protected Task ReportClickedCallAsync(ClickEvent click) =>
        Map.OfMessage(click.DataId) is { } call ? OnCallClicked.InvokeAsync(call) : Task.CompletedTask;

    internal static ChartOptions Build(CallMap map)
    {
        bool dense = map.Points.Count >= DenseFromCalls;
        return new ChartOptions
        {
            UseUTC = true,
            Tooltip = new TooltipOption { Formatter = ChartCallbacks.TitledLines },
            Legend = new LegendOption { Top = 0 },
            Grid = new GridOption { Left = GridLeftPx, Right = GridRightPx, Top = GridTopPx, Bottom = GridBottomPx },
            XAxis = new XAxisTimeOption
            {
                Min = map.Points.Count > 0 ? ChartTime.AxisMs(FirstOfMonth(map.Points.Min(point => point.Day)).AddMonths(-1)) : null,
                Max = map.Points.Count > 0 ? ChartTime.AxisMs(FirstOfMonth(map.Points.Max(point => point.Day)).AddMonths(2)) : null,
                AxisLine = EChartAxisStyle.Line(),
                AxisLabel = EChartAxisStyle.TimeLabel(),
                SplitLine = new SplitLineOption { Show = false },
            },
            // The day runs down from its first hour to the same hour of the next morning.
            YAxis = new YAxisValueOption
            {
                Min = map.DayStartHour,
                Max = map.DayStartHour + 24,
                Interval = HoursPerTick,
                Inverse = true,
                AxisLabel = new ValueAxisLabelOption { Color = ChartNeutrals.AxisLabel, Formatter = ChartCallbacks.HourOfDayTick },
                SplitLine = EChartAxisStyle.SplitLine(),
            },
            Series = (SeriesOption[])[.. map.Kinds.Select(kind => Marks(map, kind, dense))],
        };
    }

    private static ScatterSeriesOption Marks(CallMap map, CallMapKind kind, bool dense) => new()
    {
        Name = map.LegendName(kind),
        Cursor = "pointer",
        ItemStyle = new ItemStyleOption
        {
            Color = ColorOf(kind),
            Opacity = MarkOpacity,
            BorderColor = dense ? null : ChartNeutrals.Background,
        },
        Data = (ScatterSeriesOptionDataItem?[])[.. map.OfKind(kind).Select(point => (ScatterSeriesOptionDataItem?)Mark(point, dense))],
    };

    private static ScatterDataItemOption Mark(CallMapPoint point, bool dense) => new()
    {
        Id = point.MessageId,
        Value = new OptionDataValue?[] { ChartTime.AxisMs(point.Day), Math.Round(point.HourOfDay, 3, MidpointRounding.ToEven) },
        Symbol = point.BySecondCaller ? SecondCallerSymbol : FirstCallerSymbol,
        SymbolSize = Math.Round(MarkSizePx(point.DurationSeconds) * (dense ? DenseMarkScale : 1), 1, MidpointRounding.ToEven),
        AdditionalProperties = { [ChartCallbacks.TooltipLinesField] = EChartsValue.From<string[]>([.. point.TooltipLines]) },
    };

    internal static double MarkSizePx(int durationSeconds) =>
        SmallestMarkPx + Math.Sqrt(durationSeconds / 60.0) * MarkPxPerRootMinute;

    private static string ColorOf(CallMapKind kind) => kind switch
    {
        CallMapKind.Audio => SeriesColorsPalette.FirstCategory,
        CallMapKind.Video => SeriesColorsPalette.SecondCategory,
        CallMapKind.Missed => CallOutcomeColors.Missed,
        CallMapKind.Declined => CallOutcomeColors.Declined,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "No color for this kind."),
    };

    // The axis keeps a month clear on either side, so the first and the last call are whole marks, not halves on the edge.
    private static DateTime FirstOfMonth(DateTime day) => new(day.Year, day.Month, 1);
}
