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
public class BatchChannelScoutingStepTests
{
    [Fact]
    public async Task RunAsync_WhenProviderIsMissing_CompletesWithoutTouchingChannels()
    {
        // Arrange
        var appState = new ScopedAppState { Channels = [WorkflowTestFactory.Channel("channel-1")] };
        var step = new BatchChannelScoutingStep { AppState = appState };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        appState.Channels.Single().MessagesCount.Should().BeNull();
    }

    [Fact]
    public async Task RunAsync_WhenNoChannels_DoesNotCallProvider()
    {
        // Arrange
        var provider = new FakeDataProvider();
        var appState = WorkflowTestFactory.State(provider);
        var step = new BatchChannelScoutingStep { AppState = appState };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        provider.GetMessagesCountCalls.Should().Be(0);
        provider.GetChannelPhotoCalls.Should().Be(0);
    }

    [Fact]
    public async Task RunAsync_ScoutsCountAndPhotoForEveryChannel_OnAChannelPeerWithAccessHash()
    {
        // Arrange
        var provider = new FakeDataProvider();
        var appState = WorkflowTestFactory.State(provider);
        appState.Channels =
        [
            WorkflowTestFactory.Channel("channel-1", accessHash: "hash-1"),
            WorkflowTestFactory.Channel("channel-2", accessHash: "hash-2"),
        ];
        var step = new BatchChannelScoutingStep { AppState = appState };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        provider.GetMessagesCountCalls.Should().Be(2);
        provider.GetChannelPhotoCalls.Should().Be(2);
        // The channel peer carries an access hash, unlike the group scout's bare chat peer.
        provider.CountInputPeers.Should().OnlyContain(peer => peer.PeerType == DtoInputPeerType.Channel);
        provider.CountInputPeers.Should().Contain(peer => peer.Id == "channel-1" && peer.AccessHash == "hash-1");
        provider.CountInputPeers.Should().Contain(peer => peer.Id == "channel-2" && peer.AccessHash == "hash-2");
        appState.IsChannelScouting.Should().BeFalse();
    }

    [Fact]
    public async Task RunAsync_WhenCountCacheHit_UsesCacheWithoutCountProviderCall()
    {
        // Arrange
        var provider = new FakeDataProvider();
        var cache = new FakeCacheService();
        var channel = WorkflowTestFactory.Channel("channel-cached-count");
        cache.Seed(channel.Id, CacheConstants.ChannelMessagesCountStoreName, 4242);
        var appState = WorkflowTestFactory.State(provider, cache, UserSettings.EnableCaching | UserSettings.CacheMessagesCount);
        appState.Channels = [channel];
        var step = new BatchChannelScoutingStep { AppState = appState };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        channel.MessagesCount.Should().Be(4242);
        provider.GetMessagesCountCalls.Should().Be(0);
    }

    [Fact]
    public async Task RunAsync_WhenCountCacheMiss_CallsProviderAndSavesUnderChannelStore()
    {
        // Arrange
        var provider = new FakeDataProvider();
        provider.CountHandlers.Enqueue((_, _) => Task.FromResult(555));
        var cache = new FakeCacheService();
        var channel = WorkflowTestFactory.Channel("channel-miss");
        var appState = WorkflowTestFactory.State(provider, cache, UserSettings.EnableCaching | UserSettings.CacheMessagesCount);
        appState.Channels = [channel];
        var step = new BatchChannelScoutingStep { AppState = appState };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        channel.MessagesCount.Should().Be(555);
        cache.SavedEntries.Should().Contain(x => x.Id == channel.Id && x.Store == CacheConstants.ChannelMessagesCountStoreName && (int)x.Entry == 555);
    }

    [Fact]
    public async Task RunAsync_WhenPhotoCacheHit_AppliesCachedPhotoWithoutPhotoProviderCall()
    {
        // Arrange
        var provider = new FakeDataProvider();
        var cache = new FakeCacheService();
        var channel = WorkflowTestFactory.Channel("channel-cached-photo");
        cache.Seed(channel.Id, CacheConstants.ChannelPhotosStoreName, new DtoUserPhoto { UserId = channel.Id, PhotoSrc = "data:image/png;base64,cachedchannel" });
        var appState = WorkflowTestFactory.State(provider, cache, UserSettings.EnableCaching | UserSettings.CachePhotos);
        appState.Channels = [channel];
        var step = new BatchChannelScoutingStep { AppState = appState };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        channel.Photo!.PhotoSrc.Should().Be("data:image/png;base64,cachedchannel");
        provider.GetChannelPhotoCalls.Should().Be(0);
    }

    [Fact]
    public async Task RunAsync_WhenOneChannelFails_StillScoutsTheOthers()
    {
        // Arrange
        var provider = new FakeDataProvider();
        Func<DtoInputPeer, CancellationToken, Task<int>> byPeer = (peer, _) =>
            peer.Id == "channel-fail" ? throw new InvalidOperationException("boom") : Task.FromResult(7);
        provider.CountHandlers.Enqueue(byPeer);
        provider.CountHandlers.Enqueue(byPeer);
        var appState = WorkflowTestFactory.State(provider);
        var failed = WorkflowTestFactory.Channel("channel-fail");
        var ok = WorkflowTestFactory.Channel("channel-ok");
        appState.Channels = [failed, ok];
        var step = new BatchChannelScoutingStep { AppState = appState };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        failed.MessagesCount.Should().BeNull();
        ok.MessagesCount.Should().Be(7);
    }

    [Fact]
    public async Task RunAsync_RecordsScoutedChannelsAsPhotoResolved()
    {
        // Arrange
        var provider = new FakeDataProvider();
        var appState = WorkflowTestFactory.State(provider);
        appState.Channels = [WorkflowTestFactory.Channel("channel-1"), WorkflowTestFactory.Channel("channel-2")];
        var step = new BatchChannelScoutingStep { AppState = appState };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        appState.LoadedChannelPhotoIds.Select(id => id.Id).Should().BeEquivalentTo(["channel-1", "channel-2"]);
        appState.FailedChannelPhotoIds.Should().BeEmpty();
    }

    [Fact]
    public async Task RunAsync_WhenPhotoFailsPermanently_RecordsChannelAsFailedNotLoaded()
    {
        // Arrange
        var provider = new FakeDataProvider();
        provider.ChannelPhotoHandlers.Enqueue((_, _) => throw new InvalidOperationException("boom"));
        var appState = WorkflowTestFactory.State(provider);
        var channel = WorkflowTestFactory.Channel("channel-photo-fail");
        appState.Channels = [channel];
        var step = new BatchChannelScoutingStep { AppState = appState };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        appState.LoadedChannelPhotoIds.Should().BeEmpty();
        appState.FailedChannelPhotoIds.Should().Contain(channel.Id);
    }

    [Fact]
    public async Task RunAsync_ClearsPriorPhotoProgressOnEachPass()
    {
        // Arrange
        var provider = new FakeDataProvider();
        var appState = WorkflowTestFactory.State(provider);
        appState.LoadedChannelPhotoIds.Add("stale-loaded");
        appState.FailedChannelPhotoIds.Add("stale-failed");
        appState.Channels = [WorkflowTestFactory.Channel("channel-1")];
        var step = new BatchChannelScoutingStep { AppState = appState };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        appState.LoadedChannelPhotoIds.Select(id => id.Id).Should().BeEquivalentTo(["channel-1"]);
        appState.FailedChannelPhotoIds.Should().BeEmpty();
    }

    [Fact]
    public async Task RunAsync_WhenCancellationIsRequested_PropagatesCancellation()
    {
        // Arrange
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        var provider = new FakeDataProvider();
        var appState = WorkflowTestFactory.State(provider);
        appState.Channels = [WorkflowTestFactory.Channel("channel-cancel")];
        var step = new BatchChannelScoutingStep { AppState = appState };

        // Act
        var act = () => step.RunAsync(new FakeStepExecutionContext(appState, cts.Token));

        // Assert
        await act.Should().ThrowAsync<OperationCanceledException>();
    }
}
