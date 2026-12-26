using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Conversations;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Conversations;

public sealed class SessionCoAttendanceStatisticsTests
{
    public static TheoryData<int> UserCounts => [5, 10, 20, 30, 50];

    private static readonly DateTime BaseDate = new(2024, 1, 1, 9, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void CoAttendance_CountsSharedSessionsAndAttendancePerMember()
    {
        // Arrange
        var sessions = new[]
        {
            Session(0, "a", "b", "c"),
            Session(1, "a", "b"),
            Session(2, "a", "b", "d"),
            Session(3, "a", "c"),
        };

        // Act
        var stats = new SessionCoAttendanceStatistics(sessions, TestUsers.Named("a", "b", "c", "d"));

        // Assert
        stats.SharedSessions("a", "b").Should().Be(3);
        stats.SharedSessions("a", "c").Should().Be(2);
        stats.SharedSessions("a", "d").Should().Be(1);
        stats.SharedSessions("b", "c").Should().Be(1);
        stats.SharedSessions("b", "d").Should().Be(1);
        stats.SharedSessions("c", "d").Should().Be(0);

        stats.SessionsAttendedByUserId["a"].Should().Be(4);
        stats.SessionsAttendedByUserId["b"].Should().Be(3);
        stats.SessionsAttendedByUserId["c"].Should().Be(2);
        stats.SessionsAttendedByUserId["d"].Should().Be(1);
    }

    [Fact]
    public void CoAttendance_TopCompanions_RankedBySharedSessionsDescending()
    {
        // Arrange
        var sessions = new[]
        {
            Session(0, "a", "b", "c"),
            Session(1, "a", "b"),
            Session(2, "a", "b", "d"),
            Session(3, "a", "c"),
        };

        // Act
        var stats = new SessionCoAttendanceStatistics(sessions, TestUsers.Named("a", "b", "c", "d"));

        // Assert
        stats.TopCompanionsByUserId["a"].Should().Equal(
            new CompanionCount("b", 3), new CompanionCount("c", 2), new CompanionCount("d", 1));
        // d only ever shared session 2 (with a and b); both companions surface, tie broken by id.
        stats.TopCompanionsByUserId["d"].Should().Equal(
            new CompanionCount("a", 1), new CompanionCount("b", 1));
    }

    [Fact]
    public void CoAttendance_IsSymmetric_AndExcludesSelfPairs()
    {
        // Arrange
        var sessions = new[]
        {
            Session(0, "a", "b", "c"),
            Session(1, "a", "c"),
        };

        // Act
        var stats = new SessionCoAttendanceStatistics(sessions, TestUsers.Named("a", "b", "c"));

        // Assert
        stats.SharedSessions("a", "c").Should().Be(stats.SharedSessions("c", "a"));
        stats.SharedSessions("a", "a").Should().Be(0, "a member never co-attends themselves");
        stats.Pairs.Should().OnlyContain(pair => string.CompareOrdinal(pair.UserAId, pair.UserBId) < 0,
            "each unordered pair is stored once under a canonical key");
        stats.Pairs.Should().OnlyContain(pair => pair.SharedSessions > 0);
    }

    [Fact]
    public void CoAttendance_RepeatedSpeakerWithinSession_CountedOncePerSession()
    {
        // Arrange
        var sessions = new[] { Session(0, "a", "a", "b", "a", "b") };

        // Act
        var stats = new SessionCoAttendanceStatistics(sessions, TestUsers.Named("a", "b"));

        // Assert
        stats.Pairs.Should().ContainSingle().Which.SharedSessions.Should().Be(1);
        stats.SessionsAttendedByUserId["a"].Should().Be(1);
        stats.SessionsAttendedByUserId["b"].Should().Be(1);
    }

    [Fact]
    public void CoAttendance_IgnoresSpeakersOutsideTheMembers()
    {
        // Arrange
        var sessions = new[] { Session(0, "a", "b", "ghost") };

        // Act
        var stats = new SessionCoAttendanceStatistics(sessions, TestUsers.Named("a", "b"));

        // Assert
        stats.Pairs.Should().ContainSingle().Which.Should().Be(new CoAttendancePair("a", "b", 1));
        stats.SessionsAttendedByUserId.Should().HaveCount(2);
        stats.SharedSessions("a", "ghost").Should().Be(0);
    }

    [Fact]
    public void CoAttendance_NoSessions_IsEmptyButSeedsEveryMember()
    {
        // Arrange & Act
        var stats = new SessionCoAttendanceStatistics([], TestUsers.Named("a", "b"));

        // Assert
        stats.Pairs.Should().BeEmpty();
        stats.SessionsAttendedByUserId.Should().HaveCount(2);
        stats.SessionsAttendedByUserId.Values.Should().OnlyContain(count => count == 0);
        stats.TopCompanionsByUserId["a"].Should().BeEmpty();
    }

    [Theory]
    [MemberData(nameof(UserCounts))]
    public void CoAttendance_OnSyntheticGroup_HoldsInvariantsAndIsDeterministic(int n)
    {
        // Arrange
        var (messages, users) = GroupConversation.Build(n);
        var sessions = new DialogSessionStatistics(messages.OrderBy(message => message.Date).ToList(), new StatisticsConfiguration()).Sessions;

        var stats = new SessionCoAttendanceStatistics(sessions, users);

        // Act
        var participantIds = users.Select(user => user.Id).ToHashSet();

        // Assert
        stats.Pairs.Should().OnlyContain(pair =>
            string.CompareOrdinal(pair.UserAId, pair.UserBId) < 0
            && participantIds.Contains(pair.UserAId)
            && participantIds.Contains(pair.UserBId)
            && pair.SharedSessions > 0
            && pair.SharedSessions <= sessions.Count);
        stats.Pairs.Select(pair => pair.SharedSessions).Should().BeInDescendingOrder();

        stats.SessionsAttendedByUserId.Should().HaveCount(n);
        stats.SessionsAttendedByUserId.Values.Should().OnlyContain(count => count >= 0 && count <= sessions.Count);

        stats.Pairs.Should().OnlyContain(pair => stats.SharedSessions(pair.UserBId, pair.UserAId) == pair.SharedSessions);

        var again = new SessionCoAttendanceStatistics(sessions, users);
        stats.Pairs.Should().Equal(again.Pairs);
    }

    [Fact]
    public void CoAttendance_PrivateDialog_DegeneratesToSinglePair()
    {
        // Arrange
        var (messages, users) = CharacterizationDialog.Build();
        var sessions = new DialogSessionStatistics(messages.OrderBy(message => message.Date).ToList(), new StatisticsConfiguration()).Sessions;

        var stats = new SessionCoAttendanceStatistics(sessions, users);

        // Act
        int bothSpoke = sessions.Count(session =>
        {
            var speakers = session.Messages
                .Select(message => message.FromId)
                .Where(id => !string.IsNullOrEmpty(id))
                .ToHashSet();
            return speakers.Contains(CharacterizationDialog.AliceId) && speakers.Contains(CharacterizationDialog.BobId);
        });

        // Assert
        bothSpoke.Should().BeGreaterThan(0, "the characterization dialog has many two-person sessions");
        stats.Pairs.Should().ContainSingle();
        var pair = stats.Pairs[0];
        new[] { pair.UserAId, pair.UserBId }.Should().BeEquivalentTo(
            [CharacterizationDialog.AliceId, CharacterizationDialog.BobId]);
        pair.SharedSessions.Should().Be(bothSpoke);
        stats.SharedSessions(CharacterizationDialog.AliceId, CharacterizationDialog.BobId).Should().Be(bothSpoke);
    }

    private static DialogSession Session(int index, params string[] fromIds)
    {
        var date = BaseDate.AddDays(index);
        var messages = fromIds
            .Select((id, i) => new Message { MessageId = $"s{index}m{i}", FromId = id, Date = date.AddMinutes(i) })
            .ToList();
        return new DialogSession
        {
            Index = index,
            Start = messages[0].Date,
            End = messages[^1].Date,
            Messages = messages,
        };
    }
}
