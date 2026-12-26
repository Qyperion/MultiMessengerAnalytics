using ApexCharts;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;

using static MultiMessengerAnalytics.Application.Charting.ApexChartOptionsFactory;

namespace MultiMessengerAnalytics.Application.Pages.Global.Tabs;

public class GlobalAggregatesTimeTabComponent : GlobalAggregatesTabBase
{
    protected override string ScopeIntro => IsGroup
        ? "Me = my messages across all groups · Other members = every other member merged."
        : base.ScopeIntro;

    // A heatmap has no legend to turn "All" on in, so where the line charts hide it the heatmaps leave its row out.
    private IEnumerable<GlobalScopeView> RowScopes => Scopes.Where(scope => !StartsHidden(scope.Name));

    protected IReadOnlyList<ScopeSeries> HourSeries => GetOrCompute(nameof(HourSeries), () => RowScopes
        .Select(scope => new ScopeSeries(scope.Name, Enumerable.Range(0, HourWeekdayGrid.HourBins)
            .Select(hour => new DateViewModel { Name = ClockFormat.HourOfDay(hour), Value = scope.Scope.HourCounts[hour] })
            .ToList()))
        .ToList());

    protected IReadOnlyList<ScopeSeries> WeekdaySeries => GetOrCompute(nameof(WeekdaySeries), () => RowScopes
        .Select(scope => new ScopeSeries(scope.Name, WeekdayLabel.MondayFirst
            .Select(day => new DateViewModel { Name = WeekdayLabel.Full(day), Value = scope.Scope.WeekdayCounts[(int)day] })
            .ToList()))
        .ToList());

    protected IReadOnlyList<ScopeSeries> HourWeekdaySeries => GetOrCompute(nameof(HourWeekdaySeries), () =>
        WeekdayLabel.HeatmapRows
            .Select(day => new ScopeSeries(WeekdayLabel.Short(day), Enumerable.Range(0, HourWeekdayGrid.HourBins)
                .Select(hour => new DateViewModel { Name = ClockFormat.HourOfDay(hour), Value = Result.All.HourWeekdayCounts[HourWeekdayGrid.IndexOf(day, hour)] })
                .ToList()))
            .ToList());

    protected bool HasTimeProfile => Result.All.MessagesCount > 0;

    // Me is a small part of the rest, in groups a few percent: on one scale its row would read as empty.
    protected readonly ApexChartOptions<DateViewModel> HourHeatmapOptions = CreateHeatmapOptions<DateViewModel>(rowsOnOwnScale: true);
    protected readonly ApexChartOptions<DateViewModel> WeekdayHeatmapOptions = CreateHeatmapOptions<DateViewModel>(rowsOnOwnScale: true);
    protected readonly ApexChartOptions<DateViewModel> HourWeekdayHeatmapOptions = CreateHeatmapOptions<DateViewModel>();
}
