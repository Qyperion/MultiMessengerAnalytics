using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Workflows.Steps;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Constants;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Workflows.Steps;

[Collection(NoRetryDelay.Collection)]
public class BatchGroupScoutingStepTests
{
    [Fact]
    public async Task RunAsync_WhenProviderIsMissing_CompletesWithoutTouchingChats()
    {
        // Arrange
        var appState = new ScopedAppState { Chats = [WorkflowTestFactory.Chat("chat-1")] };
        var step = new BatchGroupScoutingStep { AppState = appState };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        appState.Chats.Single().MessagesCount.Should().BeNull();
    }

    [Fact]
    public async Task RunAsync_WhenNoChats_DoesNotCallProvider()
    {
        // Arrange
        var provider = new FakeDataProvider();
        var appState = WorkflowTestFactory.State(provider);
        var step = new BatchGroupScoutingStep { AppState = appState };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        provider.GetMessagesCountCalls.Should().Be(0);
        provider.GetChatPhotoCalls.Should().Be(0);
    }

    [Fact]
    public async Task RunAsync_ScoutsCountAndPhotoForEveryGroup_OnAChatPeer()
    {
        // Arrange
        var provider = new FakeDataProvider();
        var appState = WorkflowTestFactory.State(provider);
        appState.Chats = [WorkflowTestFactory.Chat("chat-1"), WorkflowTestFactory.Chat("chat-2"), WorkflowTestFactory.Chat("chat-3")];
        var step = new BatchGroupScoutingStep { AppState = appState };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        provider.GetMessagesCountCalls.Should().Be(3);
        provider.GetChatPhotoCalls.Should().Be(3);
        provider.CountInputPeers.Should().OnlyContain(peer => peer.PeerType == DtoInputPeerType.Chat);
        appState.IsGroupScouting.Should().BeFalse();
    }

    [Fact]
    public async Task RunAsync_WhenCountCacheHit_UsesCacheWithoutCountProviderCall()
    {
        // Arrange
        var provider = new FakeDataProvider();
        var cache = new FakeCacheService();
        var chat = WorkflowTestFactory.Chat("chat-cached-count");
        cache.Seed(chat.Id, CacheConstants.GroupMessagesCountStoreName, 99);
        var appState = WorkflowTestFactory.State(provider, cache, UserSettings.EnableCaching | UserSettings.CacheMessagesCount);
        appState.Chats = [chat];
        var step = new BatchGroupScoutingStep { AppState = appState };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        chat.MessagesCount.Should().Be(99);
        provider.GetMessagesCountCalls.Should().Be(0);
    }

    [Fact]
    public async Task RunAsync_WhenCountCacheMiss_CallsProviderAndSavesUnderGroupStore()
    {
        // Arrange
        var provider = new FakeDataProvider();
        provider.CountHandlers.Enqueue((_, _) => Task.FromResult(321));
        var cache = new FakeCacheService();
        var chat = WorkflowTestFactory.Chat("chat-miss");
        var appState = WorkflowTestFactory.State(provider, cache, UserSettings.EnableCaching | UserSettings.CacheMessagesCount);
        appState.Chats = [chat];
        var step = new BatchGroupScoutingStep { AppState = appState };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        chat.MessagesCount.Should().Be(321);
        cache.SavedEntries.Should().Contain(x => x.Id == chat.Id && x.Store == CacheConstants.GroupMessagesCountStoreName && (int)x.Entry == 321);
    }

    [Fact]
    public async Task RunAsync_WhenPhotoCacheHit_AppliesCachedPhotoWithoutPhotoProviderCall()
    {
        // Arrange
        var provider = new FakeDataProvider();
        var cache = new FakeCacheService();
        var chat = WorkflowTestFactory.Chat("chat-cached-photo");
        cache.Seed(chat.Id, CacheConstants.GroupPhotosStoreName, new DtoUserPhoto { UserId = chat.Id, PhotoSrc = "data:image/png;base64,cachedgroup" });
        var appState = WorkflowTestFactory.State(provider, cache, UserSettings.EnableCaching | UserSettings.CachePhotos);
        appState.Chats = [chat];
        var step = new BatchGroupScoutingStep { AppState = appState };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        chat.Photo!.PhotoSrc.Should().Be("data:image/png;base64,cachedgroup");
        provider.GetChatPhotoCalls.Should().Be(0);
    }

    [Theory]
    [MemberData(nameof(WorkflowTestFactory.EmptyPhotoPayloads), MemberType = typeof(WorkflowTestFactory))]
    public async Task RunAsync_WhenPhotoProviderReturnsNoBytes_LeavesNoPhotoAndSavesEmptyEntry(byte[] photoBytes)
    {
        // Arrange
        var provider = new FakeDataProvider();
        provider.ChatPhotoHandlers.Enqueue((_, _) => Task.FromResult(photoBytes!));
        var cache = new FakeCacheService();
        var chat = WorkflowTestFactory.Chat("chat-no-photo");
        var appState = WorkflowTestFactory.State(provider, cache, UserSettings.EnableCaching | UserSettings.CachePhotos);
        appState.Chats = [chat];
        var step = new BatchGroupScoutingStep { AppState = appState };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        chat.Photo?.PhotoSrc.Should().BeNull();
        var saved = cache.SavedEntries.Should().ContainSingle(x => x.Id == chat.Id && x.Store == CacheConstants.GroupPhotosStoreName).Subject;
        ((DtoUserPhoto)saved.Entry).PhotoSrc.Should().BeNull();
    }

    [Fact]
    public async Task RunAsync_WhenOneGroupFails_StillScoutsTheOthers()
    {
        // Arrange
        var provider = new FakeDataProvider();
        // Both handlers key off the peer id, so the outcome is independent of which parallel worker dequeues first.
        Func<DtoInputPeer, CancellationToken, Task<int>> byPeer = (peer, _) =>
            peer.Id == "chat-fail" ? throw new InvalidOperationException("boom") : Task.FromResult(7);
        provider.CountHandlers.Enqueue(byPeer);
        provider.CountHandlers.Enqueue(byPeer);
        var appState = WorkflowTestFactory.State(provider);
        var failed = WorkflowTestFactory.Chat("chat-fail");
        var ok = WorkflowTestFactory.Chat("chat-ok");
        appState.Chats = [failed, ok];
        var step = new BatchGroupScoutingStep { AppState = appState };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        failed.MessagesCount.Should().BeNull();
        ok.MessagesCount.Should().Be(7);
    }

    [Fact]
    public async Task RunAsync_RecordsScoutedGroupsAsPhotoResolved()
    {
        // Arrange
        var provider = new FakeDataProvider();
        var appState = WorkflowTestFactory.State(provider);
        appState.Chats = [WorkflowTestFactory.Chat("chat-1"), WorkflowTestFactory.Chat("chat-2"), WorkflowTestFactory.Chat("chat-3")];
        var step = new BatchGroupScoutingStep { AppState = appState };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        appState.LoadedGroupPhotoIds.Select(id => id.Id).Should().BeEquivalentTo(["chat-1", "chat-2", "chat-3"]);
        appState.FailedGroupPhotoIds.Should().BeEmpty();
    }

    [Fact]
    public async Task RunAsync_WhenPhotoFailsPermanently_RecordsGroupAsFailedNotLoaded()
    {
        // Arrange
        var provider = new FakeDataProvider();
        provider.ChatPhotoHandlers.Enqueue((_, _) => throw new InvalidOperationException("boom"));
        var appState = WorkflowTestFactory.State(provider);
        var chat = WorkflowTestFactory.Chat("chat-photo-fail");
        appState.Chats = [chat];
        var step = new BatchGroupScoutingStep { AppState = appState };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        appState.LoadedGroupPhotoIds.Should().BeEmpty();
        appState.FailedGroupPhotoIds.Should().Contain(chat.Id);
    }

    [Fact]
    public async Task RunAsync_ClearsPriorPhotoProgressOnEachPass()
    {
        // Arrange
        var provider = new FakeDataProvider();
        var appState = WorkflowTestFactory.State(provider);
        appState.LoadedGroupPhotoIds.Add("stale-loaded");
        appState.FailedGroupPhotoIds.Add("stale-failed");
        appState.Chats = [WorkflowTestFactory.Chat("chat-1")];
        var step = new BatchGroupScoutingStep { AppState = appState };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        appState.LoadedGroupPhotoIds.Select(id => id.Id).Should().BeEquivalentTo(["chat-1"]);
        appState.FailedGroupPhotoIds.Should().BeEmpty();
    }

    [Fact]
    public async Task RunAsync_WhenCancellationIsRequested_PropagatesCancellation()
    {
        // Arrange
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        var provider = new FakeDataProvider();
        var appState = WorkflowTestFactory.State(provider);
        appState.Chats = [WorkflowTestFactory.Chat("chat-cancel")];
        var step = new BatchGroupScoutingStep { AppState = appState };

        // Act
        var act = () => step.RunAsync(new FakeStepExecutionContext(appState, cts.Token));

        // Assert
        await act.Should().ThrowAsync<OperationCanceledException>();
    }
}
