using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Membership;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Membership;

public sealed class MembershipStatisticsTests
{
    private static readonly DateTime Day0 = new(2023, 5, 1, 9, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Events_AreProjectedFromServiceActions_OrderedByDate()
    {
        // Arrange
        var messages = new List<Message>
        {
            TestMessages.Text("m1", "k1", Day0.AddMinutes(5), "hello"),
            TestMessages.Service("m2", Day0.AddMinutes(1), new MessageServiceAction
            {
                Type = MembershipEventType.Joined,
                AffectedUserIds = ["k3"],
                ActorUserId = "k1",
            }),
            TestMessages.Service("m3", Day0.AddMinutes(3), new MessageServiceAction
            {
                Type = MembershipEventType.TitleChanged,
                NewTitle = "Renamed",
                ActorUserId = "k1",
            }),
        };

        // Act
        var membership = new MembershipStatistics(messages);

        // Assert
        membership.Events.Should().HaveCount(2);
        membership.Events.Select(membershipEvent => membershipEvent.Date)
            .Should().BeInAscendingOrder();
        membership.Events[0].Type.Should().Be(MembershipEventType.Joined);
        membership.Events[0].AffectedUserIds.Should().Equal("k3");
        membership.Events[0].ActorUserId.Should().Be("k1");
        membership.Events[1].Type.Should().Be(MembershipEventType.TitleChanged);
        membership.Events[1].NewTitle.Should().Be("Renamed");
    }

    [Fact]
    public void Counts_ReflectEventTypes()
    {
        // Arrange
        var messages = new List<Message>
        {
            TestMessages.Service("m1", Day0.AddMinutes(1), Joined("a")),
            TestMessages.Service("m2", Day0.AddMinutes(2), Joined("b")),
            TestMessages.Service("m3", Day0.AddMinutes(3), Left("a")),
            TestMessages.Service("m4", Day0.AddMinutes(4), new MessageServiceAction
            {
                Type = MembershipEventType.TitleChanged,
                NewTitle = "X",
            }),
        };

        // Act
        var membership = new MembershipStatistics(messages);

        // Assert
        membership.JoinedCount.Should().Be(2);
        membership.LeftCount.Should().Be(1);
        membership.Events.Should().ContainSingle(membershipEvent => membershipEvent.Type == MembershipEventType.TitleChanged);
    }

    [Fact]
    public void Counts_ArePeople_AnEventOnTwoCountsTwo_ASelfJoinNamingOnlyItsActorOnce()
    {
        // Arrange
        var messages = new List<Message>
        {
            TestMessages.Service("m1", Day0.AddMinutes(1), new MessageServiceAction
            {
                Type = MembershipEventType.Joined,
                AffectedUserIds = ["a", "b"],
                ActorUserId = "k1",
            }),
            TestMessages.Service("m2", Day0.AddMinutes(2), new MessageServiceAction
            {
                Type = MembershipEventType.Joined,
                ActorUserId = "c",
            }),
            TestMessages.Service("m3", Day0.AddMinutes(3), new MessageServiceAction
            {
                Type = MembershipEventType.Left,
                AffectedUserIds = ["a", "b"],
                ActorUserId = "k1",
            }),
        };

        // Act
        var membership = new MembershipStatistics(messages);

        // Assert
        membership.JoinedCount.Should().Be(3);
        membership.LeftCount.Should().Be(2);
    }

    [Fact]
    public void NoServiceActions_ProducesEmptyTimeline()
    {
        // Arrange
        var messages = new List<Message>
        {
            TestMessages.Text("m1", "k1", Day0.AddMinutes(1), "hi"),
            TestMessages.Text("m2", "k2", Day0.AddMinutes(2), "yo"),
        };

        // Act
        var membership = new MembershipStatistics(messages);

        // Assert
        membership.Events.Should().BeEmpty();
        membership.JoinedCount.Should().Be(0);
    }

    [Fact]
    public void ViaDialogAnalysisResult_ServiceActionsBecomeEvents_WithoutFormingScopes()
    {
        // Arrange
        var users = new List<User>
        {
            new() { Id = "k1", FirstName = "Kira", LastName = "One" },
            new() { Id = "k2", FirstName = "Kai", LastName = "Two" },
        };

        var messages = new List<Message>
        {
            TestMessages.Text("m1", "k1", Day0.AddMinutes(0), "hello everyone"),
            TestMessages.Service("m2", Day0.AddMinutes(1), new MessageServiceAction
            {
                Type = MembershipEventType.Joined, AffectedUserIds = ["k3"], ActorUserId = "k1",
            }),
            TestMessages.Text("m3", "k2", Day0.AddMinutes(2), "glad to be here"),
            TestMessages.Service("m4", Day0.AddMinutes(3), Left("k2")),
        };

        // Act
        var stats = new DialogAnalysisResult("g", "Group", messages, users,
            new StatisticsConfiguration(), DialogKind.Group);

        // Assert
        stats.MemberEvents.Events.Should().HaveCount(2);
        stats.MemberEvents.JoinedCount.Should().Be(1);
        stats.MemberEvents.LeftCount.Should().Be(1);

        stats.UsersStatistics[0].CountStatistics.MessagesCount.Should().Be(2);
        stats.UsersStatistics.Skip(1).Sum(s => s.CountStatistics.MessagesCount).Should().Be(2);
        stats.UsersStatistics.Skip(1).Should().AllSatisfy(s =>
            string.IsNullOrEmpty(s.MemberId).Should().BeFalse());
    }

    private static MessageServiceAction Joined(string userId) => new()
    {
        Type = MembershipEventType.Joined,
        AffectedUserIds = [userId],
        ActorUserId = userId,
    };

    private static MessageServiceAction Left(string userId) => new()
    {
        Type = MembershipEventType.Left,
        AffectedUserIds = [userId],
        ActorUserId = userId,
    };
}
