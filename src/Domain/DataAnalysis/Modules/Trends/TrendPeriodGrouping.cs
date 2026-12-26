using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;

/// <summary>
/// Deliberately coarser than <see cref="ActivityChartGrouping"/>: sub-monthly buckets add noise to long-run drift.
/// </summary>
public enum TrendPeriodGrouping
{
    Month,
    Quarter,
    Year,
}
