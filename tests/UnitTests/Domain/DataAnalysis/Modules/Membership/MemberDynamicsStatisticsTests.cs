using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Membership;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Membership;

public sealed class MemberDynamicsStatisticsTests
{
    private static readonly DateTime Origin = new(2025, 1, 1, 9, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void ChangePoints_AccumulateNet_OverAJoinJoinLeaveSequence()
    {
        // Arrange
        var messages = new List<Message>
        {
            Joined("s1", Day(0), "a"),
            Joined("s2", Day(1), "b"),
            Left("s3", Day(2), "a"),
        };

        // Act
        var dynamics = Build(messages, User("a"), User("b"));

        // Assert
        dynamics.NetChangePoints.Select(point => point.CumulativeNet).Should().Equal(1, 2, 1);
    }

    [Fact]
    public void ChangePoints_GroupSameDayEvents_AndIgnoreRenames()
    {
        // Arrange
        var messages = new List<Message>
        {
            Joined("s1", Day(0).AddHours(1), "a"),
            Joined("s2", Day(0).AddHours(2), "b"),
            Renamed("s3", Day(1), "New title"),
            Left("s4", Day(2), "a"),
        };

        // Act
        var dynamics = Build(messages, User("a"), User("b"));

        // Day 0's two joins collapse into one point; the rename produces no point at all.

        // Assert
        dynamics.NetChangePoints.Should().HaveCount(2);
        dynamics.NetChangePoints[0].CumulativeNet.Should().Be(2);
        dynamics.NetChangePoints[1].Date.Should().Be(Day(2).Date);
    }

    [Fact]
    public void ChangePoints_ARejoinWithinADay_NetsOneJoin()
    {
        // Arrange
        var messages = new List<Message>
        {
            Joined("s1", Day(0).AddHours(1), "a"),
            Left("s2", Day(0).AddHours(2), "a"),
            Joined("s3", Day(0).AddHours(3), "a"),
        };

        // Act
        var dynamics = Build(messages, User("a"));

        // Assert
        dynamics.NetChangePoints.Should().ContainSingle().Which.CumulativeNet.Should().Be(1);
    }

    [Fact]
    public void ChangePoints_ALeaveRejoinLeaveWithinADay_NetsOneLeave()
    {
        // Arrange
        var messages = new List<Message>
        {
            Joined("s1", Day(0), "a"),
            Left("s2", Day(1).AddHours(1), "a"),
            Joined("s3", Day(1).AddHours(2), "a"),
            Left("s4", Day(1).AddHours(3), "a"),
        };

        // Act
        var dynamics = Build(messages, User("a"));

        // Assert
        dynamics.NetChangePoints.Select(point => point.CumulativeNet).Should().Equal(1, 0);
    }

    [Fact]
    public void ChangePoints_TwoJoinsOfOneMemberInADay_CountOnce()
    {
        // Arrange — no leave was recorded between the two joins.
        var messages = new List<Message>
        {
            Joined("s1", Day(0).AddHours(1), "a"),
            Joined("s2", Day(0).AddHours(2), "a"),
        };

        // Act
        var dynamics = Build(messages, User("a"));

        // Assert
        dynamics.NetChangePoints.Should().ContainSingle().Which.CumulativeNet.Should().Be(1);
    }

    [Fact]
    public void Newcomer_FirstMessage_IsEarliestAtOrAfterJoin_IgnoringEarlierMessages()
    {
        // Arrange
        var join = Day(10);

        // Act
        var messages = new List<Message>
        {
            Text("m1", "a", Day(5)),                       // before the join — ignored
            Joined("s1", join, "a"),
            Text("m2", "a", join.AddHours(1)),             // first message after join
            Text("m3", "a", join.AddDays(9)),              // still inside the 30-day window
            Text("m4", "a", join.AddDays(40)),             // past the window
        };

        // Assert
        var newcomer = Build(messages, User("a")).Newcomers.Should().ContainSingle().Subject;

        newcomer.UserId.Should().Be("a");
        newcomer.FirstMessageDate.Should().Be(join.AddHours(1));
        newcomer.TimeToFirstMessage.Should().Be(TimeSpan.FromHours(1));
        newcomer.MessagesInFirstDays.Should().Be(2);
    }

    [Fact]
    public void Newcomer_WhoNeverSpeaksAfterJoin_HasNoFirstMessage()
    {
        // Arrange & Act
        var messages = new List<Message>
        {
            Text("m1", "a", Day(2)),   // only speaks before joining
            Joined("s1", Day(10), "a"),
        };

        // Assert
        var newcomer = Build(messages, User("a")).Newcomers.Should().ContainSingle().Subject;

        newcomer.FirstMessageDate.Should().BeNull();
        newcomer.TimeToFirstMessage.Should().BeNull();
        newcomer.FirstMessageGotReply.Should().BeFalse();
        newcomer.MessagesInFirstDays.Should().Be(0);
    }

    [Fact]
    public void Newcomer_FirstMessageGotReply_TrueOnlyForADifferentAuthor()
    {
        // Arrange
        var join = Day(10);
        var withReply = new List<Message>
        {
            Joined("s1", join, "a"),
            Text("first", "a", join.AddHours(1)),
            Reply("r1", "b", join.AddHours(2), "first"),   // another member answers
        };

        // Act
        var selfReplyOnly = new List<Message>
        {
            Joined("s1", join, "a"),
            Text("first", "a", join.AddHours(1)),
            Reply("r1", "a", join.AddHours(2), "first"),   // only the newcomer replies to themselves
        };

        // Assert
        Build(withReply, User("a"), User("b")).Newcomers[0].FirstMessageGotReply.Should().BeTrue();
        Build(selfReplyOnly, User("a"), User("b")).Newcomers[0].FirstMessageGotReply.Should().BeFalse();
    }

    [Fact]
    public void Newcomer_FirstMessageWithTheIdOfAnEarlierMessage_DoesNotTakeTheRepliesToThatId()
    {
        // Arrange — the newcomer's first message came late and took an id an earlier message already holds.
        var join = Day(10);
        var messages = new List<Message>
        {
            Text("m1", "b", join.AddHours(-1)),
            Joined("s1", join, "a"),
            Text("m1", "a", join.AddHours(1)),
            Reply("r1", "c", join.AddHours(2), "m1"),
        };

        // Act
        var newcomer = Build(messages, User("a"), User("b"), User("c")).Newcomers.Single();

        // Assert
        newcomer.FirstMessageDate.Should().Be(join.AddHours(1));
        newcomer.FirstMessageGotReply.Should().BeFalse();
    }

    [Fact]
    public void Newcomer_MultipleJoinEvents_YieldOneRowPerJoin()
    {
        // Arrange
        var messages = new List<Message>
        {
            Joined("s1", Day(1), "a"),
            Text("m1", "a", Day(1).AddHours(1)),
            Left("s2", Day(3), "a"),
            Joined("s3", Day(5), "a"),
            Text("m2", "a", Day(5).AddHours(1)),
        };

        // Act
        var newcomers = Build(messages, User("a")).Newcomers;

        // Assert
        newcomers.Should().HaveCount(2);
        newcomers[0].JoinDate.Should().Be(Day(1));
        newcomers[0].FirstMessageDate.Should().Be(Day(1).AddHours(1));
        newcomers[1].JoinDate.Should().Be(Day(5));
        newcomers[1].FirstMessageDate.Should().Be(Day(5).AddHours(1));   // re-join picks the post-rejoin message
    }

    [Fact]
    public void ARejoin_IsARowOfItsOwn_ButCountsThePersonOnce()
    {
        // Arrange
        var messages = new List<Message>
        {
            Text("m0", "b", Day(0)),
            Joined("s1", Day(1), "a"),
            Left("s2", Day(3), "a"),
            Joined("s3", Day(5), "a"),
            Text("m1", "a", Day(5).AddHours(1)),
            Reply("r1", "b", Day(5).AddHours(2), "m1"),
        };

        // Act
        var dynamics = Build(messages, User("a"), User("b"));

        // Assert
        dynamics.Newcomers.Should().HaveCount(2);
        dynamics.NewcomerCounts.Should().Be(new NewcomerCounts(People: 1, Posted: 1, GotReply: 1, JoinedBeforeHistory: 0));
    }

    [Fact]
    public void AJoinBeforeTheLoadedHistory_HasNoScore_AndIsLeftOutOfThePeople()
    {
        // Arrange — the history starts on day 10; "a" joined on day 2, "b" on day 11.
        var messages = new List<Message>
        {
            Text("m1", "a", Day(10)),
            Reply("r1", "b", Day(10).AddHours(1), "m1"),
            Text("m2", "b", Day(12)),
        };
        var roster = new[] { Member("a", joined: Day(2)), Member("b", joined: Day(11)) };

        // Act
        var dynamics = Build(messages, roster, User("a"), User("b"));

        // Assert
        var early = dynamics.Newcomers.Single(row => row.UserId == "a");
        early.JoinedBeforeHistory.Should().BeTrue();
        early.FirstMessageDate.Should().Be(Day(10));
        early.TimeToFirstMessage.Should().BeNull();
        early.FirstMessageGotReply.Should().BeNull();
        early.MessagesInFirstDays.Should().BeNull();

        dynamics.Newcomers.Single(row => row.UserId == "b").JoinedBeforeHistory.Should().BeFalse();
        dynamics.NewcomerCounts.Should().Be(new NewcomerCounts(People: 1, Posted: 1, GotReply: 0, JoinedBeforeHistory: 1));
    }

    [Fact]
    public void TheMembersOfTheGroupsCreation_AreNoNewcomers_ButWhoJoinsLaterIs()
    {
        // Arrange — "a" creates the group with "b"; a founder who leaves and comes back is still no newcomer.
        var messages = new List<Message>
        {
            JoinedBy("s1", Day(0), "a", "a", "b"),
            Text("m1", "a", Day(0).AddHours(1)),
            Left("s2", Day(1), "b"),
            Joined("s3", Day(2), "b"),
            Joined("s4", Day(3), "c"),
            Text("m2", "c", Day(3).AddHours(1)),
        };
        var roster = new[] { Member("a", joined: null), Member("b", joined: Day(2)), Member("c", joined: Day(3)) };

        // Act
        var dynamics = Build(messages, roster, User("a"), User("b"), User("c"));

        // Assert
        dynamics.Founders.Should().BeEquivalentTo(["a", "b"]);
        dynamics.Newcomers.Should().ContainSingle().Which.UserId.Should().Be("c");
        dynamics.NewcomerCounts.People.Should().Be(1);
    }

    [Fact]
    public void AnAdditionThatOpensTheLoadedHistory_IsNoCreation()
    {
        // Arrange — the one who adds is not among those added, so the history began after the group's creation.
        var messages = new List<Message>
        {
            JoinedBy("s1", Day(0), "a", "b", "c"),
            Text("m1", "b", Day(0).AddHours(1)),
        };

        // Act
        var dynamics = Build(messages, User("a"), User("b"), User("c"));

        // Assert
        dynamics.Founders.Should().BeEmpty();
        dynamics.Newcomers.Select(row => row.UserId).Should().Equal("b", "c");
    }

    [Fact]
    public void RosterJoinDate_FillsNewcomerGap_WhenTimelineNeverSawTheJoin()
    {
        // Arrange
        var join = Day(3);
        var messages = new List<Message>
        {
            Text("m1", "b", Day(0)),
            Text("m2", "a", join.AddHours(2)),
        };
        var roster = new[] { Member("a", joined: join) };

        // Act
        var dynamics = Build(messages, roster, User("a"), User("b"));

        // Assert
        var row = dynamics.Newcomers.Should().ContainSingle().Subject;
        row.UserId.Should().Be("a");
        row.JoinDate.Should().Be(join);
        row.FirstMessageDate.Should().Be(join.AddHours(2));
        row.TimeToFirstMessage.Should().Be(TimeSpan.FromHours(2));
        // The roster fills newcomer gaps only — the growth curve stays timeline-derived.
        dynamics.NetChangePoints.Should().BeEmpty();
    }

    [Fact]
    public void TimelineJoins_KeepPrecedence_OverARosterDateForTheSameMember()
    {
        // Arrange
        var messages = new List<Message>
        {
            Joined("s1", Day(1), "a"),
            Left("s2", Day(2), "a"),
            Joined("s3", Day(5), "a"),
        };
        var roster = new[] { Member("a", joined: Day(5)) };

        // Act
        var newcomers = Build(messages, roster, User("a")).Newcomers;

        // Assert
        newcomers.Should().HaveCount(2);
        newcomers.Select(row => row.JoinDate).Should().Equal(Day(1), Day(5));
    }

    [Fact]
    public void RosterJoins_OutsideASlicesDays_AreLeftOut_ButTheNightBeforeTheDayStartIsKept()
    {
        // Arrange — the slice's first message comes the day after its first day.
        var messages = new List<Message> { Text("m1", "a", Day(1)) };
        var window = new TimePeriod(Day(0).Date, Day(3).Date);
        var roster = new[]
        {
            Member("theDayBefore", joined: Day(-1)),
            Member("onTheFirstDay", joined: Day(0)),
            Member("onTheLastDay", joined: Day(3)),
            Member("thatNight", joined: Day(4).Date.AddHours(2)),
            Member("theDayAfter", joined: Day(4)),
        };
        var users = new[] { User("a") };

        // Act
        var dynamics = new MemberDynamicsStatistics(
            Chronological(messages), users, Analyses.UsersStatistics(messages, users), new MembershipStatistics(messages),
            DayBoundary.Default, roster, window);

        // Assert
        dynamics.Newcomers.Select(row => row.UserId).Should().Equal("onTheFirstDay", "onTheLastDay", "thatNight");
        dynamics.Newcomers.Should().OnlyContain(row => !row.JoinedBeforeHistory);
    }

    [Fact]
    public void RosterRows_SkipDatelessMembers_ButKeepOneWhoNeverPosted()
    {
        // Arrange
        var messages = new List<Message> { Text("m1", "a", Day(0)) };
        var roster = new[]
        {
            Member("a", joined: null),          // dateless (creator) — nothing to fill
            Member("silent", joined: Day(1)),
        };

        // Act
        var newcomers = Build(messages, roster, User("a")).Newcomers;

        // Assert
        var row = newcomers.Should().ContainSingle().Subject;
        row.UserId.Should().Be("silent");
        row.JoinDate.Should().Be(Day(1));
        row.FirstMessageDate.Should().BeNull();
        row.MessagesInFirstDays.Should().Be(0);
    }

    [Fact]
    public void ATimelineJoin_OfARosterMemberWhoNeverPosted_IsANewcomer_ButOfAStrangerIsNot()
    {
        // Arrange — "silent" is still in the group and wrote nothing; "gone" joined, never wrote and left the roster.
        var messages = new List<Message>
        {
            Text("m1", "a", Day(0)),
            Joined("s1", Day(1), "silent"),
            Joined("s2", Day(2), "gone"),
            Text("m2", "a", Day(3)),
        };
        var roster = new[] { Member("a", joined: null), Member("silent", joined: Day(1)) };

        // Act
        var newcomers = Build(messages, roster, User("a")).Newcomers;

        // Assert
        var row = newcomers.Should().ContainSingle().Subject;
        row.UserId.Should().Be("silent");
        row.JoinDate.Should().Be(Day(1));
        row.FirstMessageDate.Should().BeNull();
        row.TimeToFirstMessage.Should().BeNull();
        row.FirstMessageGotReply.Should().BeFalse();
    }

    [Fact]
    public void NoRoster_MatchesEmptyRoster_BitForBit()
    {
        // Arrange
        var (messages, users) = GroupConversation.Build(14, includeMembershipEvents: true);
        var membership = new MembershipStatistics(messages);

        var withoutRoster = new MemberDynamicsStatistics(Chronological(messages), users, Analyses.UsersStatistics(messages, users), membership, DayBoundary.Default);

        // Act
        var withEmptyRoster = new MemberDynamicsStatistics(Chronological(messages), users, Analyses.UsersStatistics(messages, users), membership, DayBoundary.Default, []);

        // Assert
        withoutRoster.Newcomers.Should().Equal(withEmptyRoster.Newcomers);
        withoutRoster.NetChangePoints.Should().BeEquivalentTo(withEmptyRoster.NetChangePoints, options => options.WithStrictOrdering());
    }

    [Fact]
    public void Recency_ClassifiesRelativeToCorpusEnd_WithInclusiveBoundaries()
    {
        // Arrange & Act
        var end = new DateTime(2025, 4, 10, 0, 0, 0, DateTimeKind.Utc);
        var messages = new List<Message>
        {
            Text("m0", "end", end),                                  // defines the corpus end (0 days quiet)
            Text("m1", "active", end.AddDays(-30)),                  // exactly 30 → Active
            Text("m2", "fading", end.AddDays(-90)),                  // exactly 90 → Fading
            Text("m3", "dormant", end.AddDays(-91)),                 // 91 → Dormant
        };

        var recency = Build(messages, User("end"), User("active"), User("fading"), User("dormant"))
            .ActivityRecency
            .ToDictionary(entry => entry.UserId, entry => entry.Recency);

        // Assert
        recency["end"].Should().Be(RecencyClass.Active);
        recency["active"].Should().Be(RecencyClass.Active);
        recency["fading"].Should().Be(RecencyClass.Fading);
        recency["dormant"].Should().Be(RecencyClass.Dormant);
    }

    [Fact]
    public void Recency_CountsStatisticsDays_NotTheHoursBetweenTheMessages()
    {
        // Arrange — 30 days and 7 hours apart; with the day starting at 04:00 the 03:00 message belongs to the day before,
        // so 31 days lie between the two days.
        var end = new DateTime(2025, 4, 10, 10, 0, 0, DateTimeKind.Utc);
        var messages = new List<Message>
        {
            Text("m0", "end", end),
            Text("m1", "quiet", new DateTime(2025, 3, 11, 3, 0, 0, DateTimeKind.Utc)),
        };

        // Act
        var quiet = Build(messages, User("end"), User("quiet")).ActivityRecency.Single(entry => entry.UserId == "quiet");

        // Assert
        quiet.DaysQuiet.Should().Be(31);
        quiet.Recency.Should().Be(RecencyClass.Fading);
    }

    [Fact]
    public void PrivateLikeCorpus_WithNoServiceEvents_HasEmptyGrowthAndNewcomers_ButRealRecency()
    {
        // Arrange
        var messages = new List<Message>
        {
            Text("m1", "a", Day(0)),
            Text("m2", "b", Day(1)),
        };

        // Act
        var dynamics = Build(messages, User("a"), User("b"));

        // Assert
        dynamics.NetChangePoints.Should().BeEmpty();
        dynamics.Newcomers.Should().BeEmpty();
        dynamics.ActivityRecency.Select(entry => entry.UserId).Should().BeEquivalentTo(["a", "b"]);
    }

    [Fact]
    public void OnlyServiceMessages_ProduceNoRecency_WithoutThrowing()
    {
        // Arrange
        var messages = new List<Message> { Joined("s1", Day(0), "a"), Left("s2", Day(1), "a") };

        // Act
        var dynamics = Build(messages, User("a"));

        // Assert
        dynamics.ActivityRecency.Should().BeEmpty();
        dynamics.NetChangePoints.Should().HaveCount(2);
    }

    [Fact]
    public void SameInputTwice_ProducesIdenticalOutput()
    {
        // Arrange
        var (messages, users) = GroupConversation.Build(20, includeMembershipEvents: true);

        var first = new MemberDynamicsStatistics(
            Chronological(messages), users, Analyses.UsersStatistics(messages, users), new MembershipStatistics(messages), DayBoundary.Default);

        // Act
        var second = new MemberDynamicsStatistics(
            Chronological(messages), users, Analyses.UsersStatistics(messages, users), new MembershipStatistics(messages), DayBoundary.Default);

        // Assert
        first.NetChangePoints.Should().Equal(second.NetChangePoints);
        first.Newcomers.Should().Equal(second.Newcomers);
        first.ActivityRecency.Should().Equal(second.ActivityRecency);
    }

    [Fact]
    public void GeneratorWithMembershipEvents_SurfacesARealTimeline()
    {
        // Arrange
        var (messages, users) = GroupConversation.Build(14, includeMembershipEvents: true);

        // Act
        var dynamics = new MemberDynamicsStatistics(
            Chronological(messages), users, Analyses.UsersStatistics(messages, users), new MembershipStatistics(messages), DayBoundary.Default);

        // Assert
        dynamics.NetChangePoints.Should().NotBeEmpty();
        dynamics.Newcomers.Should().NotBeEmpty();
        dynamics.Newcomers.Should().OnlyContain(newcomer => newcomer.FirstMessageDate == null || newcomer.FirstMessageDate >= newcomer.JoinDate);
    }

    [Fact]
    public void Recency_CountsToTheLastMessage_NotToALeaveTwoYearsAfterIt()
    {
        // Arrange
        var messages = new List<Message>
        {
            Text("m1", "a", Day(0)),
            Text("m2", "b", Day(10)),
            Left("s1", Day(740), "a"),
        };

        // Act
        var dynamics = Build(messages, User("a"), User("b"));

        // Assert
        dynamics.LastMessageDay.Should().Be(Day(10).Date);
        dynamics.ActivityRecency.Select(recency => (recency.UserId, recency.DaysQuiet, recency.Recency))
            .Should().Equal(("b", 0, RecencyClass.Active), ("a", 10, RecencyClass.Active));
    }

    private static MemberDynamicsStatistics Build(IReadOnlyCollection<Message> messages, params User[] users) =>
        new(Chronological(messages), users, Analyses.UsersStatistics(messages, users), new MembershipStatistics(messages), DayBoundary.Default);

    private static MemberDynamicsStatistics Build(
        IReadOnlyCollection<Message> messages, IReadOnlyCollection<ChatMember> roster, params User[] users) =>
        new(Chronological(messages), users, Analyses.UsersStatistics(messages, users), new MembershipStatistics(messages), DayBoundary.Default, roster);

    private static List<Message> Chronological(IEnumerable<Message> messages) =>
        messages.OrderBy(message => message.Date).ToList();

    private static DateTime Day(int offset) => Origin.AddDays(offset);

    private static User User(string id) => new() { Id = id, FirstName = id };

    private static ChatMember Member(string id, DateTime? joined, string? inviter = null) =>
        new(id, joined, inviter, ChatMemberRank.Member);

    private static Message Text(string id, string from, DateTime date) =>
        TestMessages.Text(id, from, date, "hi");

    private static Message Reply(string id, string from, DateTime date, string replyTo) =>
        TestMessages.Text(id, from, date, "re", replyTo);

    private static Message Joined(string id, DateTime date, string affected) =>
        TestMessages.Service(id, date, new MessageServiceAction
        {
            Type = MembershipEventType.Joined,
            AffectedUserIds = [affected],
            ActorUserId = affected,
        });

    private static Message JoinedBy(string id, DateTime date, string actor, params string[] affected) =>
        TestMessages.Service(id, date, new MessageServiceAction
        {
            Type = MembershipEventType.Joined,
            AffectedUserIds = affected,
            ActorUserId = actor,
        });

    private static Message Left(string id, DateTime date, string affected) =>
        TestMessages.Service(id, date, new MessageServiceAction
        {
            Type = MembershipEventType.Left,
            AffectedUserIds = [affected],
            ActorUserId = affected,
        });

    private static Message Renamed(string id, DateTime date, string title) =>
        TestMessages.Service(id, date, new MessageServiceAction
        {
            Type = MembershipEventType.TitleChanged,
            ActorUserId = "a",
            NewTitle = title,
        });
}
