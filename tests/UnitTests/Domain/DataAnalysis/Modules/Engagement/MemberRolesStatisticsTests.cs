using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Engagement;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Network;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Engagement;

public sealed class MemberRolesStatisticsTests
{
    [Fact]
    public void Responder_RepliesFarMoreThanRepliedTo()
    {
        // Arrange
        var users = TestUsers.WithHandles("o", "r", "t");
        var date = new DateTime(2025, 1, 6, 9, 0, 0, DateTimeKind.Utc);
        var messages = new List<Message>
        {
            Msg("m1", "o", date),                             // opener → the one initiative goes to o
            Msg("m2", "t", date = date.AddMinutes(1)),
            Msg("m3", "r", date = date.AddMinutes(1), replyTo: "m1"),
            Msg("m4", "o", date = date.AddMinutes(1)),
            Msg("m5", "r", date = date.AddMinutes(1), replyTo: "m2"),
            Msg("m6", "t", date = date.AddMinutes(1)),
            Msg("m7", "r", date = date.AddMinutes(1), replyTo: "m1"),
            Msg("m8", "o", date = date.AddMinutes(1)),
            Msg("m9", "r", date = date.AddMinutes(1), replyTo: "m2"),
            Msg("m10", "t", date = date.AddMinutes(1)),
            Msg("m11", "r", date = date.AddMinutes(1), replyTo: "m1"),
            Msg("m12", "o", date = date.AddMinutes(1)),
            Msg("m13", "r", date.AddMinutes(1), replyTo: "m2"),
        };

        // Act
        var roles = Roles(messages, users).RolesByUserId;

        // Assert
        roles["r"].Should().Contain(MemberRole.Responder);
        roles["o"].Should().NotContain(MemberRole.Responder);
    }

    [Fact]
    public void Starter_OpensDisproportionatelyManySessions()
    {
        // Arrange
        var users = TestUsers.WithHandles("s", "c1", "c2");
        var messages = new List<Message>();
        var start = new DateTime(2025, 1, 6, 9, 0, 0, DateTimeKind.Utc);
        int id = 1;

        // Five day-separated sessions; s always opens (an initiative each) but sends nothing else, so its share of
        // openers (1.0) towers over its share of messages (0.2).
        for (int day = 0; day < 5; day++)
        {
            var now = start.AddDays(day * 2);
            messages.Add(Msg($"m{id++}", "s", now));
            messages.Add(Msg($"m{id++}", "c1", now.AddMinutes(1)));
            messages.Add(Msg($"m{id++}", "c2", now.AddMinutes(2)));
            messages.Add(Msg($"m{id++}", "c1", now.AddMinutes(3)));
            messages.Add(Msg($"m{id++}", "c2", now.AddMinutes(4)));
        }

        // Act
        var roles = Roles(messages, users).RolesByUserId;

        // Assert
        roles["s"].Should().Contain(MemberRole.Starter);
        roles["c1"].Should().NotContain(MemberRole.Starter);
    }

    [Fact]
    public void Broadcaster_TalksInLongMonologuesWithLittleEngagement()
    {
        // Arrange
        var users = TestUsers.WithHandles("o", "b", "c");
        var date = new DateTime(2025, 1, 6, 9, 0, 0, DateTimeKind.Utc);
        var messages = new List<Message>
        {
            Msg("m1", "o", date),
            Msg("m2", "c", date = date.AddMinutes(1)),
            Msg("m3", "b", date = date.AddMinutes(1)),
            Msg("m4", "b", date = date.AddMinutes(1)),
            Msg("m5", "b", date = date.AddMinutes(1)),
            Msg("m6", "b", date = date.AddMinutes(1)),
            Msg("m7", "b", date = date.AddMinutes(1)),
            Msg("m8", "b", date = date.AddMinutes(1)),
            Msg("m9", "c", date = date.AddMinutes(1)),
            Msg("m10", "o", date.AddMinutes(1)),
        };

        // Act
        var roles = Roles(messages, users).RolesByUserId;

        // Assert
        roles["b"].Should().Contain(MemberRole.Broadcaster);
    }

    [Fact]
    public void Companion_AttendsMostSessionsButSaysLittle()
    {
        // Arrange
        var users = TestUsers.WithHandles("c1", "c2", "p");
        var messages = new List<Message>();
        var start = new DateTime(2025, 1, 6, 9, 0, 0, DateTimeKind.Utc);
        int id = 1;

        // Five day-separated sessions of 12 messages each; p speaks once per session (attends all → session share 1.0) but
        // only 5 of 60 messages (share ≈ 0.083 < 0.10), and never opens, so it is not a Starter.
        for (int day = 0; day < 5; day++)
        {
            var now = start.AddDays(day * 2);
            int slot = 0;
            for (int i = 0; i < 12; i++)
            {
                string author = i == 5 ? "p" : (i % 2 == 0 ? "c1" : "c2");
                messages.Add(Msg($"m{id++}", author, now.AddMinutes(slot++)));
            }
        }

        // Act
        var roles = Roles(messages, users).RolesByUserId;

        // Assert
        roles["p"].Should().Contain(MemberRole.Companion);
        roles["c1"].Should().NotContain(MemberRole.Companion);
    }

    [Fact]
    public void Connector_BridgeEndpointInTopDecile_EarnsTheBadge()
    {
        // c and d, the ends of the only bridge, tie for top betweenness; the decile cut of a 6-member group is one
        // member, so the ordinally-smaller c wins the single slot.

        // Arrange
        var (messages, users) = ReplyGraphs.TwoTrianglesBridgedByCd();

        // Act
        var roles = Roles(messages, users).RolesByUserId;

        // Assert
        roles["c"].Should().Contain(MemberRole.Connector);
        roles["d"].Should().NotContain(MemberRole.Connector);
        roles["a"].Should().NotContain(MemberRole.Connector);
    }

    [Fact]
    public void PriorityAndCap_KeepTheTwoHighestAndDropTheRest()
    {
        // x bridges a and b (Connector-eligible) while replying to both in long runs and receiving nothing (Responder +
        // Broadcaster). Priority keeps Responder then Broadcaster; the cap of two drops Connector.

        // Arrange
        var users = TestUsers.WithHandles("a", "x", "b");
        var date = new DateTime(2025, 1, 6, 9, 0, 0, DateTimeKind.Utc);
        var messages = new List<Message> { Msg("m1", "a", date) };
        int id = 2;
        for (int i = 0; i < 6; i++)
            messages.Add(Msg($"m{id++}", "x", date = date.AddMinutes(1), replyTo: "m1"));
        messages.Add(Msg($"m{id++}", "b", date = date.AddMinutes(1)));
        var bAnchor = $"m{id - 1}";
        for (int i = 0; i < 6; i++)
            messages.Add(Msg($"m{id++}", "x", date = date.AddMinutes(1), replyTo: bAnchor));

        // Act
        var roles = Roles(messages, users).RolesByUserId;

        // Assert
        roles["x"].Should().Equal(MemberRole.Responder, MemberRole.Broadcaster);
    }

    [Fact]
    public void RichGroup_EveryMemberPresent_BadgesCappedDistinctAndPriorityOrdered()
    {
        // Arrange
        var stats = Analyses.Group(14, mentions: true);
        var roles = stats.MemberRoles.RolesByUserId;

        // Act
        var memberIds = stats.UsersStatistics
            .Where(user => user.User is not null)
            .Select(user => user.MemberId)
            .ToList();

        // Assert
        roles.Keys.Should().BeEquivalentTo(memberIds);
        foreach (var badges in roles.Values)
        {
            badges.Should().HaveCountLessThanOrEqualTo(2);
            badges.Should().OnlyHaveUniqueItems();
            badges.Select(role => (int)role).Should().BeInAscendingOrder();
        }
    }

    [Fact]
    public void SameInputTwice_ProducesIdenticalRoles()
    {
        // Arrange & Act
        var first = Analyses.Group(14, mentions: true).MemberRoles.RolesByUserId;
        var second = Analyses.Group(14, mentions: true).MemberRoles.RolesByUserId;

        // Assert
        first.Keys.Should().BeEquivalentTo(second.Keys);
        foreach (var id in first.Keys)
            first[id].Should().Equal(second[id]);
    }

    [Fact]
    public void TwoParticipants_DoNotThrow_AndYieldAnEntryEach()
    {
        // Arrange
        var users = TestUsers.WithHandles("a", "b");
        var date = new DateTime(2025, 1, 6, 9, 0, 0, DateTimeKind.Utc);
        var messages = new List<Message>
        {
            Msg("m1", "a", date),
            Msg("m2", "b", date.AddMinutes(1)),
            Msg("m3", "a", date.AddMinutes(2), replyTo: "m2"),
        };

        // Act
        var roles = Roles(messages, users).RolesByUserId;

        // Assert
        roles.Keys.Should().BeEquivalentTo(["a", "b"]);
    }

    [Fact]
    public void DegenerateGroup_HasNoMembers_AndNoRoles()
    {
        // Arrange
        var start = new DateTime(2023, 1, 9, 8, 0, 0, DateTimeKind.Utc);
        var messages = new List<Message>
        {
            TestMessages.Service("s1", start),
            TestMessages.Service("s2", start.AddMinutes(5)),
        };

        // Act
        var stats = new DialogAnalysisResult("d", "Degenerate", messages, [], new StatisticsConfiguration(), DialogKind.Group);

        // Assert
        stats.MemberRoles.RolesByUserId.Should().BeEmpty();
    }

    private static MemberRolesStatistics Roles(IReadOnlyList<Message> messages, IReadOnlyList<User> users)
    {
        var config = new StatisticsConfiguration();
        var context = DialogAnalysisContext.Build(messages, users, config);
        var ordered = context.OrderedMessages;
        var usersStats = context.UserScopes
            .Select(scope => UserMessagesStatistics.FromScope(scope, context))
            .ToList();
        var initiatives = AnalysisModules.Initiatives(ordered, users, config);
        var monologues = AnalysisModules.Monologues(ordered, users, config);
        var network = AnalysisModules.InteractionNetwork(messages, users);
        var structure = new NetworkStructureStatistics(network, users);
        var sessions = new DialogSessionStatistics(ordered, config);
        var coAttendance = new SessionCoAttendanceStatistics(sessions.Sessions, users);

        return new MemberRolesStatistics(
            usersStats, initiatives, monologues, network, structure, coAttendance, sessions.SessionsCount);
    }

    private static Message Msg(string id, string from, DateTime date, string? replyTo = null) =>
        TestMessages.Text(id, from, date, "a short ordinary sentence", replyTo);
}
