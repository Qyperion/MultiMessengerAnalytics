using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Extensions;

public class InteractionNetworkStatisticsExtensionsTests
{
    [Fact]
    public void EveryCounter_ReadsItsOwnDirectionForTheMember()
    {
        // Arrange
        var analysis = Analyses.Group(14, mentions: true, reactors: true);
        var network = analysis.InteractionNetwork;
        var members = analysis.UsersStatistics.Where(stats => stats.User is not null).ToList();

        // Act & Assert
        members.Should().Contain(member => network.RepliesReceivedBy(member) > 0);
        members.Should().Contain(member => network.MentionsReceivedBy(member) > 0);
        members.Should().Contain(member => network.ReactionsReceivedBy(member) > 0);
        foreach (var member in members)
        {
            var id = member.MemberId;
            network.RepliesSentBy(member).Should().Be(network.RepliesSentByUserId[id]);
            network.RepliesReceivedBy(member).Should().Be(network.RepliesReceivedByUserId[id]);
            network.MentionsSentBy(member).Should().Be(network.MentionsSentByUserId[id]);
            network.MentionsReceivedBy(member).Should().Be(network.MentionsReceivedByUserId[id]);
            network.ReactionsGivenBy(member).Should().Be(network.ReactionsGivenByUserId[id]);
            network.ReactionsReceivedBy(member).Should().Be(network.ReactionsReceivedAttributedByUserId[id]);
        }
    }
}
