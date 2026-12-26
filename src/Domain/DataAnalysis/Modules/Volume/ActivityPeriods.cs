using MultiMessengerAnalytics.Domain.DataAnalysis.Core;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;

internal static class ActivityPeriods
{
    public static PeriodGrouping ToPeriod(ActivityChartGrouping grouping) => grouping switch
    {
        ActivityChartGrouping.Day => PeriodGrouping.Day,
        ActivityChartGrouping.Week => PeriodGrouping.Week,
        ActivityChartGrouping.Month => PeriodGrouping.Month,
        ActivityChartGrouping.Quarter => PeriodGrouping.Quarter,
        ActivityChartGrouping.Year => PeriodGrouping.Year,
        _ => throw new ArgumentOutOfRangeException(nameof(grouping)),
    };
}
