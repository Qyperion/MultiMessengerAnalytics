using MultiMessengerAnalytics.Domain.DataAnalysis.Core;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;

internal static class TrendPeriods
{
    public static PeriodGrouping ToPeriod(TrendPeriodGrouping grouping) => grouping switch
    {
        TrendPeriodGrouping.Month => PeriodGrouping.Month,
        TrendPeriodGrouping.Quarter => PeriodGrouping.Quarter,
        TrendPeriodGrouping.Year => PeriodGrouping.Year,
        _ => throw new ArgumentOutOfRangeException(nameof(grouping)),
    };
}
