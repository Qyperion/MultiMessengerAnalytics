using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Workflows.Steps;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Constants;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Workflows;

[Collection(NoRetryDelay.Collection)]
public class LocalHistoryCachingTests
{
    private static FakeDataProvider LocalProvider() => new() { Capabilities = ProviderCapabilities.None };

    [Theory]
    [InlineData(UserSettings.CacheBasicUserInfo)]
    [InlineData(UserSettings.CacheConversationsList)]
    [InlineData(UserSettings.CachePhotos)]
    [InlineData(UserSettings.CacheMessagesCount)]
    [InlineData(UserSettings.CacheMessages)]
    public void Caches_WithoutRemoteHistory_KeepsNothingWhateverTheSettings(UserSettings part)
    {
        // Arrange
        var appState = WorkflowTestFactory.State(LocalProvider(), settings: UserSettings.CacheEverything);

        // Act & Assert
        appState.Caches(part).Should().BeFalse();
    }

    [Fact]
    public void Caches_WithRemoteHistory_FollowsTheSettings()
    {
        // Arrange
        var appState = WorkflowTestFactory.State(new FakeDataProvider(), settings: UserSettings.EnableCaching | UserSettings.CacheMessages);

        // Act & Assert
        appState.Caches(UserSettings.CacheMessages).Should().BeTrue();
        appState.Caches(UserSettings.CachePhotos).Should().BeFalse();
    }

    [Fact]
    public void Caches_BeforeTheProviderIsSet_FollowsTheSettings()
    {
        // Arrange
        var appState = new ScopedAppState { Settings = UserSettings.CacheEverything };

        // Act & Assert
        appState.Caches(UserSettings.CacheMessages).Should().BeTrue();
    }

    [Fact]
    public void CacheFor_APartTheSessionCaches_IsTheSessionCache()
    {
        // Arrange
        var cache = new FakeCacheService();
        var appState = WorkflowTestFactory.State(new FakeDataProvider(), cache, UserSettings.EnableCaching | UserSettings.CacheMessages);

        // Act & Assert
        appState.CacheFor(UserSettings.CacheMessages).Should().BeSameAs(cache);
        appState.CacheFor(UserSettings.CachePhotos).Should().BeNull();
    }

    [Fact]
    public void CacheFor_WithoutRemoteHistory_IsNull()
    {
        // Arrange
        var appState = WorkflowTestFactory.State(LocalProvider(), new FakeCacheService(), UserSettings.CacheEverything);

        // Act & Assert
        appState.CacheFor(UserSettings.CacheMessages).Should().BeNull();
    }

    [Fact]
    public void CacheFor_BeforeTheCacheArrives_IsNull()
    {
        // Arrange
        var appState = new ScopedAppState { Settings = UserSettings.CacheEverything };

        // Act & Assert
        appState.CacheFor(UserSettings.CacheMessages).Should().BeNull();
    }

    [Fact]
    public async Task MessageCountStep_WithoutRemoteHistory_AsksTheProviderAndKeepsNoCount()
    {
        // Arrange
        var provider = LocalProvider();
        provider.LastMessageContainerHandler = (_, _) => Task.FromResult(new DtoMessagesContainer
        {
            Count = 120,
            Messages = [WorkflowTestFactory.Message("120")],
        });
        var cache = new FakeCacheService();
        var dialog = WorkflowTestFactory.Dialog("dialog-local", messagesCount: 100);
        cache.Seed(dialog.Id.Id, CacheConstants.MessagesCountStoreName, 7);
        var appState = WorkflowTestFactory.State(provider, cache, UserSettings.CacheEverything);
        var step = new MessageCountStep { AppState = appState, Conversation = ConversationDescriptor.FromDialog(dialog) };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        dialog.MessagesCount.Should().Be(120);
        cache.TryGetCalls.Should().Be(0);
        cache.SaveCalls.Should().Be(0);
    }

    [Fact]
    public async Task ComputeExpectedChunksStep_WithoutRemoteHistory_IgnoresAManifestLeftInTheCache()
    {
        // Arrange
        var cache = new FakeCacheService();
        var dialog = WorkflowTestFactory.Dialog("dialog-local", messagesCount: 250);
        cache.Seed(dialog.Id.Id, CacheConstants.MessagesMetaStoreName, new CachedMessagesManifest
        {
            SchemaVersion = CachedMessagesManifest.CurrentSchemaVersion,
            ChunkCount = 1,
            MessageCount = 100,
        });
        var appState = WorkflowTestFactory.State(LocalProvider(), cache, UserSettings.CacheEverything);
        var step = new ComputeExpectedChunksStep { AppState = appState, Conversation = ConversationDescriptor.FromDialog(dialog) };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        appState.Residency.GetExpectedChunkCount(dialog.Id).Should().Be(3);
        cache.TryGetCalls.Should().Be(0);
    }

    [Fact]
    public void UserMessagesStep_WithoutRemoteHistory_IsNotCached()
    {
        // Arrange
        var appState = WorkflowTestFactory.State(LocalProvider(), settings: UserSettings.CacheEverything);
        var step = new UserMessagesStep { AppState = appState, Conversation = ConversationDescriptor.FromDialog(WorkflowTestFactory.Dialog()) };

        // Act & Assert
        step.ShouldBeCached().Should().BeFalse();
    }

    [Fact]
    public async Task SaveChunksAsync_WithoutRemoteHistory_WritesNothing()
    {
        // Arrange
        var cache = new FakeCacheService();
        var appState = WorkflowTestFactory.State(LocalProvider(), cache, UserSettings.CacheEverything);
        var conversation = ConversationDescriptor.FromDialog(WorkflowTestFactory.Dialog());
        MessageChunk[] chunks = [new([WorkflowTestFactory.Message("1")])];

        // Act
        await MessageCacheStores.SaveChunksAsync(appState, conversation, chunks, [0], TestContext.Current.CancellationToken);

        // Assert
        cache.SaveCalls.Should().Be(0);
    }
}
