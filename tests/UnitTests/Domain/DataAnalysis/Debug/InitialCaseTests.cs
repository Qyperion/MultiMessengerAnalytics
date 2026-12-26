using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis.Debug;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Debug;

public class InitialCaseTests
{
    [Theory]
    [InlineData("Hello", InitialCharClass.Uppercase)]
    [InlineData("Ёлка", InitialCharClass.Uppercase)]
    [InlineData("hello", InitialCharClass.Lowercase)]
    [InlineData("ёлка", InitialCharClass.Lowercase)]
    [InlineData("7 days", InitialCharClass.NonLetter)]
    [InlineData("🙂 hi", InitialCharClass.NonLetter)]
    [InlineData("!wow", InitialCharClass.NonLetter)]
    [InlineData(" Hello", InitialCharClass.NonLetter)]
    [InlineData("", InitialCharClass.NonLetter)]
    public void ClassifyFirstChar_ReadsOnlyTheFirstCharacter(string text, InitialCharClass expected) =>
        text.ClassifyFirstChar().Should().Be(expected);

    [Fact]
    public void Breakdown_CountsEachClass_AndTheUppercaseShareOfLetterStartsOnly()
    {
        // Act
        var breakdown = CaseBreakdown.From(["Alpha", "Beta", "gamma", "42", "🙂"]);

        // Assert
        breakdown.Should().Be(new CaseBreakdown(Uppercase: 2, Lowercase: 1, NonLetter: 2));
        breakdown.NotUppercase.Should().Be(3);
        breakdown.UppercasePercentOfLetters.Should().BeApproximately(100.0 * 2 / 3, 1e-9);
    }

    [Fact]
    public void Breakdown_WithoutLetterStarts_HasNoUppercaseShare()
    {
        // Act
        var breakdown = CaseBreakdown.From(["42", "…"]);

        // Assert
        breakdown.UppercasePercentOfLetters.Should().Be(0);
        breakdown.NonLetter.Should().Be(2);
    }
}
