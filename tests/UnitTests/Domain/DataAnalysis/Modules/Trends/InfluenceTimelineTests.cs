using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.TestSupport.MockData.ChannelPosts;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Trends;

public sealed class InfluenceTimelineTests
{
    public static TheoryData<int> UserCounts => [5, 10, 20, 30, 50];

    [Fact]
    public void Reply_CreditsTargetAuthor_AtReplyDate_AcrossPeriods()
    {
        // Arrange
        var users = TestUsers.Named("a", "b");
        var messages = new[]
        {
            TestMessages.Text("m1", "a", new DateTime(2024, 1, 10, 9, 0, 0, DateTimeKind.Utc), "hi"),
            TestMessages.Text("r1", "b", new DateTime(2024, 2, 5, 9, 0, 0, DateTimeKind.Utc), "answer", replyTo: "m1"),
        };

        // Act
        var series = SeriesFor(new InfluenceTimeline(messages, users), TrendPeriodGrouping.Month, "a");

        // Jan..Feb axis, dense: the reply credits a in February (when it was written), not January (a's message).

        // Assert
        series.Points.Select(point => point.PeriodStart).Should().Equal(Month(2024, 1), Month(2024, 2));
        PointAt(series, Month(2024, 1)).RepliesReceived.Should().Be(0);
        PointAt(series, Month(2024, 2)).RepliesReceived.Should().Be(1);
        PointAt(series, Month(2024, 2)).ReceivedEngagement.Should().Be(1);
    }

    [Fact]
    public void Reaction_CreditsAuthor_AtMessageDate()
    {
        // Arrange
        var users = TestUsers.Named("a", "b");
        var messages = new[]
        {
            TestMessages.Text("m1", "a", new DateTime(2024, 1, 10, 9, 0, 0, DateTimeKind.Utc), "hi",
                reactions: [React("👍", 2), React("❤️", 1)]),
            TestMessages.Text("m2", "a", new DateTime(2024, 3, 10, 9, 0, 0, DateTimeKind.Utc), "later", reactions: [React("🔥", 4)]),
        };

        // Act
        var series = SeriesFor(new InfluenceTimeline(messages, users), TrendPeriodGrouping.Month, "a");

        // Reactions are dated at the message; the empty February between them is kept as a zero point.

        // Assert
        PointAt(series, Month(2024, 1)).ReactionsReceived.Should().Be(3);
        PointAt(series, Month(2024, 2)).ReactionsReceived.Should().Be(0);
        PointAt(series, Month(2024, 3)).ReactionsReceived.Should().Be(4);
    }

    [Fact]
    public void SelfReply_IsExcluded()
    {
        // Arrange
        var users = TestUsers.Named("a");
        var messages = new[]
        {
            TestMessages.Text("m1", "a", new DateTime(2024, 1, 10, 9, 0, 0, DateTimeKind.Utc), "hi"),
            TestMessages.Text("m2", "a", new DateTime(2024, 1, 11, 9, 0, 0, DateTimeKind.Utc), "me again", replyTo: "m1"),
        };

        // Act
        var series = SeriesFor(new InfluenceTimeline(messages, users), TrendPeriodGrouping.Month, "a");

        // Assert
        series.Points.Sum(point => point.RepliesReceived).Should().Be(0);
    }

    [Fact]
    public void EmptyPeriods_AreKeptAsZeros_DenseAcrossTheCorpus()
    {
        // Arrange
        var users = TestUsers.Named("a", "b");
        var messages = new[]
        {
            TestMessages.Text("m1", "a", new DateTime(2024, 1, 10, 9, 0, 0, DateTimeKind.Utc), "hi",
                reactions: [React("👍", 1)]),
            TestMessages.Text("m2", "a", new DateTime(2024, 4, 10, 9, 0, 0, DateTimeKind.Utc), "hi", reactions: [React("👍", 1)]),
        };

        var series = SeriesFor(new InfluenceTimeline(messages, users), TrendPeriodGrouping.Month, "a");

        // Act
        series.Points.Select(point => point.PeriodStart)
            .Should().Equal(Month(2024, 1), Month(2024, 2), Month(2024, 3), Month(2024, 4));

        // Assert
        series.Points.Select(point => point.ReactionsReceived).Should().Equal(1, 0, 0, 1);
    }

    [Fact]
    public void ServiceLinesYearsAwayFromTheMessages_StretchNoAxis()
    {
        // Arrange
        var users = TestUsers.Named("a", "b");
        var messages = new[]
        {
            TestMessages.Service("created", new DateTime(2020, 5, 1, 9, 0, 0, DateTimeKind.Utc)),
            TestMessages.Text("m1", "a", new DateTime(2024, 1, 10, 9, 0, 0, DateTimeKind.Utc), "hi"),
            TestMessages.Text("r1", "b", new DateTime(2024, 2, 5, 9, 0, 0, DateTimeKind.Utc), "answer", replyTo: "m1"),
            TestMessages.Service("left", new DateTime(2026, 5, 1, 9, 0, 0, DateTimeKind.Utc)),
        };

        // Act
        var series = SeriesFor(new InfluenceTimeline(messages, users), TrendPeriodGrouping.Month, "a");

        // Assert
        series.Points.Select(point => point.PeriodStart).Should().Equal(Month(2024, 1), Month(2024, 2));
    }

    [Fact]
    public void Series_CoverEveryParticipant_WithAlignedAxes()
    {
        // Arrange
        var (messages, users) = GroupConversation.Build(12, includeMentions: true);

        // Act
        var timeline = new InfluenceTimeline(messages, users);

        // Assert
        foreach (var grouping in Enum.GetValues<TrendPeriodGrouping>())
        {
            var series = timeline.PointsByGrouping[grouping];
            series.Should().HaveCount(users.Count);
            series.Select(s => s.UserId).Should().BeEquivalentTo(users.Select(u => u.Id));
            var axis = series[0].Points.Select(point => point.PeriodStart).ToList();
            series.Should().OnlyContain(s => s.Points.Select(point => point.PeriodStart).SequenceEqual(axis));
        }
    }

    [Theory]
    [MemberData(nameof(UserCounts))]
    public void Timeline_ConservesRepliesAndReactions_AgainstInfluence(int n)
    {
        // Arrange
        var (messages, users) = GroupConversation.Build(n, includeMentions: true);

        // Act
        var stats = new DialogAnalysisResult("g", "Group", messages, users, new StatisticsConfiguration(), DialogKind.Group);

        // Assert
        foreach (var grouping in Enum.GetValues<TrendPeriodGrouping>())
        {
            var series = stats.InfluenceTimeline.PointsByGrouping[grouping];
            series.Sum(s => s.Points.Sum(point => point.RepliesReceived))
                .Should().Be(stats.Influence.TotalReceivedReplies);
            series.Sum(s => s.Points.Sum(point => point.ReactionsReceived))
                .Should().Be(stats.Influence.TotalReceivedReactions);
        }
    }

    [Fact]
    public void SameInputTwice_ProducesIdenticalOutput()
    {
        // Arrange
        var (messages, users) = GroupConversation.Build(20, includeMentions: true);

        var first = new InfluenceTimeline(messages, users);

        // Act
        var second = new InfluenceTimeline(messages, users);

        // Assert
        foreach (var grouping in Enum.GetValues<TrendPeriodGrouping>())
            first.PointsByGrouping[grouping].Should()
                .BeEquivalentTo(second.PointsByGrouping[grouping], options => options.WithStrictOrdering());
    }

    [Fact]
    public void PrivateDialog_Builds_WithoutThrowing()
    {
        // Arrange
        var (messages, users) = CharacterizationDialog.Build();

        // Act
        var timeline = new InfluenceTimeline(messages, users);

        // Assert
        timeline.PointsByGrouping[TrendPeriodGrouping.Month].Should().HaveCount(users.Count);
    }

    [Fact]
    public void NoMessages_OrNoParticipants_YieldEmptyGroupings_WithoutThrowing()
    {
        // Arrange & Act
        var noParticipants = new InfluenceTimeline(
            [TestMessages.Text("m1", "a", new DateTime(2024, 1, 1, 9, 0, 0, DateTimeKind.Utc), "hi")], []);

        // Assert
        foreach (var grouping in Enum.GetValues<TrendPeriodGrouping>())
            noParticipants.PointsByGrouping[grouping].Should().BeEmpty();
    }

    private static InfluenceTrendSeries SeriesFor(InfluenceTimeline timeline, TrendPeriodGrouping grouping, string userId) =>
        timeline.PointsByGrouping[grouping].Single(series => series.UserId == userId);

    private static InfluenceTrendPoint PointAt(InfluenceTrendSeries series, DateTime periodStart) =>
        series.Points.Single(point => point.PeriodStart == periodStart);

    // Labels are culture-dependent (the machine locale abbreviates months), so tests pin the neutral PeriodStart.
    private static DateTime Month(int year, int month) => new(year, month, 1);
}
