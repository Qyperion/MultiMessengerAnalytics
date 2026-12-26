using BlazorECharts.Options;
using BlazorECharts.Values;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;

namespace MultiMessengerAnalytics.Application.Components.Charts;

/// <summary>A bar per metric from the 1× line toward whoever does more of it, on a scale of doublings: the first
/// participant's side is the right one.</summary>
public class AsymmetryProfileChartComponent : ComponentBase
{
    // The axis ends at 16× either way; a bigger ratio stops there and its label still says the number.
    internal const double AxisDoublings = 4;

    // Closer to the axis end a number beside the bar would run into the metric names (half a doubling is some 75 px on a
    // 1920 px screen), so it goes inside; on either side, to draw the same ratio the same way.
    private const double NumberInsideFromDoublings = AxisDoublings - 0.5;

    private const int RowPitchPx = 30;
    private const int ChromePx = 90;
    private const int BarWidthPx = 16;
    private const int BarRadiusPx = 2;

    internal const int DefaultMetricNamesWidthPx = 290;
    private const int MetricNameGapPx = 20;
    private const int GridRightPx = 60;
    private const int GridTopPx = 34;
    private const int GridBottomPx = 30;

    private const int SideTitleFontSize = 13;
    private const int TimesFontSize = 11;
    private const int EvenLabelPaddingPx = 2;
    private const int EChartsLabelDistancePx = 5;

    // Under the bar labels, so a level row's label covers the line it sits on.
    private const int EvenLineZ = 1;

    // A bar cut at the axis end gets a torn end in the background color, so it does not read as exactly 16×; its
    // number steps past the tear.
    private const int TornEndWidthPx = 7;
    private const int TornEndHeightPx = BarWidthPx + 2;
    private const int TornEndLabelGapPx = TornEndWidthPx + 4;
    private const string TornLeftEnd = "path://M0,0 L7,0 L2,3 L7,6 L2,9 L7,12 L2,15 L7,18 L0,18 Z";
    private const string TornRightEnd = "path://M7,0 L0,0 L5,3 L0,6 L5,9 L0,12 L5,15 L0,18 L7,18 Z";

    [Parameter, EditorRequired] public AsymmetryProfile Profile { get; set; } = default!;
    [Parameter, EditorRequired] public string FirstColor { get; set; } = default!;
    [Parameter, EditorRequired] public string SecondColor { get; set; } = default!;

    /// <summary>The column the metric names are written in; a longer name is cut.</summary>
    [Parameter] public int MetricNamesWidthPx { get; set; } = DefaultMetricNamesWidthPx;

    protected ChartOptions Options { get; private set; } = new();

    protected string ChartHeight { get; private set; } = "";

    private readonly ReferenceCached<(AsymmetryProfile Profile, string First, string Second, int NamesWidth), ChartOptions> _options = new();

    protected override void OnParametersSet()
    {
        Options = _options.Get(
            (Profile, FirstColor, SecondColor, MetricNamesWidthPx), built => Build(built.Profile, built.First, built.Second, built.NamesWidth));
        ChartHeight = CssPx.Of(HeightPx(Profile.Rows.Count));
    }

    internal static int HeightPx(int rows) => ChromePx + rows * RowPitchPx;

    internal static ChartOptions Build(
        AsymmetryProfile profile, string firstColor, string secondColor, int metricNamesWidthPx = DefaultMetricNamesWidthPx) => new()
        {
            Tooltip = new TooltipOption { Formatter = ChartCallbacks.TitledLines },
            Title = new TitleOption[]
        {
            SideTitle($"← {profile.SecondName} more", secondColor, left: metricNamesWidthPx),
            SideTitle($"{profile.FirstName} more →", firstColor, right: GridRightPx),
        },
            Grid = new GridOption { Left = metricNamesWidthPx, Right = GridRightPx, Top = GridTopPx, Bottom = GridBottomPx },
            YAxis = new YAxisCategoryOption
            {
                Data = [.. profile.Rows.Select(row => (CategoryAxisDataItemOption?)NameOf(row))],
                Inverse = true,
                AxisTick = new CategoryAxisTickOption { Show = false },
                AxisLine = new AxisLineOption { Show = false },
                AxisLabel = new CategoryAxisLabelOption
                {
                    Color = ChartNeutrals.Label,
                    Width = metricNamesWidthPx - MetricNameGapPx,
                    Overflow = "truncate",
                    Ellipsis = "…",
                },
            },
            XAxis = new XAxisValueOption
            {
                Min = -AxisDoublings,
                Max = AxisDoublings,
                Interval = 1,
                AxisLabel = new ValueAxisLabelOption { Color = ChartNeutrals.AxisLabel, Formatter = ChartCallbacks.DoublingsTick },
                SplitLine = EChartAxisStyle.SplitLine(),
            },
            Series = new BarSeriesOption
            {
                BarWidth = BarWidthPx,
                Data = [.. profile.Rows.Select(row => (BarSeriesOptionDataItem?)Bar(row, profile, row.TowardFirst ? firstColor : secondColor))],
                MarkLine = new MarkLineOption
                {
                    Silent = true,
                    Z = EvenLineZ,
                    Symbol = "none",
                    LineStyle = new LineStyleOption { Color = ChartNeutrals.Mark, Type = "solid", Width = 1 },
                    Label = new SeriesLineLabelOption { Show = false },
                    Data = [new MarkLine1DDataItemOption { XAxis = 0 }],
                },
                MarkPoint = new MarkPointOption
                {
                    Silent = true,
                    Animation = false,
                    SymbolSize = [TornEndWidthPx, TornEndHeightPx],
                    ItemStyle = new StaticItemStyleOption { Color = ChartNeutrals.Background },
                    Label = new SeriesLabelOption { Show = false },
                    Data = [.. TornEnds(profile)],
                },
            },
        };

    private static IEnumerable<MarkPointDataItemOption?> TornEnds(AsymmetryProfile profile) =>
        profile.Rows
            .Select((row, index) => (Row: row, Index: index))
            .Where(item => item.Row.IsCutAt(AxisDoublings))
            .Select(item => (MarkPointDataItemOption?)new MarkPointDataItemOption
            {
                Coord = [item.Row.TowardFirst ? AxisDoublings : -AxisDoublings, item.Index],
                Symbol = item.Row.TowardFirst ? TornRightEnd : TornLeftEnd,
                SymbolOffset = new NumberOrString?[] { (item.Row.TowardFirst ? -1 : 1) * TornEndWidthPx / 2.0, 0 },
            });

    private static string NameOf(AsymmetryRow row) => row.Note is { } note ? $"{row.Label} ({note})" : row.Label;

    // The tooltip: the metric, each side's number, then the table's own "×".
    private static BarDataItemOption Bar(AsymmetryRow row, AsymmetryProfile profile, string color)
    {
        if (row.IsEven)
            return EvenBar(row, profile);

        double reach = row.Reach(AxisDoublings);
        bool numberInside = Math.Abs(reach) >= NumberInsideFromDoublings;
        return new()
        {
            Value = Math.Round(reach, 3, MidpointRounding.ToEven),
            AdditionalProperties = { [ChartCallbacks.TooltipLinesField] = EChartsValue.From(TooltipLines(row, profile)) },
            ItemStyle = new StaticBarItemStyleOption { Color = color, BorderRadius = BarRadiusPx },
            Label = new BarLabelOption
            {
                Show = true,
                Position = (row.TowardFirst, numberInside) switch
                {
                    (true, false) => "right",
                    (true, true) => "insideRight",
                    (false, false) => "left",
                    (false, true) => "insideLeft",
                },
                Color = numberInside ? ChartNeutrals.Background : ChartNeutrals.AxisLabel,
                Distance = row.IsCutAt(AxisDoublings) ? TornEndLabelGapPx : EChartsLabelDistancePx,
                FontSize = TimesFontSize,
                Formatter = row.TimesMore,
            },
        };
    }

    // No bar to take a side: the number sits on the 1× line itself.
    private static BarDataItemOption EvenBar(AsymmetryRow row, AsymmetryProfile profile) => new()
    {
        Value = 0,
        AdditionalProperties = { [ChartCallbacks.TooltipLinesField] = EChartsValue.From(TooltipLines(row, profile)) },
        Label = new BarLabelOption
        {
            Show = true,
            Position = "inside",
            Color = ChartNeutrals.Mark,
            BackgroundColor = ChartNeutrals.Background,
            Padding = EvenLabelPaddingPx,
            FontSize = TimesFontSize,
            Formatter = row.TimesMore,
        },
    };

    internal static string[] TooltipLines(AsymmetryRow row, AsymmetryProfile profile) =>
    [
        NameOf(row),
        $"{profile.FirstName}: {row.FirstValue}",
        $"{profile.SecondName}: {row.SecondValue}",
        row.RatioText,
    ];

    private static TitleOption SideTitle(string text, string color, int? left = null, int? right = null) => new()
    {
        Text = text,
        Left = left,
        Right = right,
        Top = 0,
        TextStyle = new TitleTextStyleOption { Color = color, FontSize = SideTitleFontSize, FontWeight = 500 },
    };
}
