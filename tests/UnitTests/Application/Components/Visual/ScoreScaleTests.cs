using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Components.Visual;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Components.Visual;

public class ScoreScaleTests
{
    [Theory]
    [InlineData(57.11, "width:57.11%;")]
    [InlineData(0, "width:0%;")]
    [InlineData(100, "width:100%;")]
    [InlineData(-3, "width:0%;")]
    [InlineData(140, "width:100%;")]
    public void Fill_IsTheScoresShareOfTheTrack_KeptInsideIt_InACssNumber(double score, string style)
    {
        // Arrange
        using var culture = CultureScope.Use("uk-UA");

        // Act
        var scale = new Scale(score, "Sync score");

        // Assert
        scale.Fill.Should().Be(style);
    }

    [Fact]
    public void Title_NamesTheScoreAndItsValue()
    {
        // Act
        var scale = new Scale(89.1, "Balance");

        // Assert
        scale.Hover.Should().StartWith("Balance: 89").And.EndWith("%");
    }

    private sealed class Scale : ScoreScaleComponent
    {
        public Scale(double score, string label)
        {
            ValuePercent = score;
            Label = label;
        }

        public string Fill => FillStyle;

        public string Hover => Title;
    }
}
