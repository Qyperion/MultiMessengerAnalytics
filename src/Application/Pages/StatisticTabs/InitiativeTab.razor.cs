using ApexCharts;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Components;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;

using static MultiMessengerAnalytics.Application.Charting.ApexChartOptionsFactory;

namespace MultiMessengerAnalytics.Application.Pages.StatisticTabs;

public class InitiativeTabComponent : StatisticsTabBase
{
    protected InitiativeStatistics InitiativeStatistics => Statistics.InitiativeStatistics;

    protected string TotalInitiativesCaption => NumberFormat.Quantity(InitiativeStatistics.TotalInitiatives, "initiative");

    protected IReadOnlyList<InitiativeViewModel> InitiativeViewModels =>
        GetOrCompute(nameof(InitiativeViewModels), GetInitiativeViewModels);

    protected ApexChartOptions<InitiativeViewModel> InitiativeChartOptions { get; } =
        CreateCircularChartOptions<InitiativeViewModel>(donutTotalLabel: "Initiatives");

    /// <summary>Trends draws the share by month, quarter or year; a single month has no trend to point at.</summary>
    protected bool HasInitiativeTrend => Trends.Initiative[TrendPeriodGrouping.Month].Count(month => month.Total > 0) > 1;

    /// <summary>Null outside a conversation's statistics page.</summary>
    [CascadingParameter(Name = CascadeNames.StatTabLinks)]
    public StatTabLinks? TabLinks { get; set; }

    protected StatTabLink? InitiativeTrendLink =>
        TabLinks?.To(DialogStatTabKeys.TrendsTabKey, DialogStatTabKeys.RelationshipTrendsTabKey);

    protected override void OnParametersSet()
    {
        base.OnParametersSet();

        InitiativeChartOptions.Colors = [.. InitiativeViewModels.Select(viewModel => viewModel.Color)];
    }

    private List<InitiativeViewModel> GetInitiativeViewModels()
    {
        var colorMap = GetUserColorMap();
        var members = InMemberOrder(InitiativeStatistics.UsersResults.Where(r => r.InitiativesCount > 0), r => r.UserId)
            .Select(r => new InitiativeViewModel
            {
                UserId = r.UserId,
                Username = MemberDisplayName.OfResult(r.Username, r.UserId),
                InitiativesCount = r.InitiativesCount,
                PercentageText = NumberFormat.PercentValue(r.InitiativesPercentage),
            })
            .ToList();

        var viewModels = IsGroup ? FoldGroupInitiatives(members) : members;
        var colors = UserColorsPalette.ShownMemberColors(colorMap, [.. viewModels.Select(v => v.UserId)]);
        for (int i = 0; i < viewModels.Count; i++)
            viewModels[i].Color = colors[i];
        return viewModels;
    }

    /// <summary>The Others share comes from the tail's initiatives, not from summing rounded percentages.</summary>
    private List<InitiativeViewModel> FoldGroupInitiatives(List<InitiativeViewModel> members)
    {
        var (top, tail) = GroupPresentationContext.SplitTopK([.. members.OrderByDescending(v => v.InitiativesCount)], TopK);
        if (tail.Count == 0)
            return [.. top];

        int tailInitiatives = tail.Sum(v => v.InitiativesCount);
        double tailPercentage = InitiativeStatistics.TotalInitiatives > 0
            ? 100.0 * tailInitiatives / InitiativeStatistics.TotalInitiatives
            : 0;

        return
        [
            .. top,
            new InitiativeViewModel
            {
                UserId = null,
                Username = GroupPresentationContext.OthersLabel(tail.Count),
                InitiativesCount = tailInitiatives,
                PercentageText = NumberFormat.PercentValue(tailPercentage),
            },
        ];
    }
}

public class InitiativeViewModel
{
    /// <summary>Null for a group's folded "Others" row.</summary>
    public required string? UserId { get; set; }
    public required string Username { get; set; }
    public int InitiativesCount { get; set; }
    public required string PercentageText { get; set; }
    public string? Color { get; set; }
}
