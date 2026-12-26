using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Utilities;

using System.Text.RegularExpressions;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Utilities;

public class RegexSearchErrorTextTests
{
    [Theory]
    [InlineData(":)")]
    public void Describe_PatternThatDoesNotParse_PointsAtTheOption(string invalidRegex)
    {
        // Arrange
        var act = () => new Regex(invalidRegex, RegexOptions.None, TimeSpan.FromSeconds(1));
        var exception = act.Should().Throw<RegexParseException>().Which;

        // Act & Assert
        RegexSearchErrorText.Describe(exception).Should()
            .Be("The text is not a valid regular expression. Fix it, or turn off “Use regular expression”.");
    }

    [Fact]
    public void Describe_PatternThatTakesTooLong_AsksForASimplerOne()
    {
        // Act & Assert
        RegexSearchErrorText.Describe(new RegexMatchTimeoutException()).Should()
            .Be("The regular expression takes too long to run. Try a simpler one.");
    }

    [Fact]
    public void Describe_OtherFailure_IsNotWorded()
    {
        // Act & Assert
        RegexSearchErrorText.Describe(new InvalidOperationException()).Should().BeNull();
    }
}
