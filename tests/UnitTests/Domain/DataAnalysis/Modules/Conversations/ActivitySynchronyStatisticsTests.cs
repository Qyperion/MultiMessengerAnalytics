using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Conversations;
using MultiMessengerAnalytics.Domain.Models;

using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Conversations;

public class ActivitySynchronyStatisticsTests
{
    private static readonly DateTime BaseDate = new(2024, 1, 15);

    private static Message MakeMessage(string userId, int hour, int messageId)
    {
        return new Message
        {
            MessageId = messageId.ToString(CultureInfo.InvariantCulture),
            FromId = userId,
            Date = BaseDate.AddHours(hour),
            Text = "x",
        };
    }

    [Fact]
    public void MostSharedHour_IsTheHourOfLargestOverlap()
    {
        // Arrange — both write at 9 and 21, but 21 holds half of each one's messages.
        var messages = new List<Message>
        {
            MakeMessage("u1", 9, 1), MakeMessage("u1", 21, 2), MakeMessage("u1", 21, 3), MakeMessage("u1", 14, 4),
            MakeMessage("u2", 9, 5), MakeMessage("u2", 21, 6), MakeMessage("u2", 21, 7), MakeMessage("u2", 3, 8),
        };

        // Act
        var statistics = new ActivitySynchronyStatistics(messages);

        // Assert
        statistics.MostSharedHour!.Hour.Should().Be(21);
        statistics.MostSharedHour.OverlapScore.Should().BeApproximately(0.5, 1e-9);
    }

    [Fact]
    public void MostSharedHour_IsNull_WhenUsersAreNeverActiveTogether()
    {
        // Arrange
        var messages = new List<Message> { MakeMessage("u1", 9, 1), MakeMessage("u2", 21, 2) };

        // Act
        var statistics = new ActivitySynchronyStatistics(messages);

        // Assert
        statistics.MostSharedHour.Should().BeNull();
    }

    [Fact]
    public void Synchrony_NoMessages_ShouldHaveScoreZero()
    {
        // Arrange
        var messages = Array.Empty<Message>();

        // Act
        var statistics = new ActivitySynchronyStatistics(messages);

        // Assert
        statistics.OverallSyncScore.Should().Be(0);
        statistics.ByHour.Should().BeEmpty();
        statistics.TopActiveHoursByUser.Should().BeEmpty();
    }

    [Fact]
    public void Synchrony_TwoUsersIdenticalActivity_ShouldHaveScoreOne()
    {
        // Arrange
        var messages = new List<Message>();
        int id = 0;
        for (int hour = 9; hour < 17; hour++)
        {
            messages.Add(MakeMessage("u1", hour, id++));
            messages.Add(MakeMessage("u2", hour, id++));
        }

        // Act
        var statistics = new ActivitySynchronyStatistics(messages);

        // Assert
        statistics.OverallSyncScore.Should().BeApproximately(1.0, 0.0001);
        statistics.ByHour.Should().HaveCount(24);
    }

    [Fact]
    public void Synchrony_NonOverlappingHours_ShouldHaveScoreZero()
    {
        // Arrange
        var messages = new List<Message>();
        int id = 0;
        for (int hour = 0; hour < 6; hour++)
            messages.Add(MakeMessage("u1", hour, id++));
        for (int hour = 12; hour < 18; hour++)
            messages.Add(MakeMessage("u2", hour, id++));

        // Act
        var statistics = new ActivitySynchronyStatistics(messages);

        // Assert
        statistics.OverallSyncScore.Should().Be(0);
        foreach (var bucket in statistics.ByHour)
            bucket.OverlapScore.Should().Be(0);
    }

    [Fact]
    public void Synchrony_PartialOverlap_ShouldBeBetweenZeroAndOne()
    {
        // Arrange — u1 splits between hours 10 and 14; u2 splits between hours 10 and 20.
        // Only hour 10 has overlap from both users.
        var messages = new List<Message>();
        int id = 0;
        for (int i = 0; i < 4; i++)
            messages.Add(MakeMessage("u1", 10, id++));
        for (int i = 0; i < 4; i++)
            messages.Add(MakeMessage("u1", 14, id++));
        for (int i = 0; i < 4; i++)
            messages.Add(MakeMessage("u2", 10, id++));
        for (int i = 0; i < 4; i++)
            messages.Add(MakeMessage("u2", 20, id++));

        // Act
        var statistics = new ActivitySynchronyStatistics(messages);

        // Assert
        statistics.OverallSyncScore.Should().BeGreaterThan(0);
        statistics.OverallSyncScore.Should().BeLessThan(1);
        statistics.ByHour[10].OverlapScore.Should().BeApproximately(0.5, 0.0001);
        statistics.ByHour[14].OverlapScore.Should().Be(0);
        statistics.ByHour[20].OverlapScore.Should().Be(0);
    }

    [Fact]
    public void MeanPairwiseSyncScore_TwoUsers_EqualsOverallSyncScore()
    {
        // Arrange — for a two-user dialog the all-user minimum and the single pair's overlap are the same number,
        // so the group-oriented measure must reproduce the established 2-user value exactly.
        var messages = new List<Message>();
        int id = 0;
        for (int i = 0; i < 4; i++)
            messages.Add(MakeMessage("u1", 10, id++));
        for (int i = 0; i < 4; i++)
            messages.Add(MakeMessage("u1", 14, id++));
        for (int i = 0; i < 4; i++)
            messages.Add(MakeMessage("u2", 10, id++));
        for (int i = 0; i < 4; i++)
            messages.Add(MakeMessage("u2", 20, id++));

        // Act
        var statistics = new ActivitySynchronyStatistics(messages);

        // Assert
        statistics.MeanPairwiseSyncScore.Should().BeApproximately(statistics.OverallSyncScore, 0.0001);
    }

    [Fact]
    public void MeanPairwiseSyncScore_OneSilentMember_DoesNotCollapseLikeOverall()
    {
        // Arrange — u1 and u2 are perfectly in sync at hour 10; u3 is active only at hour 20. The all-user
        // minimum zeroes every hour (no hour has all three active), driving OverallSyncScore to 0, while the
        // pairwise mean still credits the u1/u2 overlap.
        var messages = new List<Message>();
        int id = 0;
        for (int i = 0; i < 5; i++)
            messages.Add(MakeMessage("u1", 10, id++));
        for (int i = 0; i < 5; i++)
            messages.Add(MakeMessage("u2", 10, id++));
        for (int i = 0; i < 5; i++)
            messages.Add(MakeMessage("u3", 20, id++));

        // Act
        var statistics = new ActivitySynchronyStatistics(messages);

        // Assert
        statistics.OverallSyncScore.Should().Be(0);
        statistics.MeanPairwiseSyncScore.Should().BeInRange(0, 1);
        statistics.MeanPairwiseSyncScore.Should().BeGreaterThan(statistics.OverallSyncScore);
        // One in-sync pair out of three pairs (u1u2 = 1, u1u3 = 0, u2u3 = 0) → mean = 1/3.
        statistics.MeanPairwiseSyncScore.Should().BeApproximately(1.0 / 3.0, 0.0001);
    }

    [Fact]
    public void MeanPairwiseSyncScore_SingleUser_IsZero()
    {
        // Arrange
        var messages = new List<Message>();
        for (int hour = 8; hour < 12; hour++)
            messages.Add(MakeMessage("u1", hour, hour));

        // Act
        var statistics = new ActivitySynchronyStatistics(messages);

        // Assert
        statistics.MeanPairwiseSyncScore.Should().Be(0);
    }

    [Fact]
    public void Synchrony_SingleUser_OverallSyncScoreIsZero()
    {
        // Arrange — synchrony is undefined for a single-user dialog; the score should be 0, not the
        // mathematically vacuous "self-similarity = 1.0" the older implementation produced.
        var messages = new List<Message>();
        for (int hour = 8; hour < 12; hour++)
            messages.Add(MakeMessage("u1", hour, hour));

        // Act
        var statistics = new ActivitySynchronyStatistics(messages);

        // Assert
        statistics.OverallSyncScore.Should().Be(0);
        statistics.ByHour.Should().BeEmpty();
        statistics.TopActiveHoursByUser.Should().ContainKey("u1");
    }

    [Fact]
    public void Synchrony_ShouldIgnoreMessagesWithEmptyFromId()
    {
        // Arrange
        var messages = new List<Message>
        {
            new() { MessageId = "1", FromId = string.Empty, Date = BaseDate.AddHours(10), Text = "system" },
            MakeMessage("u1", 10, 2),
            MakeMessage("u2", 10, 3),
        };

        // Act
        var statistics = new ActivitySynchronyStatistics(messages);

        // Assert
        statistics.TopActiveHoursByUser.Should().HaveCount(2);
        statistics.OverallSyncScore.Should().BeApproximately(1.0, 0.0001);
    }

    [Fact]
    public void Synchrony_TopActiveHours_ShouldReturnHighestActivityHours()
    {
        // Arrange — u1: heaviest at hours 10 (5x), 14 (3x), 20 (2x), 5 (1x).
        var messages = new List<Message>();
        int id = 0;
        for (int i = 0; i < 5; i++) messages.Add(MakeMessage("u1", 10, id++));
        for (int i = 0; i < 3; i++) messages.Add(MakeMessage("u1", 14, id++));
        for (int i = 0; i < 2; i++) messages.Add(MakeMessage("u1", 20, id++));
        messages.Add(MakeMessage("u1", 5, id++));

        // Act
        var statistics = new ActivitySynchronyStatistics(messages);

        // Assert — keys are user ids (FromId), not display names.
        statistics.TopActiveHoursByUser.Should().ContainKey("u1");
        var top = statistics.TopActiveHoursByUser["u1"];
        top.Should().HaveCount(3);
        top.Should().StartWith(10).And.Contain(14).And.Contain(20);
        top[0].Should().Be(10);
    }
}
