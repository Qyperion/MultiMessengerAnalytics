using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Workflows;
using MultiMessengerAnalytics.Application.Workflows.Steps;
using MultiMessengerAnalytics.ConversationProvider.Exceptions;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Workflows;

public class LoadFailureReasonTests
{
    [Theory]
    [InlineData(12 * 60, "12 min")]
    [InlineData(12 * 60 + 1, "13 min")]
    [InlineData(23 * 60 * 60, "23 h")]
    public void Of_AWaitTooLong_IsItsOwnSentence(int seconds, string wait)
    {
        // Act
        var reason = LoadFailureReason.Of(new ThrottleWaitTooLongException("Telegram", TimeSpan.FromSeconds(seconds)));

        // Assert
        reason.Should().Be($"Telegram asked to wait {wait} before continuing — please try again later.");
    }

    [Fact]
    public void Of_TheSessionsEnd_SaysWhoEndedIt_WithoutTheCode()
    {
        // Arrange
        var ended = new ProviderSessionEndedException("Telegram", new InvalidOperationException("AUTH_KEY_UNREGISTERED"));

        // Act
        var reason = LoadFailureReason.Of(new InvalidOperationException("step failed", ended));

        // Assert
        reason.Should().Be("Telegram ended this session. Sign in again to go on.");
    }

    [Fact]
    public void Of_AnyOtherError_PutsTheInnermostMessageIntoASentence()
    {
        // Act
        var reason = LoadFailureReason.Of(new InvalidOperationException("step failed", new InvalidOperationException("CHANNEL_PRIVATE")));

        // Assert
        reason.Should().Be("The load stopped with an error: CHANNEL_PRIVATE");
    }
}
