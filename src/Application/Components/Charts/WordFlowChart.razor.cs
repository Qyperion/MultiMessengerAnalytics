using BlazorECharts.Options;
using BlazorECharts.Values;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;

using System.Globalization;

namespace MultiMessengerAnalytics.Application.Components.Charts;

/// <summary>Years across, places down: a word is a labeled plaque in each year whose top it is in, and a word in two
/// years or more is a line of its own color through them. Each word is its own line series, so hovering one lights
/// its whole path.</summary>
public class WordFlowChartComponent : ComponentBase
{
    private const int GridLeftPx = 50;
    private const int GridRightPx = 70;
    private const int GridTopPx = 16;
    private const int GridBottomPx = 30;
    private const int PlacePitchPx = 52;

    // About the plot's width at 1920×1080, the narrowest supported screen: past ~14 years the plaques narrow so their
    // years still stand apart, and a wider screen only spaces them further.
    private const int NarrowestPlotWidthPx = 1440;

    private const int PlaqueWidthPx = 104;
    private const int PlaqueHeightPx = 26;
    private const double PlaqueShareOfYear = 0.8;
    private const int PlaqueLabelPaddingPx = 8;

    // Ticks start at the axis minimum half a place above #1, so a half step is what puts one on every place.
    private const double HalfPlace = 0.5;

    private const int PathWidthPx = 5;
    private const double PathOpacity = 0.55;

    private const string SingleYearFill = ChartNeutrals.MutedMark;
    private const string SingleYearLabel = ChartNeutrals.MutedMarkLabel;
    private const string RecurringLabel = BarLabel.Light;

    [Parameter, EditorRequired] public WordFlow Flow { get; set; } = default!;
    [Parameter, EditorRequired] public string EmptyText { get; set; } = default!;

    protected ChartOptions? Options { get; private set; }

    protected string ChartHeight { get; private set; } = "0px";

    private readonly ReferenceCached<WordFlow, ChartOptions?> _options = new();

    // The tab passes a new flow only for new statistics, another member or the common-words switch.
    protected override void OnParametersSet()
    {
        Options = _options.Get(Flow, flow => flow.HasWords ? Build(flow) : null);
        ChartHeight = CssPx.Of(GridTopPx + GridBottomPx + Flow.Depth * PlacePitchPx);
    }

    private static ChartOptions Build(WordFlow flow)
    {
        var years = flow.Years.Select(year => year.ToString(CultureInfo.InvariantCulture)).ToArray();
        int plaqueWidth = (int)Math.Min(PlaqueWidthPx, NarrowestPlotWidthPx / (double)years.Length * PlaqueShareOfYear);
        return new ChartOptions
        {
            Tooltip = new TooltipOption { Trigger = "item", Formatter = ChartCallbacks.WordPlace },
            Grid = new GridOption { Left = GridLeftPx, Right = GridRightPx, Top = GridTopPx, Bottom = GridBottomPx },
            XAxis = new XAxisCategoryOption
            {
                Data = [.. years.Select(year => (CategoryAxisDataItemOption?)year)],
                AxisTick = new CategoryAxisTickOption { Show = false },
                AxisLine = EChartAxisStyle.Line(),
                AxisLabel = new CategoryAxisLabelOption { Color = ChartNeutrals.Label, FontSize = 13 },
            },
            YAxis = new YAxisValueOption
            {
                Inverse = true,
                Min = HalfPlace,
                Max = flow.Depth + HalfPlace,
                Interval = HalfPlace,
                AxisLine = new AxisLineOption { Show = false },
                SplitLine = new SplitLineOption { Show = false },
                AxisLabel = new ValueAxisLabelOption { Color = ChartNeutrals.SecondaryLabel, Formatter = ChartCallbacks.PlaceTick },
            },
            Series = [.. flow.Paths.Select(path => (SeriesOption)Path(path, years, plaqueWidth))],
        };
    }

    // A point is [year, place, count]; a year the word is not in is a null, which breaks its line there.
    private static LineSeriesOption Path(WordFlowPath path, string[] years, int plaqueWidth)
    {
        var fill = path.Color ?? SingleYearFill;
        return new LineSeriesOption
        {
            Name = path.Word,
            ConnectNulls = false,
            Smooth = 0.3,
            Symbol = "roundRect",
            SymbolSize = [plaqueWidth, PlaqueHeightPx],
            Z = path.Color is null ? 2 : 3,
            LineStyle = new LineStyleOption { Width = PathWidthPx, Color = fill, Opacity = PathOpacity },
            ItemStyle = new ItemStyleOption { Color = fill },
            Label = new SeriesLabelOption
            {
                Show = true,
                Position = "inside",
                Formatter = "{a}",
                Color = path.Color is null ? SingleYearLabel : RecurringLabel,
                FontSize = 12,
                Width = plaqueWidth - PlaqueLabelPaddingPx,
                Overflow = "truncate",
                Ellipsis = "…",
            },
            Emphasis = new LineSeriesOptionEmphasis { Focus = "series" },
            Data =
            [
                .. path.Places.Select((place, index) => place is null
                    ? null
                    : (LineSeriesOptionDataItem?)new OptionDataValue?[] { years[index], place.Rank, place.Count }),
            ],
        };
    }
}
