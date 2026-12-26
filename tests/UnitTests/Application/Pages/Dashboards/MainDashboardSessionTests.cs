using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Pages.Dashboards;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.Dashboards;

public class MainDashboardSessionTests
{
    private static readonly DateTime CreatedHere = new(2026, 10, 27, 17, 8, 0, DateTimeKind.Utc);
    private static readonly DateTime CreatedElsewhere = new(2026, 10, 28, 20, 31, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData("here")]
    [InlineData("other")]
    public void SessionCreatedAt_ReadsTheSessionThisPageIsSignedInWith(string signedInAs)
    {
        // Arrange
        var sessions = new RecordingSessionManager();
        sessions.Sessions.Add(new SessionInfo { SessionId = "here", CreatedAt = CreatedHere });
        sessions.Sessions.Add(new SessionInfo { SessionId = "other", CreatedAt = CreatedElsewhere });

        // Act
        var createdAt = new TestDashboard(sessions, new ScopedAppState { SessionId = signedInAs }).SessionCreatedAt;

        // Assert
        createdAt.Should().Be(signedInAs == "here" ? CreatedHere : CreatedElsewhere);
    }

    [Fact]
    public void SessionCreatedAt_ForASessionDeletedElsewhere_IsUnknown()
    {
        // Arrange & Act
        var createdAt = new TestDashboard(new RecordingSessionManager(), new ScopedAppState { SessionId = "gone" }).SessionCreatedAt;

        // Assert
        createdAt.Should().BeNull();
    }

    private sealed class TestDashboard : MainDashboardComponent
    {
        public TestDashboard(ISessionManager sessions, ScopedAppState appState)
        {
            SessionManager = sessions;
            AppState = appState;
        }
    }
}
