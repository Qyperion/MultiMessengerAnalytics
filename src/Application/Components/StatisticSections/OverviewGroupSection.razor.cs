using ApexCharts;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;

namespace MultiMessengerAnalytics.Application.Components.StatisticSections;

public class OverviewGroupSectionComponent : ComponentBase
{
    /// <summary>Null hides the owner's row: the owner wrote too little in the shown statistics, or nothing.</summary>
    [Parameter] public OwnerInGroup? Owner { get; set; }

    [Parameter, EditorRequired] public ApexChartOptions<LeaderboardRow> TopContributorsChartOptions { get; set; } = default!;
    [Parameter, EditorRequired] public int TopContributorsChartHeight { get; set; }
    [Parameter, EditorRequired] public IReadOnlyList<LeaderboardRow> TopContributors { get; set; } = default!;
    [Parameter, EditorRequired] public Func<LeaderboardRow, string> TopContributorColor { get; set; } = default!;
    [Parameter, EditorRequired] public IReadOnlyList<LeaderboardRow> Leaderboard { get; set; } = default!;
    [Parameter, EditorRequired] public int LeaderboardLimit { get; set; }

    protected static string AverageLengthHint => MetricHelp.Hint(MetricKey.AverageMessageLength);

    protected static string LengthText(LeaderboardRow row) =>
        row.MeanMessageLength is { } length ? NumberFormat.Average(length) : Placeholder.Missing;
}
