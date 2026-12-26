using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Workflows.Steps;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Exceptions;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Constants;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Workflows.Steps;

[Collection(NoRetryDelay.Collection)]
public class FetchReactionIdentitiesStepTests
{
    private const UserSettings Enabled =
        UserSettings.FetchReactionIdentities | UserSettings.EnableCaching | UserSettings.CacheMessages;

    [Fact]
    public async Task RunAsync_EnabledGroup_FetchesAssignsMarksFetchedAndPersistsChunk()
    {
        // Arrange — a reacted message and a reaction-less message in one chunk.
        var reacted = ReactedMessage("10", new DtoReaction { Emoji = "👍", Count = 2 });
        var plain = WorkflowTestFactory.Message("11");
        var provider = new FakeDataProvider
        {
            MessageReactorsHandler = (_, _, _) => Task.FromResult<IReadOnlyList<DtoMessageReactor>>(
                [new DtoMessageReactor("👍", false, "7"), new DtoMessageReactor("👍", false, "8")]),
        };
        var (appState, conversation, cache) = GroupState(provider, Enabled, [reacted, plain]);
        var step = new FetchReactionIdentitiesStep { AppState = appState, Conversation = conversation };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert — only the reacted message triggers a call; its reactors are attributed and it is marked fetched.
        provider.GetMessageReactorsCalls.Should().Be(1);
        provider.MessageReactorMessageIds.Should().ContainSingle().Which.Should().Be("10");
        reacted.Reactions![0].ReactorUserIds.Should().Equal("7", "8");
        reacted.ReactorsFetched.Should().BeTrue();
        plain.ReactorsFetched.Should().BeFalse();
        cache.SavedEntries.Should().ContainSingle(entry =>
            entry.Store == CacheConstants.GroupMessagesStoreName && entry.Id == $"{conversation.Id}:0");
    }

    [Fact]
    public async Task RunAsync_MoreLiveReactorsThanTheCachedCount_RaisesTheCountToTheReactors()
    {
        // Arrange — cached with one 👍, two people have reacted with it by the time the reactors are fetched.
        var reacted = ReactedMessage("10", new DtoReaction { Emoji = "👍", Count = 1 }, new DtoReaction { Emoji = "🔥", Count = 3 });
        var provider = new FakeDataProvider
        {
            MessageReactorsHandler = (_, _, _) => Task.FromResult<IReadOnlyList<DtoMessageReactor>>(
                [new DtoMessageReactor("👍", false, "7"), new DtoMessageReactor("👍", false, "8"), new DtoMessageReactor("🔥", false, "7")]),
        };
        var (appState, conversation, _) = GroupState(provider, Enabled, [reacted]);
        var step = new FetchReactionIdentitiesStep { AppState = appState, Conversation = conversation };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert — the total never falls below the attributed reactors; a partly attributed reaction keeps its count.
        reacted.Reactions![0].Count.Should().Be(2);
        reacted.Reactions[0].ReactorUserIds.Should().Equal("7", "8");
        reacted.Reactions[1].Count.Should().Be(3);
    }

    [Fact]
    public async Task RunAsync_ProviderWithoutReactorLookup_NoOpsEvenWithTheSettingOn()
    {
        // Arrange
        var reacted = ReactedMessage("10", new DtoReaction { Emoji = "👍", Count = 1 });
        var provider = new FakeDataProvider { Capabilities = ProviderSets.AllCapabilities & ~ProviderCapabilities.ReactorLookup };
        var (appState, conversation, cache) = GroupState(provider, Enabled, [reacted]);
        var step = new FetchReactionIdentitiesStep { AppState = appState, Conversation = conversation };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        provider.GetMessageReactorsCalls.Should().Be(0);
        reacted.ReactorsFetched.Should().BeFalse();
        cache.SaveCalls.Should().Be(0);
    }

    [Fact]
    public async Task RunAsync_DisabledSetting_NoOps()
    {
        // Arrange
        var reacted = ReactedMessage("10", new DtoReaction { Emoji = "👍", Count = 1 });
        var provider = new FakeDataProvider();
        var (appState, conversation, _) = GroupState(provider, UserSettings.EnableCaching | UserSettings.CacheMessages, [reacted]);
        var step = new FetchReactionIdentitiesStep { AppState = appState, Conversation = conversation };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        provider.GetMessageReactorsCalls.Should().Be(0);
        reacted.Reactions![0].ReactorUserIds.Should().BeNullOrEmpty();
        reacted.ReactorsFetched.Should().BeFalse();
    }

    [Fact]
    public async Task RunAsync_PrivateConversation_NoOps()
    {
        // Arrange — the flag is on, but reactor fetching is group-only.
        var reacted = ReactedMessage("10", new DtoReaction { Emoji = "👍", Count = 1 });
        var provider = new FakeDataProvider();
        var dialog = WorkflowTestFactory.Dialog("dialog-1");
        var appState = WorkflowTestFactory.State(provider, new FakeCacheService(), Enabled);
        appState.Residency.TryClaimMessageChunks(dialog.Id);
        appState.Residency.AppendMessageChunk(dialog.Id, new MessageChunk([reacted]));
        var step = new FetchReactionIdentitiesStep { AppState = appState, Conversation = ConversationDescriptor.FromDialog(dialog) };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        provider.GetMessageReactorsCalls.Should().Be(0);
    }

    [Fact]
    public async Task RunAsync_MessageAlreadyFetched_IsSkipped()
    {
        // Arrange — a previously enriched message (e.g. served from cache) must not be re-fetched.
        var already = ReactedMessage("10", new DtoReaction { Emoji = "👍", Count = 1, ReactorUserIds = ["7"] });
        already.ReactorsFetched = true;
        var provider = new FakeDataProvider();
        var (appState, conversation, cache) = GroupState(provider, Enabled, [already]);
        var step = new FetchReactionIdentitiesStep { AppState = appState, Conversation = conversation };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        provider.GetMessageReactorsCalls.Should().Be(0);
        cache.SavedEntries.Should().BeEmpty();
    }

    [Fact]
    public async Task RunAsync_CapReached_StopsFetchingAtTheCeiling()
    {
        // Arrange — one more reacted message than the per-load ceiling.
        var messages = Enumerable.Range(0, FetchReactionIdentitiesStep.MaxReactionListCallsPerLoad + 1)
            .Select(i => ReactedMessage(i.ToString(CultureInfo.InvariantCulture), new DtoReaction { Emoji = "👍", Count = 1 }))
            .ToArray();
        var provider = new FakeDataProvider
        {
            MessageReactorsHandler = (_, _, _) => Task.FromResult<IReadOnlyList<DtoMessageReactor>>([]),
        };
        var (appState, conversation, _) = GroupState(provider, Enabled, messages);
        var step = new FetchReactionIdentitiesStep { AppState = appState, Conversation = conversation };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert — exactly the ceiling of calls and the overflow message left unfetched.
        provider.GetMessageReactorsCalls.Should().Be(FetchReactionIdentitiesStep.MaxReactionListCallsPerLoad);
        messages[^1].ReactorsFetched.Should().BeFalse();
    }

    [Fact]
    public async Task RunAsync_CachingOff_EnrichesInMemoryWithoutPersisting()
    {
        // Arrange
        var reacted = ReactedMessage("10", new DtoReaction { Emoji = "👍", Count = 1 });
        var provider = new FakeDataProvider
        {
            MessageReactorsHandler = (_, _, _) => Task.FromResult<IReadOnlyList<DtoMessageReactor>>(
                [new DtoMessageReactor("👍", false, "7")]),
        };
        var (appState, conversation, cache) = GroupState(provider, UserSettings.FetchReactionIdentities, [reacted]);
        var step = new FetchReactionIdentitiesStep { AppState = appState, Conversation = conversation };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        reacted.Reactions![0].ReactorUserIds.Should().Equal("7");
        reacted.ReactorsFetched.Should().BeTrue();
        cache.SavedEntries.Should().BeEmpty();
    }

    [Fact]
    public async Task RunAsync_ProviderThrowsForOneMessage_SkipsItAndContinues()
    {
        // Arrange — a per-message failure (e.g. a message deleted mid-load) must not abort the whole load.
        var failing = ReactedMessage("10", new DtoReaction { Emoji = "👍", Count = 1 });
        var ok = ReactedMessage("11", new DtoReaction { Emoji = "👍", Count = 1 });
        var provider = new FakeDataProvider
        {
            MessageReactorsHandler = (_, messageId, _) => messageId == "10"
                ? throw new InvalidOperationException("boom")
                : Task.FromResult<IReadOnlyList<DtoMessageReactor>>([new DtoMessageReactor("👍", false, "7")]),
        };
        var (appState, conversation, _) = GroupState(provider, Enabled, [failing, ok]);
        var step = new FetchReactionIdentitiesStep { AppState = appState, Conversation = conversation };

        // Act
        var act = async () => await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert — the failed message is left unattributed and un-marked (retryable), the other still succeeds.
        await act.Should().NotThrowAsync();
        failing.ReactorsFetched.Should().BeFalse();
        failing.Reactions![0].ReactorUserIds.Should().BeNullOrEmpty();
        ok.ReactorsFetched.Should().BeTrue();
        ok.Reactions![0].ReactorUserIds.Should().Equal("7");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RunAsync_AfterAFailureThatLasts_AsksNoMore_AndKeepsWhatItFetched(bool sessionEnded)
    {
        // Arrange
        var messages = Enumerable.Range(10, 4)
            .Select(i => ReactedMessage(i.ToString(CultureInfo.InvariantCulture), new DtoReaction { Emoji = "👍", Count = 1 }))
            .ToArray();
        var provider = new FakeDataProvider
        {
            MessageReactorsHandler = (_, messageId, _) => messageId == "10"
                ? Task.FromResult<IReadOnlyList<DtoMessageReactor>>([new DtoMessageReactor("👍", false, "7")])
                : throw WorkflowTestFactory.LastingFailure(sessionEnded),
        };
        var (appState, conversation, cache) = GroupState(provider, Enabled, messages);
        var step = new FetchReactionIdentitiesStep { AppState = appState, Conversation = conversation };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        provider.MessageReactorMessageIds.Should().Equal("10", "11");
        messages[0].ReactorsFetched.Should().BeTrue();
        messages[1..].Should().OnlyContain(message => !message.ReactorsFetched);
        cache.SavedEntries.Should().ContainSingle(entry =>
            entry.Store == CacheConstants.GroupMessagesStoreName && entry.Id == $"{conversation.Id}:0");
    }

    [Fact]
    public async Task RunAsync_WithoutAConnection_RunsOutOfTriesOnce_AndNotForEachMessageAgain()
    {
        // Arrange
        var messages = Enumerable.Range(10, 3)
            .Select(i => ReactedMessage(i.ToString(CultureInfo.InvariantCulture), new DtoReaction { Emoji = "👍", Count = 1 }))
            .ToArray();
        var provider = new FakeDataProvider { MessageReactorsHandler = (_, _, _) => throw new TransientProviderException(new IOException("no network")) };
        var (appState, conversation, _) = GroupState(provider, Enabled, messages);
        var step = new FetchReactionIdentitiesStep { AppState = appState, Conversation = conversation };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        provider.MessageReactorMessageIds.Should().HaveCount(10).And.OnlyContain(id => id == "10");
    }

    [Fact]
    public async Task RunAsync_GlobalRunStopRequested_StopsBeforeTheNextCallAndKeepsWhatItFetched()
    {
        // Arrange — Stop is pressed while the first reactor call is in flight.
        var messages = Enumerable.Range(10, 3)
            .Select(i => ReactedMessage(i.ToString(CultureInfo.InvariantCulture), new DtoReaction { Emoji = "👍", Count = 1 }))
            .ToArray();
        var progress = new GlobalLoadingProgress([]);
        var provider = new FakeDataProvider
        {
            MessageReactorsHandler = (_, _, _) =>
            {
                progress.RequestCancellation();
                return Task.FromResult<IReadOnlyList<DtoMessageReactor>>([new DtoMessageReactor("👍", false, "7")]);
            },
        };
        var (appState, conversation, cache) = GroupState(provider, Enabled, messages);
        var step = new FetchReactionIdentitiesStep { AppState = appState, Conversation = conversation, GlobalRunProgress = progress };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert — the fetched reactors are kept and persisted; the rest wait for the next run.
        provider.GetMessageReactorsCalls.Should().Be(1);
        messages[0].ReactorsFetched.Should().BeTrue();
        messages[1..].Should().OnlyContain(message => !message.ReactorsFetched);
        cache.SavedEntries.Should().ContainSingle(entry =>
            entry.Store == CacheConstants.GroupMessagesStoreName && entry.Id == $"{conversation.Id}:0");
    }

    private static (ScopedAppState AppState, ConversationDescriptor Conversation, FakeCacheService Cache) GroupState(
        FakeDataProvider provider, UserSettings settings, DtoMessage[] messages)
    {
        var cache = new FakeCacheService();
        var chat = WorkflowTestFactory.Chat("group-1");
        var appState = WorkflowTestFactory.State(provider, cache, settings);
        appState.Residency.TryClaimMessageChunks(chat.Id);
        appState.Residency.AppendMessageChunk(chat.Id, new MessageChunk(messages));
        return (appState, ConversationDescriptor.FromChat(chat), cache);
    }

    private static DtoMessage ReactedMessage(string id, params DtoReaction[] reactions) => new()
    {
        MessageId = id,
        FromId = "user-1",
        Date = WorkflowTestFactory.BaseDate,
        Reactions = [.. reactions],
    };
}
