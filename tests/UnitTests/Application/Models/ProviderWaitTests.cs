using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models;

public class ProviderWaitTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 15, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(75_000, "Lumen asked to wait — resuming in 1m 15s")]
    [InlineData(3_000, "Lumen asked to wait — resuming in 3s")]
    [InlineData(200, "Lumen asked to wait — resuming in 1s")]
    [InlineData(0, "Lumen asked to wait — resuming now")]
    [InlineData(-500, "Lumen asked to wait — resuming now")]
    public void Sentence_CountsTheWholeSecondsLeft_AndOnceThePauseIsOverSaysItResumes(int millisecondsLeft, string expected)
    {
        // Arrange
        var wait = new ProviderWait("Lumen", Now + TimeSpan.FromMilliseconds(millisecondsLeft));

        // Act
        var sentence = wait.Sentence(Now);

        // Assert
        sentence.Should().Be(expected);
    }
}
