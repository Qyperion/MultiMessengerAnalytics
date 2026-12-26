using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Utilities;

namespace MultiMessengerAnalytics.Application.Components.Visual;

public class TrendGroupingBarComponent<TGrouping> : ComponentBase where TGrouping : struct, Enum
{
    private static readonly string SeriesPointsHint =
        $"A step is unavailable when it would draw more than {NumberFormat.Integer(StatisticsDisplayConstants.Activity.MaxChartPoints)} " +
        "points: a chart that dense renders very slowly and can crash.";

    /// <summary>Why a step is unavailable, where the tab limits more than the points of one series.</summary>
    [Parameter] public string? DisabledHint { get; set; }

    protected string DisabledGroupingsHint => DisabledHint ?? SeriesPointsHint;

    [Parameter] public TGrouping Value { get; set; }

    [Parameter] public EventCallback<TGrouping> ValueChanged { get; set; }

    [Parameter] public IReadOnlyList<TGrouping> Groupings { get; set; } = Enum.GetValues<TGrouping>();

    [Parameter] public Func<TGrouping, bool>? IsDisabled { get; set; }

    protected bool IsGroupingDisabled(TGrouping grouping) => IsDisabled?.Invoke(grouping) == true;

    protected bool AnyGroupingDisabled => Groupings.Any(IsGroupingDisabled);
}
