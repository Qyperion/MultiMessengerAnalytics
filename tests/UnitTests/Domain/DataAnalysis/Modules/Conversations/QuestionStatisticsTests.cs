using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Conversations;
using MultiMessengerAnalytics.Domain.Models;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Conversations;

public class QuestionStatisticsTests
{
    private static readonly DateTime BaseDate = new(2024, 1, 1, 10, 0, 0);

    [Fact]
    public void EmptyMessages_ReturnsZeroMetrics()
    {
        // Arrange
        var messages = Array.Empty<Message>();

        // Act
        var statistics = new QuestionStatistics(new MessagesCache(messages));

        // Assert
        statistics.TotalTextMessages.Should().Be(0);
        statistics.QuestionsCount.Should().Be(0);
        statistics.QuestionsPercentage.Should().BeNull();
    }

    [Fact]
    public void CountsMessagesContainingQuestionMark_IncludingMixedPunctuation()
    {
        // Arrange
        var messages = new[]
        {
            Message("are you ok?"),
            Message("really?!"),
            Message("what???"),
            Message("just a statement."),
            Message("no punctuation"),
        };

        // Act
        var statistics = new QuestionStatistics(new MessagesCache(messages));

        // Assert
        statistics.TotalTextMessages.Should().Be(5);
        statistics.QuestionsCount.Should().Be(3);
        statistics.QuestionsPercentage.Should().BeApproximately(60, 0.001);
    }

    [Fact]
    public void ForwardedAndEmptyMessages_AreExcludedFromDenominator()
    {
        // Arrange — forwarded and whitespace-only messages are not user-authored text.
        var messages = new[]
        {
            Message("real question?"),
            Message("forwarded question?", isForwarded: true),
            Message("   "),
            Message("plain statement"),
        };

        // Act
        var statistics = new QuestionStatistics(new MessagesCache(messages));

        // Assert
        statistics.TotalTextMessages.Should().Be(2);
        statistics.QuestionsCount.Should().Be(1);
        statistics.QuestionsPercentage.Should().Be(50);
    }

    [Theory]
    [InlineData("plain", false)]
    [InlineData("question?", true)]
    [InlineData("emphatic?!", true)]
    [InlineData("", false)]
    [InlineData("   ", false)]
    public void IsQuestion_DetectsQuestionMark(string text, bool expected)
    {
        // Act & Assert
        MessageTextRules.IsQuestion(text).Should().Be(expected);
    }

    private static Message Message(string text, bool isForwarded = false) => new()
    {
        MessageId = Guid.NewGuid().ToString(),
        FromId = "u1",
        Date = BaseDate,
        Text = text,
        IsForwarded = isForwarded,
    };
}
