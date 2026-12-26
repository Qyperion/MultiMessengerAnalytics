using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Pages.StatisticTabs;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.StatisticTabs;

public class TopKSettingTests
{
    [Theory]
    [InlineData(5, 5, 10)]
    [InlineData(10, 10, 5)]
    [InlineData(25, 15, 0)]   // top-K ≥ member count → nothing to fold
    [InlineData(100, 15, 0)]  // clamped down to 25 → still no fold
    [InlineData(2, 3, 12)]    // clamped up to the 3-member minimum
    public void GroupBreakdown_FoldsAtTheConfiguredTopK(int groupTopMembers, int expectedNamed, int expectedTail)
    {
        // Arrange
        var tab = new TopKTab(Analyses.Group(15), groupTopMembers);

        // Act
        var breakdown = tab.MessagesBreakdown();

        // Assert
        breakdown.NamedRows.Should().HaveCount(expectedNamed);
        breakdown.TailRows.Should().HaveCount(expectedTail);
        breakdown.Rows.Any(row => row.IsOthers).Should().Be(expectedTail > 0);
    }

    [Fact]
    public void GroupBreakdown_WithDefaultSettings_KeepsTheDefaultTopK()
    {
        // Arrange & Act
        var tab = new TopKTab(Analyses.Group(15), groupTopMembers: null);

        // Assert
        tab.ResolvedTopK.Should().Be(GroupPresentationContext.DefaultTopK);
        tab.MessagesBreakdown().NamedRows.Should().HaveCount(GroupPresentationContext.DefaultTopK);
    }

    [Theory]
    [InlineData(3)]
    [InlineData(10)]
    [InlineData(25)]
    public void PrivateDialog_NeverFolds_RegardlessOfTopK(int groupTopMembers)
    {
        // Arrange
        var tab = new TopKTab(Analyses.Private(), groupTopMembers);

        // Act
        var breakdown = tab.MessagesBreakdown();

        // Assert
        breakdown.Rows.Should().OnlyContain(row => !row.IsOthers);
        breakdown.TailRows.Should().BeEmpty();
        breakdown.NamedRows.Should().HaveCountLessThanOrEqualTo(2);
    }

    [Theory]
    [InlineData(4, "all 4 members")]
    [InlineData(15, "the 10 most active members")]
    public void ChartedMembers_AreCountedInTheGroup_NotInTheSetting(int membersCount, string expected)
    {
        // Act
        var tab = new TopKTab(Analyses.Group(membersCount), groupTopMembers: 10);

        // Assert
        tab.Charted.InSentence.Should().Be(expected);
        tab.Charted.Shown.Should().Be(tab.DrawnMembersCount);
    }

    private sealed class TopKTab : StatisticsTabBase
    {
        public TopKTab(DialogAnalysisResult stats, int? groupTopMembers)
        {
            Statistics = stats;
            AppState = groupTopMembers is int topMembers
                ? new ScopedAppState { StatisticsSettings = new StatisticsSettings { GroupTopMembers = topMembers } }
                : new ScopedAppState();
        }

        public int ResolvedTopK => TopK;

        public ChartedMembers Charted => ChartedMembers;

        public int DrawnMembersCount => TopMembersByMessages().Count;

        public GroupBreakdown MessagesBreakdown() => BuildBreakdown(
            "messages",
            user => user.CountStatistics.MessagesCount,
            [new BreakdownColumn("Messages", members => members.Sum(member => member.CountStatistics.MessagesCount).ToString(CultureInfo.InvariantCulture))]);
    }
}
