using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using System.Security.Claims;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Services;

public class SessionManagerExtensionsTests
{
    [Theory]
    [InlineData("pending", true)]
    [InlineData("finished", false)]
    [InlineData("deleted", false)]
    public void IsSignInUnfinished_JudgesTheSessionThePageIsSignedInWith(string signedInAs, bool expected)
    {
        // Arrange
        var sessions = Sessions();

        // Act
        var isUnfinished = sessions.IsSignInUnfinished(SignedInAs(signedInAs));

        // Assert
        isUnfinished.Should().Be(expected);
    }

    [Fact]
    public void IsSignInUnfinished_WithoutASessionInTheSignIn_IsFalse()
    {
        // Arrange & Act
        var isUnfinished = Sessions().IsSignInUnfinished(new UserPrincipal(new ClaimsIdentity()));

        // Assert
        isUnfinished.Should().BeFalse();
    }

    [Theory]
    [InlineData("pending", false)]
    [InlineData("finished", true)]
    public void IsSignedIn_TakesOnlyAFinishedSignIn(string signedInAs, bool expected)
    {
        // Arrange
        var sessions = Sessions();

        // Act
        var isSignedIn = sessions.IsSignedIn(SignedInAs(signedInAs));

        // Assert
        isSignedIn.Should().Be(expected);
    }

    [Fact]
    public void IsSignedIn_WithoutAnAuthenticatedUser_IsFalse()
    {
        // Arrange
        var sessions = Sessions();

        // Act
        var isSignedIn = sessions.IsSignedIn(new UserPrincipal(new ClaimsIdentity()));

        // Assert
        isSignedIn.Should().BeFalse();
        sessions.IsSignedIn(null).Should().BeFalse();
    }

    private static RecordingSessionManager Sessions()
    {
        var sessions = new RecordingSessionManager();
        sessions.Sessions.Add(new SessionInfo { SessionId = "pending", ProviderName = "Telegram", IsPending = true });
        sessions.Sessions.Add(new SessionInfo { SessionId = "finished", ProviderName = "Telegram", AccountName = "Остап" });
        return sessions;
    }

    private static UserPrincipal SignedInAs(string sessionId) =>
        new(new ClaimsIdentity([new Claim(ClaimTypes.Sid, sessionId)], "Test"));
}
