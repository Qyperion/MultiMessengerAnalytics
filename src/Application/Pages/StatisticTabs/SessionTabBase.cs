using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Conversations;

namespace MultiMessengerAnalytics.Application.Pages.StatisticTabs;

public abstract class SessionTabBase : StatisticsTabBase
{
    protected DialogSessionStatistics SessionStatistics => Statistics.SessionStatistics;
}
