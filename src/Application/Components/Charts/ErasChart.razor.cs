using BlazorECharts.Options;
using BlazorECharts.Values;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;

namespace MultiMessengerAnalytics.Application.Components.Charts;

/// <summary>One measure week by week, the eras as alternating bands behind it with the level each era held. The axis
/// runs in UTC, as the streak timeline's does.</summary>
public class ErasChartComponent : ComponentBase
{
    private const int ChartHeightPx = 420;

    protected static readonly string ChartHeight = CssPx.Of(ChartHeightPx);

    private const int GridLeftPx = 70;
    private const int GridRightPx = 30;
    private const int GridTopPx = 40;
    private const int GridBottomPx = 78;

    private const string MeasureName = "Measure";
    private const string LevelName = "Era level";
    private const string LoneWeeksName = "Lone weeks";

    private const int LoneWeekDotSizePx = 7;
    private const int LoneWeekDotBorderPx = 1;

    private const int BandLabelFontSize = 12;

    [Parameter, EditorRequired] public ErasChartModel Model { get; set; } = default!;

    protected ChartOptions? Options { get; private set; }

    private readonly ReferenceCached<ErasChartModel, ChartOptions> _options = new();

    protected override void OnParametersSet() => Options = _options.Get(Model, Build);

    internal static ChartOptions Build(ErasChartModel model) => new()
    {
        UseUTC = true,
        Tooltip = new TooltipOption
        {
            Trigger = "axis",
            AxisPointer = new TooltipAxisPointerOption { Type = "line" },
            Formatter = ChartCallbacks.AxisLines,
        },
        Grid = new GridOption { Left = GridLeftPx, Right = GridRightPx, Top = GridTopPx, Bottom = GridBottomPx },
        XAxis = new XAxisTimeOption
        {
            Min = ChartTime.AxisMs(model.From),
            Max = ChartTime.AxisMs(model.To),
            AxisLine = EChartAxisStyle.Line(),
            AxisLabel = EChartAxisStyle.TimeLabel(),
        },
        YAxis = new YAxisValueOption
        {
            Name = model.AxisName,
            NameTextStyle = new AxisNameTextStyleOption { Color = ChartNeutrals.SecondaryLabel },
            Min = 0,
            Max = model.IsPercent ? 100 : null,
            // A quiet stretch tops out at a message or two a week, where ECharts would step by halves.
            MinInterval = model.IsCount ? 1 : null,
            AxisLabel = new ValueAxisLabelOption
            {
                Color = ChartNeutrals.AxisLabel,
                Formatter = model switch
                {
                    { IsPercent: true } => ChartCallbacks.PercentTick,
                    { IsCount: true } => ChartCallbacks.AbsoluteNumber,
                    _ => ChartCallbacks.DecimalTick,
                },
            },
            SplitLine = EChartAxisStyle.SplitLine(),
        },
        DataZoom = EChartAxisStyle.TimeZoom(),
        Series = (SeriesOption[])[Measure(model), Levels(model), .. LoneWeeks(model)],
    };

    private static LineSeriesOption Measure(ErasChartModel model) => new()
    {
        Name = MeasureName,
        ShowSymbol = false,
        ConnectNulls = false,
        LineStyle = new LineStyleOption { Width = 1.5, Color = UserColorsPalette.Primary },
        ItemStyle = new ItemStyleOption { Color = UserColorsPalette.Primary },
        MarkArea = new MarkAreaOption
        {
            Silent = true,
            Label = new SeriesLabelOption { Position = "insideTop", Color = EraPalette.BandLabel, FontSize = BandLabelFontSize },
            Data = [.. model.Bands.Select((band, index) => (MarkAreaOptionDataItem?)Band(band, index))],
        },
        Data = [.. model.Points.Select(point => (LineSeriesOptionDataItem?)Point(point))],
    };

    private static LineDataItemOption Point(ErasChartPoint point) => new()
    {
        Value = new OptionDataValue?[] { ChartTime.AxisMs(point.At), Y(point.Value) },
        AdditionalProperties = { [ChartCallbacks.TooltipLinesField] = EChartsValue.From<string[]>([.. point.TooltipLines]) },
    };

    private static MarkArea2DDataItemOption Band(ErasChartBand band, int index) => MarkArea2DDataItemOption.Create(
        start: new MarkArea2DDataItemDimOption
        {
            Name = band.Label,
            XAxis = ChartTime.AxisMs(band.From),
            ItemStyle = new StaticItemStyleOption { Color = index % 2 == 0 ? EraPalette.EvenBand : EraPalette.OddBand },
        },
        end: new MarkArea2DDataItemDimOption { XAxis = ChartTime.AxisMs(band.To) });

    // Two points an era and a null between eras, so the level is a flat stroke over its own band only.
    private static LineSeriesOption Levels(ErasChartModel model) => new()
    {
        Name = LevelName,
        Silent = true,
        ShowSymbol = false,
        ConnectNulls = false,
        LineStyle = new LineStyleOption { Width = 2, Type = "dashed", Color = EraPalette.Level },
        ItemStyle = new ItemStyleOption { Color = EraPalette.Level },
        Data =
        [
            .. model.Bands.SelectMany(band => band.Level is { } level
                ? new LineSeriesOptionDataItem?[]
                {
                    new OptionDataValue?[] { ChartTime.AxisMs(band.From), level },
                    new OptionDataValue?[] { ChartTime.AxisMs(band.To), level },
                    null,
                }
                : []),
        ],
    };

    // A week with a gap or the axis end on both sides draws no line, so it gets a dot, as a lone trend point does. The dots
    // are a series of their own, out of the tooltip, so the measure keeps its hover dot on every other week.
    private static IEnumerable<ScatterSeriesOption> LoneWeeks(ErasChartModel model)
    {
        var lone = IsolatedPoints.IndexesOf<double>([.. model.Points.Select(point => point.Value)]);
        if (lone.Count == 0)
            yield break;

        yield return new ScatterSeriesOption
        {
            Name = LoneWeeksName,
            Silent = true,
            Tooltip = new SeriesTooltipOption { Show = false },
            Symbol = "circle",
            SymbolSize = LoneWeekDotSizePx,
            ItemStyle = new ItemStyleOption
            {
                Color = UserColorsPalette.Primary,
                BorderColor = ChartNeutrals.Background,
                BorderWidth = LoneWeekDotBorderPx,
            },
            Data = (ScatterSeriesOptionDataItem?[])
            [
                .. lone.Select(index => model.Points[index])
                    .Select(point => (ScatterSeriesOptionDataItem?)new OptionDataValue?[] { ChartTime.AxisMs(point.At), Y(point.Value) }),
            ],
        };
    }

    private static OptionDataValue? Y(double? value) => value is { } known ? known : null;
}
