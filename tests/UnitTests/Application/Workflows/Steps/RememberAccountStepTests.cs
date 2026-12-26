using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Workflows.Steps;
using MultiMessengerAnalytics.ConversationProvider.Extensions;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.Infrastructure.Auth.Services;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Workflows.Steps;

public class RememberAccountStepTests
{
    private const string SavedPhoto = "data:image/jpeg;base64,BBBB";

    [Fact]
    public void Run_WithALoadedPhoto_KeepsItOnTheSession()
    {
        // Arrange
        var sessions = SessionWithPhoto(null);
        var user = WorkflowTestFactory.User("me");
        user.SetPhoto("data:image/jpeg;base64,AAAA");
        var step = new RememberAccountStep(sessions) { AppState = new ScopedAppState { SessionId = "s1" }, User = user };

        // Act
        step.Run(new FakeStepExecutionContext());

        // Assert
        sessions.Get("s1")!.PhotoSrc.Should().Be("data:image/jpeg;base64,AAAA");
    }

    [Fact]
    public void Run_ForAnAccountWithoutAPhoto_ClearsTheSavedOne()
    {
        // Arrange
        var sessions = SessionWithPhoto(SavedPhoto);
        var user = WorkflowTestFactory.User("me");
        user.Photo = null;
        var step = new RememberAccountStep(sessions) { AppState = new ScopedAppState { SessionId = "s1" }, User = user };

        // Act
        step.Run(new FakeStepExecutionContext());

        // Assert
        sessions.Get("s1")!.PhotoSrc.Should().BeNull();
    }

    [Fact]
    public void Run_WhenTheSessionStoreRefuses_LetsTheWorkflowGoOn()
    {
        // Arrange
        var step = new RememberAccountStep(new LockedSessionStore())
        {
            AppState = new ScopedAppState { SessionId = "s1" },
            User = WorkflowTestFactory.User("me"),
        };

        // Act
        var result = step.Run(new FakeStepExecutionContext());

        // Assert
        result.Proceed.Should().BeTrue();
    }

    [Fact]
    public void Run_WhenThePhotoDidNotDownload_KeepsTheSavedOne()
    {
        // Arrange
        var sessions = SessionWithPhoto(SavedPhoto);
        var user = WorkflowTestFactory.User("me");
        user.Photo = new DtoPhoto();
        var step = new RememberAccountStep(sessions) { AppState = new ScopedAppState { SessionId = "s1" }, User = user };

        // Act
        step.Run(new FakeStepExecutionContext());

        // Assert
        sessions.Get("s1")!.PhotoSrc.Should().Be(SavedPhoto);
    }

    private static InMemorySessionStore SessionWithPhoto(string? photoSrc) => new(new SessionInfo { SessionId = "s1", PhotoSrc = photoSrc });

    private sealed class LockedSessionStore : ISessionStore
    {
        public IReadOnlyList<SessionInfo> List() => throw Locked();
        public SessionInfo? Get(string sessionId) => throw Locked();
        public void Upsert(SessionInfo session) => throw Locked();
        public void Remove(string sessionId) => throw Locked();

        private static IOException Locked() => new("The session store is locked.");
    }
}
