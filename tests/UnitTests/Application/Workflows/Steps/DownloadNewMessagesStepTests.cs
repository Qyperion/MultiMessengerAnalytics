using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Workflows;
using MultiMessengerAnalytics.Application.Workflows.Steps;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Constants;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Workflows.Steps;

[Collection(NoRetryDelay.Collection)]
public class DownloadNewMessagesStepTests
{
    [Fact]
    public async Task RunAsync_WhenNewMessagesExist_FetchesDeltaWithMinIdAndCachesIt()
    {
        // Arrange: cached base tiles ids ≤ 100; the live history now reaches 105. min_id makes the provider
        // return only the genuinely new messages, so the step caches them verbatim.
        var delta = new[] { Msg("105"), Msg("104"), Msg("103"), Msg("102"), Msg("101") };
        var provider = new FakeDataProvider
        {
            RequestedMessagesHandler = (_, _) => Task.FromResult<IReadOnlyCollection<DtoMessage>>(delta),
        };
        var cache = new FakeCacheService();
        var dialog = WorkflowTestFactory.Dialog("dialog-delta", messagesCount: 105);
        dialog.LastMessageId = "105";
        var appState = WorkflowTestFactory.State(provider, cache, UserSettings.EnableCaching | UserSettings.CacheMessages);
        appState.Residency.TryClaimMessageChunks(dialog.Id);
        appState.Residency.AppendMessageChunk(dialog.Id, new MessageChunk([Msg("100"), Msg("99"), Msg("98")]));
        var step = new DownloadNewMessagesStep { AppState = appState, Conversation = ConversationDescriptor.FromDialog(dialog) };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        provider.GetRequestedMessagesCalls.Should().Be(1);
        provider.MessageDownloadParameters.Should().ContainSingle()
            .Which.Should().BeEquivalentTo(new { LastMessageId = "105", Offset = 0, MinMessageId = "100" });
        appState.Residency.GetMessageChunks(dialog.Id).Should().HaveCount(2);
        appState.Residency.GetMessageChunks(dialog.Id)![1].Select(message => message.MessageId)
            .Should().BeEquivalentTo(["105", "104", "103", "102", "101"]);
        cache.SavedEntries.Should().ContainSingle(entry =>
            entry.Store == CacheConstants.MessagesStoreName && entry.Id == $"{dialog.Id}:1");
        cache.SavedEntries.Should().ContainSingle(entry =>
            entry.Store == CacheConstants.MessagesMetaStoreName
            && ((CachedMessagesManifest)entry.Entry).ChunkCount == 2
            && ((CachedMessagesManifest)entry.Entry).MessageCount == 8);
    }

    [Fact]
    public async Task RunAsync_WhenNoNewMessages_DoesNotDownloadButPersistsChunkCount()
    {
        // Arrange
        var provider = new FakeDataProvider();
        var cache = new FakeCacheService();
        var dialog = WorkflowTestFactory.Dialog("dialog-nonew", messagesCount: 100);
        dialog.LastMessageId = "100";
        var appState = WorkflowTestFactory.State(provider, cache, UserSettings.EnableCaching | UserSettings.CacheMessages);
        appState.Residency.TryClaimMessageChunks(dialog.Id);
        appState.Residency.AppendMessageChunk(dialog.Id, new MessageChunk([Msg("100"), Msg("99")]));
        var step = new DownloadNewMessagesStep { AppState = appState, Conversation = ConversationDescriptor.FromDialog(dialog) };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        provider.GetRequestedMessagesCalls.Should().Be(0);
        appState.Residency.GetMessageChunks(dialog.Id).Should().HaveCount(1);
        cache.SavedEntries.Should().ContainSingle(entry =>
            entry.Store == CacheConstants.MessagesMetaStoreName
            && ((CachedMessagesManifest)entry.Entry).ChunkCount == 1
            && ((CachedMessagesManifest)entry.Entry).MessageCount == 2);
    }

    [Fact]
    public async Task RunAsync_WhenProviderMissing_NoOpsAndWritesNothing()
    {
        // Arrange
        var cache = new FakeCacheService();
        var dialog = WorkflowTestFactory.Dialog("dialog-offline", messagesCount: 100);
        dialog.LastMessageId = "100";
        var appState = WorkflowTestFactory.State(null!, cache, UserSettings.EnableCaching | UserSettings.CacheMessages);
        appState.Residency.TryClaimMessageChunks(dialog.Id);
        appState.Residency.AppendMessageChunk(dialog.Id, new MessageChunk([Msg("90")]));
        var step = new DownloadNewMessagesStep { AppState = appState, Conversation = ConversationDescriptor.FromDialog(dialog) };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        appState.Residency.GetMessageChunks(dialog.Id).Should().HaveCount(1);
        cache.SavedEntries.Should().BeEmpty();
    }

    [Fact]
    public async Task RunAsync_WhenTheSecondDeltaPageFails_AddsNoPageAndTheRetryFetchesTheWholeDelta()
    {
        // Arrange: ids ≤ 100 are cached and the history now reaches 220, so the delta is a full page and a short one.
        var pages = new[] { Ids(220, 121), Ids(120, 101) };
        var failSecondPage = true;
        var provider = new FakeDataProvider
        {
            RequestedMessagesHandler = (parameters, _) =>
            {
                var page = parameters.Offset / DialogLoadingWorkflow.MessageChunkSize;
                if (page == 1 && failSecondPage)
                    throw new InvalidOperationException("RPC_CALL_FAIL");
                return Task.FromResult<IReadOnlyCollection<DtoMessage>>(page < pages.Length ? pages[page] : []);
            },
        };
        var cache = new FakeCacheService();
        var dialog = WorkflowTestFactory.Dialog("dialog-delta-retry", messagesCount: 220);
        dialog.LastMessageId = "220";
        var appState = WorkflowTestFactory.State(provider, cache, UserSettings.EnableCaching | UserSettings.CacheMessages);
        appState.Residency.TryClaimMessageChunks(dialog.Id);
        appState.Residency.AppendMessageChunk(dialog.Id, new MessageChunk(Ids(100, 1)));
        var conversation = ConversationDescriptor.FromDialog(dialog);

        // Act
        var failedRun = () => new DownloadNewMessagesStep { AppState = appState, Conversation = conversation }
            .RunAsync(new FakeStepExecutionContext(appState));
        await failedRun.Should().ThrowAsync<InvalidOperationException>();

        // Assert — the failed run leaves the conversation and the cache as they were.
        appState.Residency.GetMessageChunks(dialog.Id).Should().HaveCount(1);
        cache.SavedEntries.Should().BeEmpty();

        // Act — WorkflowCore retries the step on the same residency.
        failSecondPage = false;
        await new DownloadNewMessagesStep { AppState = appState, Conversation = conversation }
            .RunAsync(new FakeStepExecutionContext(appState));

        // Assert — the retry starts from the cached top again and fills the whole gap.
        provider.MessageDownloadParameters.Last().Should().BeEquivalentTo(new { LastMessageId = "220", MinMessageId = "100" });
        appState.Residency.GetMessageChunks(dialog.Id)!.SelectMany(chunk => chunk).Select(message => message.MessageId)
            .Should().BeEquivalentTo(Enumerable.Range(1, 220).Select(id => id.ToString(CultureInfo.InvariantCulture)));
        cache.SavedEntries.Should().ContainSingle(entry =>
            entry.Store == CacheConstants.MessagesMetaStoreName
            && ((CachedMessagesManifest)entry.Entry).ChunkCount == 3
            && ((CachedMessagesManifest)entry.Entry).MessageCount == 220);
    }

    [Fact]
    public async Task RunAsync_WhenTheDeltaSpansSeveralPages_AppendsThemInOrderAndStopsAtTheShortOne()
    {
        // Arrange: ids ≤ 50 are cached; the delta 51…300 comes as two full pages and a short one.
        var pages = new[] { Ids(300, 201), Ids(200, 101), Ids(100, 51) };
        var provider = new FakeDataProvider
        {
            RequestedMessagesHandler = (parameters, _) =>
            {
                var page = parameters.Offset / DialogLoadingWorkflow.MessageChunkSize;
                return Task.FromResult<IReadOnlyCollection<DtoMessage>>(page < pages.Length ? pages[page] : []);
            },
        };
        var cache = new FakeCacheService();
        var dialog = WorkflowTestFactory.Dialog("dialog-delta-pages", messagesCount: 300);
        dialog.LastMessageId = "300";
        var appState = WorkflowTestFactory.State(provider, cache, UserSettings.EnableCaching | UserSettings.CacheMessages);
        appState.Residency.TryClaimMessageChunks(dialog.Id);
        appState.Residency.AppendMessageChunk(dialog.Id, new MessageChunk(Ids(50, 1)));
        var step = new DownloadNewMessagesStep { AppState = appState, Conversation = ConversationDescriptor.FromDialog(dialog) };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        provider.GetRequestedMessagesCalls.Should().Be(3);
        appState.Residency.GetMessageChunks(dialog.Id)!.Select(chunk => chunk.First().MessageId)
            .Should().Equal("50", "300", "200", "100");
        cache.SavedEntries.Where(entry => entry.Store == CacheConstants.MessagesStoreName).Select(entry => entry.Id)
            .Should().Equal($"{dialog.Id}:1", $"{dialog.Id}:2", $"{dialog.Id}:3");
        cache.SavedEntries.Should().ContainSingle(entry =>
            entry.Store == CacheConstants.MessagesMetaStoreName
            && ((CachedMessagesManifest)entry.Entry).ChunkCount == 4
            && ((CachedMessagesManifest)entry.Entry).MessageCount == 300);
    }

    private static DtoMessage Msg(string id) => WorkflowTestFactory.Message(id);

    private static DtoMessage[] Ids(int newest, int oldest) =>
        [.. Enumerable.Range(oldest, newest - oldest + 1).Reverse().Select(id => Msg(id.ToString(CultureInfo.InvariantCulture)))];
}
