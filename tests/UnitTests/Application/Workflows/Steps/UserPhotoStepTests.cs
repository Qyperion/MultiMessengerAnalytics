using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Workflows.Middlewares;
using MultiMessengerAnalytics.Application.Workflows.Steps;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Exceptions;
using MultiMessengerAnalytics.ConversationProvider.Extensions;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Workflows.Steps;

// The caching middleware calls GetStepName(), which reads User.Id, before the step's own null guard.
[Collection(NoRetryDelay.Collection)]
public class UserPhotoStepTests
{
    [Fact]
    public async Task RunAsync_ProviderWithoutPhotos_KeepsTheGeneratedAvatarWithoutAsking()
    {
        // Arrange
        var provider = new FakeDataProvider { Capabilities = ProviderSets.AllCapabilities & ~ProviderCapabilities.Photos };
        var state = WorkflowTestFactory.State(provider);
        var user = WorkflowTestFactory.User();
        user.SetPhoto("data:image/svg+xml;base64,generated");
        var step = new UserPhotoStep { AppState = state, User = user };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(state));

        // Assert
        provider.GetPhotoCalls.Should().Be(0);
        user.Photo!.PhotoSrc.Should().Be("data:image/svg+xml;base64,generated");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RunAsync_APhotoThatDoesNotComeNow_IsAskedForOnce_AndLeftToTheNextOpen(bool isThrottled)
    {
        // Arrange
        var provider = new FakeDataProvider
        {
            PhotoHandler = (_, _) => throw (isThrottled
                ? new ProviderThrottledException("Messenger", TimeSpan.FromSeconds(290), new InvalidOperationException("FLOOD_WAIT_290"))
                : new TransientProviderException(new IOException("the connection broke"))),
        };
        var state = WorkflowTestFactory.State(provider);
        var step = new UserPhotoStep { AppState = state, User = WorkflowTestFactory.User() };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(state));

        // Assert
        provider.GetPhotoCalls.Should().Be(1);
        step.GetStepResult().Should().BeNull();
    }

    [Theory]
    [MemberData(nameof(WorkflowTestFactory.EmptyPhotoPayloads), MemberType = typeof(WorkflowTestFactory))]
    public async Task AUserWithoutAPhoto_IsCachedSo_AndNotWithTheAvatarDrawnInItsPlace(byte[]? answer)
    {
        // Arrange
        const string Drawn = "data:image/svg+xml;base64,initials";
        var cache = new FakeCacheService();
        var state = WorkflowTestFactory.State(new FakeDataProvider { PhotoHandler = (_, _) => Task.FromResult(answer!) }, cache, UserSettings.CacheEverything);
        var user = WorkflowTestFactory.User();
        user.SetPhoto(Drawn);
        var step = new UserPhotoStep { AppState = state, User = user };
        var context = new FakeStepExecutionContext(state);

        // Act
        await new WorkflowStepCachingMiddleware().HandleAsync(context, step, () => step.RunAsync(context));

        // Assert
        cache.SavedEntries.Should().ContainSingle().Which.Entry.Should().Be(new DtoUserPhoto { UserId = user.Id });
        user.Photo!.PhotoSrc.Should().Be(Drawn);
    }

    [Fact]
    public void ShouldBeCached_ReturnsFalse_ForNullUser_EvenWhenPhotoCachingEnabled()
    {
        // Arrange
        var state = WorkflowTestFactory.State(new FakeDataProvider(), settings: UserSettings.CacheEverything);

        // Act
        var step = new UserPhotoStep { AppState = state, User = null! };

        // Assert
        step.ShouldBeCached().Should().BeFalse();
    }

    [Fact]
    public void ShouldBeCached_ReturnsTrue_ForRealUser_WhenPhotoCachingEnabled()
    {
        // Arrange
        var state = WorkflowTestFactory.State(new FakeDataProvider(), settings: UserSettings.CacheEverything);

        // Act
        var step = new UserPhotoStep { AppState = state, User = WorkflowTestFactory.User() };

        // Assert
        step.ShouldBeCached().Should().BeTrue();
    }

    [Fact]
    public async Task CachingMiddleware_WithNullUserPhotoStep_DoesNotThrow_AndRunsStepWithoutTouchingCache()
    {
        // Arrange
        var cache = new FakeCacheService();
        var state = WorkflowTestFactory.State(new FakeDataProvider(), cache, UserSettings.CacheEverything);
        var step = new UserPhotoStep { AppState = state, User = null! };
        var context = new FakeStepExecutionContext(state);
        var middleware = new WorkflowStepCachingMiddleware();
        var nextCalls = 0;

        // Act
        var act = async () => await middleware.HandleAsync(context, step, async () =>
        {
            nextCalls++;
            return await step.RunAsync(context);
        });

        // Assert
        await act.Should().NotThrowAsync();
        nextCalls.Should().Be(1);
        cache.TryGetCalls.Should().Be(0);
        cache.SaveCalls.Should().Be(0);
    }
}
