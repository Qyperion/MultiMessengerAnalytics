using ApexCharts;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;

using static MultiMessengerAnalytics.Application.Charting.ApexChartOptionsFactory;

namespace MultiMessengerAnalytics.Application.Pages.StatisticTabs;

/// <summary>What a chat's messages or a channel's posts were made of, period by period.</summary>
public class CompositionTrendCardComponent : ComponentBase
{
    [Parameter, EditorRequired] public string Title { get; set; } = string.Empty;

    /// <summary>What one item of the chart is, in the singular: "message", "post".</summary>
    [Parameter, EditorRequired] public string Unit { get; set; } = string.Empty;

    /// <summary>The buckets of the priority sentence, in lower case and in the order an item takes the first that
    /// fits.</summary>
    [Parameter, EditorRequired] public IReadOnlyList<string> Buckets { get; set; } = [];

    [Parameter] public CompositionDisplayMode Mode { get; set; }

    [Parameter] public EventCallback<CompositionDisplayMode> ModeChanged { get; set; }

    [Parameter] public TrendPeriodGrouping Grouping { get; set; }

    [Parameter, EditorRequired] public IReadOnlyList<CompositionSeries> Series { get; set; } = [];

    // Set by the caller on every render.
    [Parameter, EditorRequired] public ApexChartOptions<TrendChartPoint> Options { get; set; } = default!;

    /// <summary>Each period's volume, which a strip under the shares shows; null keeps the shares without one.</summary>
    [Parameter] public IReadOnlyList<PeriodVolume>? Volumes { get; set; }

    /// <summary>The marks <see cref="Options"/> carry.</summary>
    [Parameter, EditorRequired] public PartialPeriodMarks PartialPeriods { get; set; } = PartialPeriodMarks.None;

    [Parameter] public string? CursorGroup { get; set; }

    protected string ChartKey => $"comp-{Grouping}-{Mode}";

    protected string Priority => string.Join(" → ", Buckets);

    protected ActivityChartGrouping Granularity => ToActivityGrouping(Grouping);
}
