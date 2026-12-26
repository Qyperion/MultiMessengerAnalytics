using BlazorECharts.Options;
using BlazorECharts.Values;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;

namespace MultiMessengerAnalytics.Application.Components.Charts;

/// <summary>Parallel coordinates: the dimensions share no unit, so each axis runs from zero to its own top value and
/// a member is one line through all of them. Dragging along an axis keeps only the lines inside that range.</summary>
public class StyleParallelChartComponent : ComponentBase
{
    public const int ChartHeightPx = 460;

    protected static readonly string ChartHeight = CssPx.Of(ChartHeightPx);

    private const int FrameLeftPx = 70;
    private const int FrameRightPx = 90;
    private const int FrameBottomPx = 30;

    // Room for the legend and an axis name of two lines.
    private const int FrameTopPx = 84;

    // About two thirds of the gap between axes at 1920×1080, the narrowest supported screen.
    private const int AxisNameLineChars = 20;
    private const int AxisNameGapPx = 14;

    private const double LineWidthPx = 3;
    private const double HoveredLineWidthPx = 6;
    private const double LineOpacity = 0.85;
    private const double LineOutsideSelectionOpacity = 0.08;
    private const double LineSmoothness = 0.15;

    [Parameter, EditorRequired] public StyleParallels Parallels { get; set; } = default!;
    [Parameter, EditorRequired] public string EmptyText { get; set; } = default!;

    protected ChartOptions? Options { get; private set; }

    private readonly ReferenceCached<StyleParallels, ChartOptions?> _options = new();

    // Each new option is a new setOption, which would drop the reader's axis selection on an unrelated re-render.
    protected override void OnParametersSet() => Options = _options.Get(Parallels, parallels => parallels.HasLines ? Build(parallels) : null);

    private static ChartOptions Build(StyleParallels parallels) => new()
    {
        Tooltip = new TooltipOption { Trigger = "item", Formatter = ChartCallbacks.MemberLines },
        Legend = new ScrollableLegendOption
        {
            Data = [.. parallels.Lines.Select(line => (LegendDataItem?)line.Name)],
            Top = 0,
        },
        Parallel = new ParallelCoordinateSystemOption
        {
            Left = FrameLeftPx,
            Right = FrameRightPx,
            Top = FrameTopPx,
            Bottom = FrameBottomPx,
            ParallelAxisDefault = new ParallelAxisValueOption
            {
                NameLocation = "end",
                NameGap = AxisNameGapPx,
                NameTextStyle = new AxisNameTextStyleOption { Color = ChartNeutrals.Label, FontSize = 12, LineHeight = 15 },
                AxisLine = new AxisLineOption { LineStyle = new LineStyleOption { Color = ChartNeutrals.CrossedAxisLine } },
            },
        },
        ParallelAxis = [.. parallels.Axes.Select(Axis)],
        Series = [.. parallels.Lines.Select(line => (SeriesOption)Line(line))],
    };

    private static ParallelAxisValueOption Axis(StyleParallelAxis axis, int index) => new()
    {
        Dim = index,
        Name = Wrapped(axis.Label),
        Min = 0,
        AxisLabel = new ValueAxisLabelOption
        {
            Color = ChartNeutrals.SecondaryLabel,
            FontSize = 11,
            BackgroundColor = ChartNeutrals.LabelBackdrop,
            Padding = [1, 3],
            BorderRadius = 2,
            Formatter = axis.Dimension.IsPercent ? ChartCallbacks.PercentTick : ChartCallbacks.DecimalTick,
        },
    };

    // ECharts cuts a long axis name short but never wraps it, so the breaks go into the name.
    private static string Wrapped(string label)
    {
        var lines = new List<string>();
        foreach (var word in label.Split(' '))
        {
            if (lines.Count > 0 && lines[^1].Length + 1 + word.Length <= AxisNameLineChars)
                lines[^1] += " " + word;
            else
                lines.Add(word);
        }

        return string.Join('\n', lines);
    }

    private static ParallelSeriesOption Line(StyleParallelLine line) => new()
    {
        Name = line.Name,
        Color = line.Color,
        Smooth = LineSmoothness,
        InactiveOpacity = LineOutsideSelectionOpacity,
        LineStyle = new ParallelSeriesLineStyleOption { Color = line.Color, Width = LineWidthPx, Opacity = LineOpacity },
        Emphasis = new ParallelSeriesOptionEmphasis
        {
            LineStyle = new ParallelSeriesLineStyleOption { Width = HoveredLineWidthPx },
        },
        Data =
        [
            new ParallelSeriesDataItemOption
            {
                Value = [.. line.Values.Select(value => (OptionDataValue?)value)],
                AdditionalProperties = { [ChartCallbacks.TooltipLinesField] = EChartsValue.From<string[]>([.. line.ValueLines]) },
            },
        ],
    };
}
