using ApexCharts;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;

using static MultiMessengerAnalytics.Application.Charting.ApexChartOptionsFactory;

namespace MultiMessengerAnalytics.Application.Components.Charts;

/// <summary>Each contributor's bar, biggest first, under the line of their running share of the whole, with a mark
/// where that line reaches <see cref="Pareto.MajorityShare"/>.</summary>
public class ParetoChartComponent : ComponentBase
{
    public const int ChartHeightPx = 430;

    public const string CumulativeSeriesName = "Cumulative share";

    /// <summary>Kept by the caller between renders: a new one redraws the chart.</summary>
    [Parameter, EditorRequired] public Pareto Pareto { get; set; } = Pareto.Empty;

    /// <summary>What a bar measures, for the left axis and the tooltip: "Messages".</summary>
    [Parameter, EditorRequired] public string ValueName { get; set; } = string.Empty;

    /// <summary>Names the level the line reaches: how many contributors make the majority share.</summary>
    [Parameter, EditorRequired] public string MajorityLabel { get; set; } = string.Empty;

    [Parameter, EditorRequired] public string Caption { get; set; } = string.Empty;

    [Parameter, EditorRequired] public string EmptyText { get; set; } = string.Empty;

    protected ApexChartOptions<ParetoBar> Options { get; private set; } = new();

    private readonly ReferenceCached<(Pareto Pareto, string MajorityLabel), ApexChartOptions<ParetoBar>> _options = new();

    protected override void OnParametersSet() => Options = _options.Get((Pareto, MajorityLabel), _ => CreateOptions());

    private ApexChartOptions<ParetoBar> CreateOptions()
    {
        var options = CreateColumnsWithLineOptions<ParetoBar>(
            columnColor: UserColorsPalette.Others,
            lineColor: ParetoPalette.CumulativeLine,
            columnAxisTitle: ValueName,
            lineAxisTitle: $"{CumulativeSeriesName} %",
            columnTooltipJs: ValueWithShareTooltipJs(Pareto.Total),
            lineTooltipJs: PercentLineTooltipJs,
            lineAxisJs: PercentLineAxisJs);
        // Left alone, ApexCharts gives both axes the left one's step count and the share axis ticks at 33 % and 67 %.
        var counts = ValueAxisMath.RoundCountAxis(Pareto.Bars.Max(bar => bar.Value));
        options.Yaxis[0].Min = 0;
        options.Yaxis[0].Max = counts.Max;
        options.Yaxis[0].TickAmount = counts.TickAmount;
        options.Yaxis[0].ForceNiceScale = false;
        options.Yaxis[1].Min = 0;
        options.Yaxis[1].Max = 100;
        options.Yaxis[1].TickAmount = counts.TickAmount;
        // Each bar has its contributor's color, which one legend marker cannot show.
        options.Legend = new Legend { Show = false };
        UseSlantedCategoryLabels(options, Pareto.Bars.Count);
        if (Pareto.MajorityBar is { } reached)
            MarkLineLevel(options, Pareto.MajorityShare, MajorityLabel, reached.Name, reached.CumulativeShare);
        return options;
    }
}
