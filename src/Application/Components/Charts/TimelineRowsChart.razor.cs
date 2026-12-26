using ApexCharts;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Models;

using static MultiMessengerAnalytics.Application.Charting.ApexChartOptionsFactory;

namespace MultiMessengerAnalytics.Application.Components.Charts;

/// <summary>One series holds every bar, each in its own color, so the chart has no legend of its own: the colors
/// <see cref="TimelineRows.Legend"/> names are listed under it.</summary>
public class TimelineRowsChartComponent : ComponentBase
{
    /// <summary>Kept by the caller between renders: a new one redraws the chart.</summary>
    [Parameter, EditorRequired] public TimelineRows Rows { get; set; } = default!;

    protected ApexChartOptions<TimelineRow> Options { get; private set; } = new();

    protected int ChartHeightPx { get; private set; }

    private TimelineRows? _drawn;

    protected override void OnParametersSet()
    {
        if (ReferenceEquals(_drawn, Rows))
            return;

        _drawn = Rows;
        ChartHeightPx = TimelineRowsHeight(Rows.Rows.Count);
        Options = FitNameAxis(
            CreateTimelineRowsOptions<TimelineRow>(Rows.Rows.Select(row => row.TooltipLines)),
            Rows.Rows.Select(row => row.Name), TimelineRowNameMaxChars);
        if (Rows.Rows.Count > 0)
            FitTimelineRowsAxis(Options, Rows.Rows.Min(row => row.From), Rows.Rows.Max(row => row.DrawnTo));
    }

    protected static decimal AxisStart(TimelineRow row) => ChartTime.ExactAxisMs(row.From);

    protected static decimal AxisEnd(TimelineRow row) => ChartTime.ExactAxisMs(row.DrawnTo);
}
