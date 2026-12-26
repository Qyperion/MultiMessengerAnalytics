using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;

namespace MultiMessengerAnalytics.Application.Extensions;

/// <summary>A series name is <c>User.FullName</c>, which is the raw id for a name-less account.</summary>
public static class SeriesDisplayNameExtensions
{
    extension(ChartSeries series)
    {
        public string DisplayName => MemberDisplayName.Of(series.SeriesName, series.UserId);
    }

    extension(TrendSeries series)
    {
        public string DisplayName => MemberDisplayName.Of(series.SeriesName, series.UserId);
    }
}
