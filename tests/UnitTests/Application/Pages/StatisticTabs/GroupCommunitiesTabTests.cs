using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Pages.StatisticTabs;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.StatisticTabs;

public class GroupCommunitiesTabTests
{
    [Fact]
    public void RichGroup_ProjectsCommunitiesMutualPairsAndBridges()
    {
        // Arrange & Act
        var tab = BuildTab(Analyses.Group(14, mentions: true));

        // Assert
        tab.HasReplies.Should().BeTrue();

        tab.CommunityCards.Should().NotBeEmpty();
        tab.CommunityCards.Should().OnlyContain(community => community.Members.Count >= 2);
        tab.CommunityCards.Should().OnlyContain(community => community.Members.All(member => !string.IsNullOrEmpty(member.Color)));
        tab.CommunityCards.Select(community => community.Members.Count).Should().BeInDescendingOrder();
        tab.CommunityCards.Select(community => (community.InternalReplyCount, community.OutsideReplyCount)).Should().Equal(
            tab.Statistics.NetworkStructure.Communities.Select(community => (community.InternalReplyCount, community.OutsideReplyCount)));

        tab.Pairs.Should().NotBeEmpty();
        tab.Pairs.Should().HaveCountLessThanOrEqualTo(15);
        tab.Pairs.Select(pair => pair.Total).Should().BeInDescendingOrder();
        tab.Pairs.Should().OnlyContain(pair => pair.IsMutual == (pair.Reciprocity >= 0.5));

        tab.Bridges.NamedRows.Select(row => row.BarValue).Should().BeInDescendingOrder();
        tab.Bridges.NamedRows.Should().OnlyContain(row => row.BarValue > 0);
        tab.Bridges.ColumnHintAt(0).Should().Be(MetricHelp.Hint(MetricKey.Betweenness));
    }

    [Fact]
    public void GroupWithoutReplies_RendersEmptyStructure()
    {
        // Arrange & Act
        var tab = BuildTab(BuildChattyGroupWithoutReplies(userCount: 6));

        // Assert
        tab.HasReplies.Should().BeFalse();
        tab.CommunityCards.Should().BeEmpty();
        tab.Pairs.Should().BeEmpty();
        tab.Unconnected.Should().HaveCount(6);
    }

    [Fact]
    public void DegenerateGroup_HasNothingToShow()
    {
        // Arrange & Act
        var tab = BuildTab(Analyses.DegenerateGroup());

        // Assert
        tab.HasReplies.Should().BeFalse();
        tab.CommunityCards.Should().BeEmpty();
        tab.Unconnected.Should().BeEmpty();
        tab.Pairs.Should().BeEmpty();
    }

    private static TestTab BuildTab(DialogAnalysisResult stats) => new(stats);

    private static DialogAnalysisResult BuildChattyGroupWithoutReplies(int userCount)
    {
        var users = Enumerable.Range(1, userCount)
            .Select(i => new User { Id = $"u{i}", FirstName = $"User{i}", Username = $"user{i}" })
            .ToList();

        var date = new DateTime(2025, 3, 1, 9, 0, 0, DateTimeKind.Utc);
        var messages = new List<Message>();
        int id = 1;
        for (int round = 0; round < 3; round++)
            foreach (var user in users)
                messages.Add(new Message
                {
                    MessageId = $"m{id++}",
                    FromId = user.Id,
                    Date = date = date.AddMinutes(1),
                    Text = "hello everyone",
                });

        return new DialogAnalysisResult("g", "Group", messages, users, new StatisticsConfiguration(), DialogKind.Group);
    }

    private sealed class TestTab : GroupCommunitiesTabComponent
    {
        public TestTab(DialogAnalysisResult stats)
        {
            AppState = new ScopedAppState();
            Statistics = stats;
        }

        public bool HasReplies => HasReplyEdges;
        public IReadOnlyList<CommunityCard> CommunityCards => Communities;
        public IReadOnlyList<MemberChip> Unconnected => UnconnectedMembers;
        public IReadOnlyList<ReciprocityPairRow> Pairs => MutualPairs;
        public GroupBreakdown Bridges => BridgesBreakdown;
    }
}
