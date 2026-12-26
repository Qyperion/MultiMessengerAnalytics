using ApexCharts;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models;

using static MultiMessengerAnalytics.Application.Charting.ApexChartOptionsFactory;

namespace MultiMessengerAnalytics.Application.Components.Charts;

public class ActivityStripsChartComponent : ComponentBase
{
    /// <summary>Kept by the caller between renders: a new one redraws the chart.</summary>
    [Parameter, EditorRequired] public ActivityStrips Strips { get; set; } = default!;

    protected ApexChartOptions<ActivityStripCell> Options { get; private set; } = new();

    protected int ChartHeightPx { get; private set; }

    /// <summary>ApexCharts stacks a heatmap's series from the bottom up.</summary>
    protected IReadOnlyList<ActivityStripRow> RowsBottomUp { get; private set; } = [];

    private ActivityStrips? _drawn;

    protected override void OnParametersSet()
    {
        if (ReferenceEquals(_drawn, Strips))
            return;

        _drawn = Strips;
        RowsBottomUp = [.. Strips.Rows.Reverse()];
        ChartHeightPx = ActivityStripsHeight(Strips.Rows.Count);
        Options = FitNameAxis(
            CreateActivityStripsOptions<ActivityStripCell>(Strips), Strips.Rows.Select(row => row.Name), TimelineRowNameMaxChars);
    }
}
