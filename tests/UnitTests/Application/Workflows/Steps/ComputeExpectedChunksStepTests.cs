using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Workflows;
using MultiMessengerAnalytics.Application.Workflows.Steps;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Constants;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Workflows.Steps;

public class ComputeExpectedChunksStepTests
{
    [Theory]
    [InlineData(null, 0)]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(DialogLoadingWorkflow.MessageChunkSize - 1, 1)]
    [InlineData(DialogLoadingWorkflow.MessageChunkSize, 1)]
    [InlineData(DialogLoadingWorkflow.MessageChunkSize + 1, 2)]
    [InlineData(2 * DialogLoadingWorkflow.MessageChunkSize, 2)]
    public async Task Run_WithMessageCount_StoresCurrentExpectedChunkCount(int? messagesCount, int expectedChunks)
    {
        // Arrange
        var appState = new ScopedAppState();
        var dialog = WorkflowTestFactory.Dialog(messagesCount: messagesCount);
        var step = new ComputeExpectedChunksStep { AppState = appState, Conversation = ConversationDescriptor.FromDialog(dialog) };

        // Act
        var result = await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        result.Should().NotBeNull();
        appState.Residency.GetExpectedChunkCount(dialog.Id).Should().Be(expectedChunks);
    }

    [Fact]
    public async Task Run_WhenDialogAlreadyHasExpectedChunkEntry_UpdatesEntryByDialogId()
    {
        // Arrange
        var appState = new ScopedAppState();
        var dialog = WorkflowTestFactory.Dialog("dialog-42", messagesCount: 1);
        appState.Residency.SetExpectedChunks(dialog.Id, 99, 0);
        var step = new ComputeExpectedChunksStep { AppState = appState, Conversation = ConversationDescriptor.FromDialog(dialog) };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        appState.Residency.GetExpectedChunkCount(dialog.Id).Should().Be(1);
    }

    [Fact]
    public async Task RunAsync_WhenManifestHasOldSchemaVersion_DiscardsChunksAndRedownloadsFully()
    {
        // Arrange: 1050 messages → 11 full chunks; the cached base predates the current chunk schema.
        var cache = new FakeCacheService();
        var dialog = WorkflowTestFactory.Dialog("dialog-old-schema", messagesCount: 1050);
        cache.Seed(dialog.Id, CacheConstants.MessagesMetaStoreName, new CachedMessagesManifest
        {
            SchemaVersion = CachedMessagesManifest.CurrentSchemaVersion - 1,
            ChunkCount = 6,
        });
        cache.Seed($"{dialog.Id}:0", CacheConstants.MessagesStoreName, Array.Empty<object>());
        cache.Seed($"{dialog.Id}:5", CacheConstants.MessagesStoreName, Array.Empty<object>());
        var appState = WorkflowTestFactory.State(new FakeDataProvider(), cache, UserSettings.EnableCaching | UserSettings.CacheMessages);
        var step = new ComputeExpectedChunksStep { AppState = appState, Conversation = ConversationDescriptor.FromDialog(dialog) };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert — the stale cache is discarded: every chunk is expected and every chunk is network work (honest ETA).
        appState.Residency.GetExpectedChunkCount(dialog.Id).Should().Be(11);
        appState.Residency.GetExpectedNetworkChunkCount(dialog.Id).Should().Be(11);

        // The per-chunk caching middleware knows nothing of schema versions and would serve stale chunks as hits.
        var (chunk0Found, _) = await cache.TryGet($"{dialog.Id}:0", CacheConstants.MessagesStoreName, TestContext.Current.CancellationToken);
        var (chunk5Found, _) = await cache.TryGet($"{dialog.Id}:5", CacheConstants.MessagesStoreName, TestContext.Current.CancellationToken);
        chunk0Found.Should().BeFalse();
        chunk5Found.Should().BeFalse();
        var (manifestFound, _) = await cache.TryGet(dialog.Id, CacheConstants.MessagesMetaStoreName, TestContext.Current.CancellationToken);
        manifestFound.Should().BeFalse();
    }

    [Fact]
    public async Task RunAsync_WhenAChannelsCacheIsDiscarded_DropsTheDateOfItsCountersToo()
    {
        // Arrange
        var cache = new FakeCacheService();
        var channel = WorkflowTestFactory.Channel("channel-old-schema");
        cache.Seed(channel.Id, CacheConstants.ChannelMessagesMetaStoreName, new CachedMessagesManifest
        {
            SchemaVersion = CachedMessagesManifest.CurrentSchemaVersion - 1,
            ChunkCount = 1,
        });
        cache.Seed(channel.Id, CacheConstants.ChannelCountersMetaStoreName, new ChannelCountersManifest { RefreshedAtUtc = new DateTime(2026, 5, 10) });
        var appState = WorkflowTestFactory.State(new FakeDataProvider(), cache, UserSettings.EnableCaching | UserSettings.CacheMessages);
        var step = new ComputeExpectedChunksStep { AppState = appState, Conversation = ConversationDescriptor.FromChannel(channel) };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        var (dateFound, _) = await cache.TryGet(channel.Id, CacheConstants.ChannelCountersMetaStoreName, TestContext.Current.CancellationToken);
        dateFound.Should().BeFalse();
    }

    [Theory]
    [InlineData(6)]
    [InlineData(7)]
    public async Task RunAsync_WhenBaseChunksAreCached_ReloadsCachedBaseAndCountsOnlyDeltaAsNetwork(int savedChunks)
    {
        // Arrange: 1050 messages → 11 full chunks, but 6 are already cached as the base; a seventh is an interrupted top-up.
        var cache = new FakeCacheService();
        var dialog = WorkflowTestFactory.Dialog("dialog-meta", messagesCount: 1050);
        SeedBase(cache, dialog.Id, manifestChunks: 6, Enumerable.Range(0, savedChunks));
        var appState = WorkflowTestFactory.State(new FakeDataProvider(), cache, UserSettings.EnableCaching | UserSettings.CacheMessages);
        var step = new ComputeExpectedChunksStep { AppState = appState, Conversation = ConversationDescriptor.FromDialog(dialog) };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        appState.Residency.GetExpectedChunkCount(dialog.Id).Should().Be(6);
        appState.Residency.GetExpectedNetworkChunkCount(dialog.Id).Should().Be(5);
        var (manifestFound, _) = await cache.TryGet(dialog.Id, CacheConstants.MessagesMetaStoreName, TestContext.Current.CancellationToken);
        manifestFound.Should().BeTrue();
    }

    [Fact]
    public async Task RunAsync_WhenAChunkOfTheBaseIsMissing_DiscardsTheBaseAndRedownloadsFully()
    {
        // Arrange: the manifest counts 6 chunks, but the middle one is gone (its store was cleared, or its write failed).
        var cache = new FakeCacheService();
        var dialog = WorkflowTestFactory.Dialog("dialog-gap", messagesCount: 1050);
        SeedBase(cache, dialog.Id, manifestChunks: 6, [0, 1, 2, 4, 5]);
        var appState = WorkflowTestFactory.State(new FakeDataProvider(), cache, UserSettings.EnableCaching | UserSettings.CacheMessages);
        var step = new ComputeExpectedChunksStep { AppState = appState, Conversation = ConversationDescriptor.FromDialog(dialog) };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        appState.Residency.GetExpectedChunkCount(dialog.Id).Should().Be(11);
        appState.Residency.GetExpectedNetworkChunkCount(dialog.Id).Should().Be(11);
        var cancellationToken = TestContext.Current.CancellationToken;
        (await cache.GetIds($"{dialog.Id}:", CacheConstants.MessagesStoreName, cancellationToken)).Should().BeEmpty();
        var (manifestFound, _) = await cache.TryGet(dialog.Id, CacheConstants.MessagesMetaStoreName, cancellationToken);
        manifestFound.Should().BeFalse();
    }

    private static void SeedBase(FakeCacheService cache, string dialogId, int manifestChunks, IEnumerable<int> savedChunks)
    {
        cache.Seed(dialogId, CacheConstants.MessagesMetaStoreName, new CachedMessagesManifest
        {
            SchemaVersion = CachedMessagesManifest.CurrentSchemaVersion,
            ChunkCount = manifestChunks,
        });
        foreach (var chunkIndex in savedChunks)
            cache.Seed(MessageCacheStores.ChunkKey(dialogId, chunkIndex), CacheConstants.MessagesStoreName, Array.Empty<object>());
    }
}
