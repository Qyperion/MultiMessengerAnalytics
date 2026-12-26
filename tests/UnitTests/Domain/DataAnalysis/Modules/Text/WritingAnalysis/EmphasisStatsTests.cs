using AwesomeAssertions;

using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Text.WritingAnalysis;

public class EmphasisStatsTests
{
    [Fact]
    public void Shouting_AllUpperLongMessage_ShouldBeCountedAsShouting()
    {
        // Arrange
        var messages = TestMessages.Texts("HELLO WORLD");

        // Act
        var pattern = AnalysisModules.WritingPattern(messages);

        // Assert
        pattern.ShoutingMessagesCount.Should().Be(1);
        pattern.ShoutingMessagesPercentage.Should().BeApproximately(100.0, 0.0001);
    }

    [Fact]
    public void Shouting_ShortAllUpperMessage_ShouldNotCount()
    {
        // Arrange — "HI" is below the ShoutingMinMessageLength threshold of 5.
        var messages = TestMessages.Texts("HI");

        // Act
        var pattern = AnalysisModules.WritingPattern(messages);

        // Assert
        pattern.ShoutingMessagesCount.Should().Be(0);
        pattern.ShoutingMessagesPercentage.Should().Be(0);
    }

    [Fact]
    public void Shouting_HalfUpperHalfLower_ShouldNotCount()
    {
        // Arrange — exactly 50% upper, must be strictly greater than 50% to count.
        var messages = TestMessages.Texts("AbCdEf");

        // Act
        var pattern = AnalysisModules.WritingPattern(messages);

        // Assert
        pattern.ShoutingMessagesCount.Should().Be(0);
    }

    [Fact]
    public void Shouting_MixedMessages_PercentageReflectsRatio()
    {
        // Arrange
        var messages = TestMessages.Texts("HELLO WORLD", "HOW ARE YOU", "i am fine thanks", "ok bye");

        // Act
        var pattern = AnalysisModules.WritingPattern(messages);

        // Assert
        pattern.ShoutingMessagesCount.Should().Be(2);
        pattern.ShoutingMessagesPercentage.Should().BeApproximately(50.0, 0.0001);
    }

    [Fact]
    public void Stretching_TripleLetters_ShouldBeDetected()
    {
        // Arrange
        var messages = TestMessages.Texts("привіііт");

        // Act
        var pattern = AnalysisModules.WritingPattern(messages);

        // Assert
        pattern.StretchingMessagesCount.Should().Be(1);
        pattern.StretchingMessagesPercentage.Should().BeApproximately(100.0, 0.0001);
    }

    [Fact]
    public void Stretching_DoubleLetters_ShouldNotBeDetected()
    {
        // Arrange — natural double letters such as "hello" must not register as stretching.
        var messages = TestMessages.Texts("hello");

        // Act
        var pattern = AnalysisModules.WritingPattern(messages);

        // Assert
        pattern.StretchingMessagesCount.Should().Be(0);
    }

    [Fact]
    public void Stretching_LatinAndCyrillic_ShouldWorkForBoth()
    {
        // Arrange
        var messages = TestMessages.Texts("Allllrrright", "ноооо", "ok");

        // Act
        var pattern = AnalysisModules.WritingPattern(messages);

        // Assert
        pattern.StretchingMessagesCount.Should().Be(2);
    }

    [Theory]
    [InlineData("Aaa")]
    [InlineData("o o o")]
    [InlineData("hm-mm")]
    [InlineData("!!! 1000")]
    [InlineData("\U0001F602\U0001F602\U0001F602")]
    [InlineData("e\u0301e\u0301e\u0301")]
    [InlineData("oo\nooh")]
    public void Stretching_WantsOneLetterThreeTimesInARow_InOneCase(string text)
    {
        // Act
        var pattern = AnalysisModules.WritingPattern(TestMessages.Texts(text));

        // Assert
        pattern.StretchingMessagesCount.Should().Be(0);
    }

    [Fact]
    public void Emphasis_EmptyMessages_HasZeroCountsAndNoShares()
    {
        // Arrange
        var messages = TestMessages.Texts();

        // Act
        var pattern = AnalysisModules.WritingPattern(messages);

        // Assert
        pattern.ShoutingMessagesCount.Should().Be(0);
        pattern.ShoutingMessagesPercentage.Should().BeNull();
        pattern.StretchingMessagesCount.Should().Be(0);
        pattern.StretchingMessagesPercentage.Should().BeNull();
    }

    [Fact]
    public void Shouting_FiveUppercaseLetters_IsTheShortestMessageThatCounts()
    {
        // Arrange
        var messages = TestMessages.Texts("HEY", "HELLO", "normal");

        // Act
        var pattern = AnalysisModules.WritingPattern(messages);

        // Assert
        pattern.ShoutingMessagesCount.Should().Be(1);
        pattern.ShoutingMessagesPercentage.Should().BeApproximately(100.0 / 3, 0.0001);
    }

    [Fact]
    public void Stretching_MixedMessages_PercentageReflectsRatio()
    {
        // Arrange
        var messages = TestMessages.Texts("soooo", "привіііт", "plain");

        // Act
        var pattern = AnalysisModules.WritingPattern(messages);

        // Assert
        pattern.StretchingMessagesCount.Should().Be(2);
        pattern.StretchingMessagesPercentage.Should().BeApproximately(100.0 * 2 / 3, 0.0001);
    }
}
