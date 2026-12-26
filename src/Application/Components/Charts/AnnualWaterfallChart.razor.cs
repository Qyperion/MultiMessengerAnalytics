using BlazorECharts.Options;
using BlazorECharts.Values;
using BlazorECharts.Values.Signatures;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;

using System.Globalization;

namespace MultiMessengerAnalytics.Application.Components.Charts;

/// <summary>Each year's bar floats from the year before's total to its own on a transparent base of the same stack; a
/// dashed step line joins the levels. A partial year is hatched in its bar's color, as on the ApexCharts charts.</summary>
public class AnnualWaterfallChartComponent : ComponentBase
{
    public const int ChartHeightPx = 380;

    protected static readonly string ChartHeight = CssPx.Of(ChartHeightPx);

    private const int GridLeftPx = 60;
    private const int GridRightPx = 30;
    private const int GridTopPx = 40;
    private const int GridBottomPx = 52;

    private const string Stack = "waterfall";
    private const string BarWidth = "56%";

    private const string TransparentFill = "transparent";

    private const int LabelFontWeight = 500;

    // Leaves room under the axis for the label of a fall that ends at or near zero.
    private const int YearLabelMarginPx = 26;

    [Parameter, EditorRequired] public AnnualWaterfall Waterfall { get; set; } = default!;

    protected ChartOptions? Options { get; private set; }

    private readonly ReferenceCached<AnnualWaterfall, ChartOptions?> _options = new();

    // The tab passes a new model only for new statistics, so an unrelated re-render issues no new setOption.
    protected override void OnParametersSet() => Options = _options.Get(Waterfall, waterfall => waterfall.HasChanges ? Build(waterfall.Steps) : null);

    private static ChartOptions Build(IReadOnlyList<AnnualWaterfallStep> steps) => new()
    {
        Tooltip = new TooltipOption
        {
            Trigger = "axis",
            AxisPointer = new TooltipAxisPointerOption { Type = "shadow" },
            Formatter = ChartCallbacks.WaterfallStep,
        },
        Grid = new GridOption { Left = GridLeftPx, Right = GridRightPx, Top = GridTopPx, Bottom = GridBottomPx },
        XAxis = new XAxisCategoryOption
        {
            Data = [.. steps.Select(step => (CategoryAxisDataItemOption?)step.Year.ToString(CultureInfo.InvariantCulture))],
            AxisTick = new CategoryAxisTickOption { Show = false },
            AxisLine = EChartAxisStyle.Line(),
            AxisLabel = new CategoryAxisLabelOption { Color = ChartNeutrals.AxisLabel, Margin = YearLabelMarginPx },
        },
        YAxis = new YAxisValueOption
        {
            Name = "Messages",
            NameTextStyle = new AxisNameTextStyleOption { Color = ChartNeutrals.SecondaryLabel },
            MinInterval = 1,
            AxisLabel = new ValueAxisLabelOption { Color = ChartNeutrals.AxisLabel, Formatter = ChartCallbacks.AbsoluteNumber },
            SplitLine = EChartAxisStyle.SplitLine(),
        },
        Series = new SeriesOption[]
        {
            Bars(steps, _ => true, step => step.Base, TransparentFill, label: null, silent: true),
            Bars(steps, step => step.IsFirst, step => step.Height, ChangePalette.Level,
                Label("top", ChartNeutrals.AxisLabel, ChartCallbacks.BarTotal), silent: false),
            Bars(steps, step => !step.IsFirst && !step.IsFall, step => step.Height, ChangePalette.Rise,
                Label("top", ChangePalette.RiseLabel, ChartCallbacks.RiseLabel), silent: false),
            Bars(steps, step => step.IsFall, step => step.Height, ChangePalette.Fall,
                Label("bottom", ChangePalette.FallLabel, ChartCallbacks.FallLabel), silent: false),
            Connector(steps),
        },
    };

    // A year the series does not hold is a null, which ECharts draws as no bar and no label.
    private static BarSeriesOption Bars(
        IReadOnlyList<AnnualWaterfallStep> steps, Func<AnnualWaterfallStep, bool> holds, Func<AnnualWaterfallStep, int> value,
        string color, BarLabelOption? label, bool silent) => new()
        {
            Stack = Stack,
            BarWidth = BarWidth,
            Silent = silent,
            ItemStyle = new BarItemStyleOption { Color = color },
            Label = label,
            Data =
            [
                .. steps.Select(step => !holds(step)
                    ? null
                    : step.IsPartial && !silent
                        ? new BarDataItemOption { Value = value(step), ItemStyle = BarHatch.Of(color) }
                        : (BarSeriesOptionDataItem?)value(step)),
            ],
        };

    private static BarLabelOption Label(string position, string color, JsFunction<SeriesLabelFormatterAlternativeSignature> formatter) => new()
    {
        Show = true,
        Position = position,
        Color = color,
        FontWeight = LabelFontWeight,
        Formatter = formatter,
    };

    // Its points carry the tooltip of their year.
    private static LineSeriesOption Connector(IReadOnlyList<AnnualWaterfallStep> steps) => new()
    {
        Step = "middle",
        Symbol = "none",
        Silent = true,
        LineStyle = new LineStyleOption { Color = ChangePalette.Connector, Type = "dashed", Width = 1 },
        Data =
        [
            .. steps.Select(step => (LineSeriesOptionDataItem?)new LineDataItemOption
            {
                Value = step.Total,
                AdditionalProperties = { [ChartCallbacks.TooltipLinesField] = EChartsValue.From<string[]>([.. step.TooltipLines]) },
            }),
        ],
    };
}
