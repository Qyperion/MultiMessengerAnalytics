using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;

namespace MultiMessengerAnalytics.Application.Extensions;

public static class ActivitySeriesExtensions
{
    extension(ActivitySeries series)
    {
        public ChartSeries ToChartSeries(ActivityChartGrouping grouping) =>
            new(series.SeriesName, series.UserId, series.Points.ToChartPoints(grouping));
    }

    extension(IReadOnlyList<ActivityPoint> points)
    {
        public IReadOnlyList<ChartPoint> ToChartPoints(ActivityChartGrouping grouping) =>
            points.Select(point => new ChartPoint { X = PeriodLabel.Format(point.PeriodStart, grouping), Y = point.Value }).ToList();
    }
}
