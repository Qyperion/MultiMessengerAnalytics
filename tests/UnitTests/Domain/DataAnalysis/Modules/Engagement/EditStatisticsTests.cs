using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Engagement;
using MultiMessengerAnalytics.Domain.Models;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Engagement;

public class EditStatisticsTests
{
    private static readonly DateTime BaseDate = new(2024, 1, 1, 10, 0, 0);

    [Fact]
    public void EmptyMessages_ReturnsZeroMetrics()
    {
        // Arrange
        var messages = Array.Empty<Message>();

        // Act
        var statistics = new EditStatistics(new MessagesCache(messages));

        // Assert
        statistics.TotalMessages.Should().Be(0);
        statistics.EditedMessagesCount.Should().Be(0);
        statistics.EditPercentage.Should().Be(0);
        statistics.AverageTimeToEditMinutes.Should().BeNull();
        statistics.MedianTimeToEditMinutes.Should().BeNull();
        statistics.FastestEditMinutes.Should().BeNull();
        statistics.SlowestEditMinutes.Should().BeNull();
        statistics.QuickEditsCount.Should().Be(0);
        statistics.LateEditsCount.Should().Be(0);
    }

    [Fact]
    public void NoEditedMessages_SetsTotalMessagesAndLeavesEditMetricsZero()
    {
        // Arrange
        var messages = new[]
        {
            Message(minutesAfterBase: 0),
            Message(minutesAfterBase: 1)
        };

        // Act
        var statistics = new EditStatistics(new MessagesCache(messages));

        // Assert
        statistics.TotalMessages.Should().Be(2);
        statistics.EditedMessagesCount.Should().Be(0);
        statistics.EditPercentage.Should().Be(0);
        statistics.AverageTimeToEditMinutes.Should().BeNull();
        statistics.MedianTimeToEditMinutes.Should().BeNull();
        statistics.QuickEditsCount.Should().Be(0);
        statistics.LateEditsCount.Should().Be(0);
    }

    [Fact]
    public void MixedEditedAndNonEditedMessages_CalculateEditedCountAndPercentage()
    {
        // Arrange
        var messages = new[]
        {
            Message(minutesAfterBase: 0, editAfterMinutes: 5),
            Message(minutesAfterBase: 1),
            Message(minutesAfterBase: 2, editAfterMinutes: 10),
            Message(minutesAfterBase: 3)
        };

        // Act
        var statistics = new EditStatistics(new MessagesCache(messages));

        // Assert
        statistics.TotalMessages.Should().Be(4);
        statistics.EditedMessagesCount.Should().Be(2);
        statistics.EditPercentage.Should().Be(50);
    }

    [Fact]
    public void EditAfterThirtySeconds_CountsAsQuickEdit()
    {
        // Arrange
        var messages = new[] { Message(minutesAfterBase: 0, editAfterMinutes: 0.5) };

        // Act
        var statistics = new EditStatistics(new MessagesCache(messages));

        // Assert
        statistics.QuickEditsCount.Should().Be(1);
        statistics.LateEditsCount.Should().Be(0);
        statistics.AverageTimeToEditMinutes.Should().Be(0.5);
    }

    [Fact]
    public void EditAtExactlyOneMinute_IsNotQuickAndFallsInTheSecondBucket()
    {
        // Arrange
        var messages = new[] { Message(minutesAfterBase: 0, editAfterMinutes: 1) };

        // Act
        var statistics = new EditStatistics(new MessagesCache(messages));

        // Assert
        statistics.QuickEditsCount.Should().Be(0);
        statistics.LateEditsCount.Should().Be(0);
        statistics.EditTimeBuckets[0].Count.Should().Be(0);
        statistics.EditTimeBuckets[1].Count.Should().Be(1);
    }

    [Fact]
    public void EditAtSixtyMinutes_CountsAsLateEdit()
    {
        // Arrange
        var messages = new[] { Message(minutesAfterBase: 0, editAfterMinutes: 60) };

        // Act
        var statistics = new EditStatistics(new MessagesCache(messages));

        // Assert
        statistics.QuickEditsCount.Should().Be(0);
        statistics.LateEditsCount.Should().Be(1);
        statistics.AverageTimeToEditMinutes.Should().Be(60);
    }

    [Fact]
    public void NegativeEditTime_CountsAsEditedButIsExcludedFromTimingMetrics()
    {
        // Arrange
        var messages = new[] { Message(minutesAfterBase: 10, editAfterMinutes: -5) };

        // Act
        var statistics = new EditStatistics(new MessagesCache(messages));

        // Assert
        statistics.EditedMessagesCount.Should().Be(1);
        statistics.EditPercentage.Should().Be(100);
        statistics.AverageTimeToEditMinutes.Should().BeNull();
        statistics.MedianTimeToEditMinutes.Should().BeNull();
        statistics.FastestEditMinutes.Should().BeNull();
        statistics.SlowestEditMinutes.Should().BeNull();
        statistics.QuickEditsCount.Should().Be(0);
        statistics.LateEditsCount.Should().Be(0);
    }

    [Fact]
    public void OddValidEditTimes_CalculateMedianAverageAndExtremes()
    {
        // Arrange
        var messages = new[]
        {
            Message(minutesAfterBase: 0, editAfterMinutes: 1),
            Message(minutesAfterBase: 1, editAfterMinutes: 5),
            Message(minutesAfterBase: 2, editAfterMinutes: 9)
        };

        // Act
        var statistics = new EditStatistics(new MessagesCache(messages));

        // Assert
        statistics.AverageTimeToEditMinutes.Should().Be(5);
        statistics.MedianTimeToEditMinutes.Should().Be(5);
        statistics.FastestEditMinutes.Should().Be(1);
        statistics.SlowestEditMinutes.Should().Be(9);
    }

    [Fact]
    public void EvenValidEditTimes_CalculateMedian()
    {
        // Arrange
        var messages = new[]
        {
            Message(minutesAfterBase: 0, editAfterMinutes: 2),
            Message(minutesAfterBase: 1, editAfterMinutes: 4),
            Message(minutesAfterBase: 2, editAfterMinutes: 8),
            Message(minutesAfterBase: 3, editAfterMinutes: 10)
        };

        // Act
        var statistics = new EditStatistics(new MessagesCache(messages));

        // Assert — honest median of {2, 4, 8, 10} averages the two central values.
        statistics.MedianTimeToEditMinutes.Should().Be(6);
    }

    private static Message Message(int minutesAfterBase, double? editAfterMinutes = null)
    {
        var date = BaseDate.AddMinutes(minutesAfterBase);

        return new Message
        {
            MessageId = Guid.NewGuid().ToString(),
            Date = date,
            Text = "message",
            EditDate = editAfterMinutes.HasValue ? date.AddMinutes(editAfterMinutes.Value) : null
        };
    }
}
