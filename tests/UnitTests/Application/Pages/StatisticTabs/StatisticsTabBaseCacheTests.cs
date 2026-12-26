using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Pages.StatisticTabs;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.StatisticTabs;

public class StatisticsTabBaseCacheTests
{
    [Fact]
    public void GetOrCompute_RecomputesWhenStatisticsParameterChanges()
    {
        // Arrange — two distinct dialogs with different message totals.
        var users = MessagesBuilder.Authors();
        var statsA = Analyses.PrivateChat("d", "d", MessagesBuilder.GenerateDialog(10).Build(), users);
        var statsB = Analyses.PrivateChat("d", "d", MessagesBuilder.GenerateDialog(30).Build(), users);

        var tab = new ProbeTab();

        // Act + Assert — first Statistics instance is computed once and then cached.
        tab.SetStatistics(statsA);
        tab.AggregateMessageCount().Should().Be(statsA.UsersStatistics[0].CountStatistics.MessagesCount);
        tab.AggregateMessageCount();
        tab.FactoryInvocations.Should().Be(1);

        // Act + Assert — a new Statistics reference drops the stale cache and recomputes.
        tab.SetStatistics(statsB);
        tab.AggregateMessageCount().Should().Be(statsB.UsersStatistics[0].CountStatistics.MessagesCount);
        tab.FactoryInvocations.Should().Be(2);
    }

    [Fact]
    public void GetOrCompute_KeepsValueWhenStatisticsReferenceUnchanged()
    {
        // Arrange
        var users = MessagesBuilder.Authors();
        var stats = Analyses.PrivateChat("d", "d", MessagesBuilder.GenerateDialog(10).Build(), users);

        var tab = new ProbeTab();
        tab.SetStatistics(stats);
        tab.AggregateMessageCount();

        tab.SetStatistics(stats);

        // Act
        tab.AggregateMessageCount();

        // Assert
        tab.FactoryInvocations.Should().Be(1);
    }

    private sealed class ProbeTab : StatisticsTabBase
    {
        public ProbeTab() => AppState = new ScopedAppState();

        public int FactoryInvocations { get; private set; }

        public void SetStatistics(DialogAnalysisResult statistics)
        {
            Statistics = statistics;
            OnParametersSet();
        }

        public int AggregateMessageCount() =>
            GetOrCompute(nameof(AggregateMessageCount), () =>
            {
                FactoryInvocations++;
                return AllUsersStatistics.CountStatistics.MessagesCount;
            });
    }
}
