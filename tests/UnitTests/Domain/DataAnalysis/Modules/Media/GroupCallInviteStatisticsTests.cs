using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Media;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Media;

public class GroupCallInviteStatisticsTests
{
    private static readonly DateTime Start = new(2024, 3, 1, 9, 0, 0);

    [Fact]
    public void ByInviter_CountsEachInviter_MostInvitesFirst()
    {
        var invites = new GroupCallInviteStatistics(
        [
            Invite("1", Start, "u1"),
            Invite("2", Start.AddDays(1), "u2"),
            Invite("3", Start.AddDays(2), "u2"),
            Invite("4", Start.AddDays(3), null),
            TestMessages.Text("5", "u1", Start.AddDays(4)),
        ]);

        invites.InvitesCount.Should().Be(4);
        invites.ByInviter.Should().Equal(
            new GroupCallInviter("u2", 2, Start.AddDays(1), Start.AddDays(2)),
            new GroupCallInviter("u1", 1, Start, Start),
            new GroupCallInviter(null, 1, Start.AddDays(3), Start.AddDays(3)));
    }

    [Fact]
    public void NoInvites_LeaveNothing()
    {
        var invites = new GroupCallInviteStatistics([TestMessages.Text("1", "u1", Start)]);

        invites.InvitesCount.Should().Be(0);
        invites.ByInviter.Should().BeEmpty();
    }

    private static Message Invite(string id, DateTime date, string? inviter) => new()
    {
        MessageId = id,
        Date = date,
        ServiceEvent = new MessageServiceEvent { Kind = ServiceEventKind.GroupCallInvite, ActorUserId = inviter },
    };
}
