using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.Application.Workflows;
using MultiMessengerAnalytics.Application.Workflows.Middlewares;
using MultiMessengerAnalytics.Application.Workflows.Steps;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Constants;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Models;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Services;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using System.Globalization;
using System.Security.Claims;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Workflows;

public class GlobalLoadingWorkflowTests
{
    private static readonly string CurrentHash = StatisticsSettingsHash.Compute(StatisticsSettings.Default.ToConfiguration());

    // A state with no signed-in user shows its times in UTC.
    private static readonly string CurrentZone = TimeZoneInfo.Utc.Id;

    [Fact]
    public async Task FirstRun_DownloadsSummarizesAndReleases_WithoutTouchingResidency()
    {
        // Arrange
        var provider = new FakeDataProvider();
        var cache = new FakeCacheService();
        var appState = State(provider, cache);
        appState.Dialogs =
        [
            Dialog("dialog-a", messagesCount: 150, lastMessageId: "150"),
            Dialog("dialog-b", messagesCount: 40, lastMessageId: "40"),
        ];
        WorkflowTestFactory.ServeMessages(provider, appState, new() { ["dialog-a"] = 150, ["dialog-b"] = 40 });

        var store = new GlobalSummaryStore(() => cache);

        // Act
        var progress = await RunAsync(appState, store, [Private("dialog-a"), Private("dialog-b")]);

        // Assert
        var storedA = await store.Get(DialogKind.Private, "dialog-a", TestContext.Current.CancellationToken);
        storedA.Should().NotBeNull();
        storedA.Summary.LastMessageId.Should().Be("150");
        storedA.Summary.SettingsHash.Should().Be(CurrentHash);
        storedA.Summary.All.MessagesCount.Should().Be(150);
        (await store.Get(DialogKind.Private, "dialog-b", TestContext.Current.CancellationToken))!.Summary.All.MessagesCount.Should().Be(40);

        progress.IsRunning.Should().BeFalse();
        progress.WasCancelled.Should().BeFalse();
        progress.DoneChats.Should().Be(2);
        progress.SummarizedCount.Should().Be(2);
        progress.SnapshotOutcomes().Should().OnlyContain(outcome => outcome.Result == GlobalChatResult.Summarized);

        // The one-corpus invariant: global work never lands in the residency collections the per-dialog pages read.
        foreach (var dialogId in new[] { "dialog-a", "dialog-b" })
        {
            appState.Residency.HasMessageChunks(dialogId).Should().BeFalse();
            appState.Residency.HasAssembledMessages(dialogId).Should().BeFalse();
            appState.Residency.HasStatistics(dialogId).Should().BeFalse();
        }

        // 2 chunks for a, 1 for b; the delta step found nothing newer than the freshly downloaded base.
        provider.GetRequestedMessagesCalls.Should().Be(3);
    }

    [Fact]
    public async Task ASummary_KeepsWhatItsChatTells_OnlyForAChatThatListsItsOwn()
    {
        // Arrange
        var provider = new FakeDataProvider { Data = ProviderData.ReplyLinks | ProviderData.Seconds };
        var cache = new FakeCacheService();
        var appState = State(provider, cache);
        appState.Dialogs =
        [
            Dialog("dialog-a", messagesCount: 150, lastMessageId: "150") with { Data = ProviderData.Seconds },
            Dialog("dialog-b", messagesCount: 40, lastMessageId: "40"),
        ];
        WorkflowTestFactory.ServeMessages(provider, appState, new() { ["dialog-a"] = 150, ["dialog-b"] = 40 });
        var store = new GlobalSummaryStore(() => cache);

        // Act
        await RunAsync(appState, store, [Private("dialog-a"), Private("dialog-b")]);

        // Assert
        (await store.Get(DialogKind.Private, "dialog-a", TestContext.Current.CancellationToken))!.Summary.KnownData.Should().Be(SourceData.Seconds);
        (await store.Get(DialogKind.Private, "dialog-b", TestContext.Current.CancellationToken))!.Summary.KnownData
            .Should().BeNull("a chat that lists nothing carries what its provider gives such a chat at the time of the merge");
    }

    [Fact]
    public async Task AGroupThatTookInItsFormerChat_ReplacesTheSummaryOfThatChat_SoItsMessagesCountOnce()
    {
        // Arrange
        var provider = new FakeDataProvider();
        var cache = new FakeCacheService();
        var appState = State(provider, cache);
        appState.Chats = [new DtoChat { Id = "601", Title = "Hikers", AccessHash = "22", FormerId = "42", MessagesCount = 40, LastMessageId = "40" }];
        WorkflowTestFactory.ServeMessages(provider, appState, new() { ["601"] = 40 });
        var store = new GlobalSummaryStore(() => cache);
        foreach (var groupId in new[] { "41", "42" })
        {
            await store.Upsert(
                Summary(groupId, DialogKind.Group, lastMessageId: "10", settingsHash: CurrentHash), DateTime.UtcNow, TestContext.Current.CancellationToken);
        }

        // Act
        await RunAsync(appState, store, [new GlobalChatSelection { Kind = ConversationKind.Group, Id = "601" }]);

        // Assert
        (await store.GetAll(DialogKind.Group, TestContext.Current.CancellationToken))
            .Select(stored => stored.Summary.DialogId).Should().Equal("41", "601");
    }

    [Fact]
    public async Task FreshSummaries_SkipWithoutAnyProviderCalls()
    {
        // Arrange
        var provider = new FakeDataProvider();
        var cache = new FakeCacheService();
        var appState = State(provider, cache);
        appState.Dialogs = [Dialog("dialog-a", messagesCount: 150, lastMessageId: "150")];

        var store = new GlobalSummaryStore(() => cache);
        await store.Upsert(
            Summary("dialog-a", DialogKind.Private, lastMessageId: "150", settingsHash: CurrentHash),
            DateTime.UtcNow, TestContext.Current.CancellationToken);

        // Act
        var progress = await RunAsync(appState, store, [Private("dialog-a")]);

        // Assert
        progress.SkippedCount.Should().Be(1);
        progress.SnapshotOutcomes().Single().Result.Should().Be(GlobalChatResult.Skipped);
        provider.GetLastMessageContainerCalls.Should().Be(0);
        provider.GetRequestedMessagesCalls.Should().Be(0);
    }

    [Fact]
    public async Task AChatWhoseContentChangedUnderTheSameLastMessage_IsReadAgain_AndKeepsTheNewStamp_WhileAnUnchangedOneSkips()
    {
        // Arrange — the provider names each chat's content, as an imported export does.
        var provider = new FakeDataProvider();
        var cache = new FakeCacheService();
        var appState = State(provider, cache);
        var changed = Dialog("dialog-a", messagesCount: 150, lastMessageId: "150") with { ContentStamp = "new" };
        var unchanged = Dialog("dialog-b", messagesCount: 40, lastMessageId: "40") with { ContentStamp = "same" };
        appState.Dialogs = [changed, unchanged];
        WorkflowTestFactory.ServeMessages(provider, appState, new() { ["dialog-a"] = 150, ["dialog-b"] = 40 });

        var store = new GlobalSummaryStore(() => cache);
        await store.Upsert(
            Summary("dialog-a", DialogKind.Private, lastMessageId: "150", settingsHash: CurrentHash) with { ContentStamp = "old" },
            DateTime.UtcNow, TestContext.Current.CancellationToken);
        await store.Upsert(
            Summary("dialog-b", DialogKind.Private, lastMessageId: "40", settingsHash: CurrentHash) with { ContentStamp = "same" },
            DateTime.UtcNow, TestContext.Current.CancellationToken);

        // Act
        var progress = await RunAsync(appState, store, [Private("dialog-a"), Private("dialog-b")]);

        // Assert
        progress.SnapshotOutcomes().Select(outcome => outcome.Result).Should().Equal(GlobalChatResult.Summarized, GlobalChatResult.Skipped);
        var stored = await store.Get(DialogKind.Private, "dialog-a", TestContext.Current.CancellationToken);
        stored!.Summary.ContentStamp.Should().Be("new");
        stored.Summary.All.MessagesCount.Should().Be(150);
    }

    [Fact]
    public async Task AnExportCountingNoAuthorAsTheUsers_StartsNoRun()
    {
        // Arrange
        var appState = State(new FakeDataProvider(), new FakeCacheService());
        appState.User = new DtoUser { Id = string.Empty, FirstName = "Team" };
        appState.Dialogs = [Dialog("dialog-a", messagesCount: 150, lastMessageId: "150")];
        using var host = WorkflowTestHost.Start(workflows => workflows.RegisterWorkflow<GlobalLoadingWorkflow, GlobalLoadingRun>());
        var orchestrator = new WorkflowOrchestrator(host.Host, new GlobalSummaryStore(() => new FakeCacheService()));

        // Act
        var started = await orchestrator.StartGlobalLoadingAsync(appState, [Private("dialog-a")]);

        // Assert
        started.Should().BeFalse();
        appState.OwnerUserId.Should().BeNull();
        appState.GlobalLoading.Should().BeNull();
    }

    [Fact]
    public async Task SettingsStaleSummaries_RecomputeFromCache_WithoutNetwork()
    {
        // Arrange
        var provider = new FakeDataProvider();
        var cache = new FakeCacheService();
        var appState = State(provider, cache);
        appState.Dialogs = [Dialog("dialog-a", messagesCount: 150, lastMessageId: "150")];
        SeedChunks(cache, "dialog-a", totalCount: 150);

        var store = new GlobalSummaryStore(() => cache);
        await store.Upsert(
            Summary("dialog-a", DialogKind.Private, lastMessageId: "150", settingsHash: "0000000000000000"),
            DateTime.UtcNow, TestContext.Current.CancellationToken);

        // Act
        var progress = await RunAsync(appState, store, [Private("dialog-a")]);

        // Assert
        progress.SummarizedCount.Should().Be(1);
        var stored = await store.Get(DialogKind.Private, "dialog-a", TestContext.Current.CancellationToken);
        stored!.Summary.SettingsHash.Should().Be(CurrentHash);
        stored.Summary.All.MessagesCount.Should().Be(150);
        provider.GetLastMessageContainerCalls.Should().Be(0);
        provider.GetRequestedMessagesCalls.Should().Be(0);
    }

    [Fact]
    public async Task ARecomputeOfAChatWithNeitherACountNorACache_AsksTheCountOnce_AndDownloadsIt()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        var provider = new FakeDataProvider();
        var cache = new FakeCacheService();
        var appState = State(provider, cache);
        appState.Dialogs = [Dialog("dialog-a", messagesCount: null, lastMessageId: "150")];
        WorkflowTestFactory.ServeMessages(provider, appState, new() { ["dialog-a"] = 150 });

        var store = new GlobalSummaryStore(() => cache);
        await store.Upsert(
            Summary("dialog-a", DialogKind.Private, lastMessageId: "150", settingsHash: "0000000000000000"),
            DateTime.UtcNow, cancellationToken);

        // Act
        var progress = await RunAsync(appState, store, [Private("dialog-a")], recomputeOnly: true);

        // Assert
        progress.SummarizedCount.Should().Be(1);
        (await store.Get(DialogKind.Private, "dialog-a", cancellationToken))!.Summary.All.MessagesCount.Should().Be(150);
        (await store.GetEmptyMark(DialogKind.Private, "dialog-a", cancellationToken)).Should().BeNull();
        provider.GetLastMessageContainerCalls.Should().Be(1);
    }

    [Fact]
    public async Task ARecomputeOfAChatWhoseCountCannotBeAsked_FailsTheChat_AndKeepsItsSummary()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        var provider = new FakeDataProvider
        {
            LastMessageContainerHandler = (_, _) => throw new InvalidOperationException("no such peer"),
        };
        var cache = new FakeCacheService();
        var appState = State(provider, cache);
        appState.Dialogs = [Dialog("dialog-a", messagesCount: null, lastMessageId: "150")];

        var store = new GlobalSummaryStore(() => cache);
        await store.Upsert(
            Summary("dialog-a", DialogKind.Private, lastMessageId: "150", settingsHash: "0000000000000000"),
            DateTime.UtcNow, cancellationToken);

        // Act
        var progress = await RunAsync(appState, store, [Private("dialog-a")], recomputeOnly: true);

        // Assert
        progress.SnapshotOutcomes().Should().ContainSingle().Which.Result.Should().Be(GlobalChatResult.Failed);
        (await store.Get(DialogKind.Private, "dialog-a", cancellationToken)).Should().NotBeNull();
    }

    [Fact]
    public async Task ARecomputeOfACachedChatWithoutACount_ReadsTheCacheAlone()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        var provider = new FakeDataProvider();
        var cache = new FakeCacheService();
        var appState = State(provider, cache);
        appState.Dialogs = [Dialog("dialog-a", messagesCount: null, lastMessageId: "150")];
        SeedChunks(cache, "dialog-a", totalCount: 150);

        var store = new GlobalSummaryStore(() => cache);
        await store.Upsert(
            Summary("dialog-a", DialogKind.Private, lastMessageId: "150", settingsHash: "0000000000000000"),
            DateTime.UtcNow, cancellationToken);

        // Act
        await RunAsync(appState, store, [Private("dialog-a")], recomputeOnly: true);

        // Assert
        (await store.Get(DialogKind.Private, "dialog-a", cancellationToken))!.Summary.All.MessagesCount.Should().Be(150);
        provider.GetLastMessageContainerCalls.Should().Be(0);
        provider.GetRequestedMessagesCalls.Should().Be(0);
    }

    [Fact]
    public async Task ARecomputeOverACacheOfAnotherSchema_DownloadsTheChatOnce_AndLeavesItReadableToTheNextRun()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        var provider = new FakeDataProvider();
        var cache = new FakeCacheService();
        var appState = State(provider, cache);
        appState.Dialogs = [Dialog("dialog-a", messagesCount: 150, lastMessageId: "150")];
        SeedChunksOfAnotherSchema(cache, "dialog-a", totalCount: 150);
        WorkflowTestFactory.ServeMessages(provider, appState, new() { ["dialog-a"] = 150 });

        var store = new GlobalSummaryStore(() => cache);
        await store.Upsert(
            Summary("dialog-a", DialogKind.Private, lastMessageId: "150", settingsHash: "0000000000000000"),
            DateTime.UtcNow, cancellationToken);

        // Act
        var progress = await RunAsync(appState, store, [Private("dialog-a")]);

        // Assert
        progress.SummarizedCount.Should().Be(1);
        provider.GetRequestedMessagesCalls.Should().Be(2);
        var (found, entry) = await cache.TryGet("dialog-a", CacheConstants.MessagesMetaStoreName, cancellationToken);
        found.Should().BeTrue();
        entry.Should().BeEquivalentTo(new CachedMessagesManifest
        {
            SchemaVersion = CachedMessagesManifest.CurrentSchemaVersion,
            ChunkCount = 2,
            MessageCount = 150,
        });

        // Act — settings change again
        await store.Upsert(
            Summary("dialog-a", DialogKind.Private, lastMessageId: "150", settingsHash: "1111111111111111"),
            DateTime.UtcNow, cancellationToken);
        var secondRun = await RunAsync(appState, store, [Private("dialog-a")]);

        // Assert
        secondRun.SummarizedCount.Should().Be(1);
        provider.GetRequestedMessagesCalls.Should().Be(2, "the second recompute reads the chunks the first one saved");
        (await store.Get(DialogKind.Private, "dialog-a", cancellationToken))!.Summary.All.MessagesCount.Should().Be(150);
    }

    [Fact]
    public async Task ARecomputeStoppedMidDownload_LeavesNoManifestOfTheCurrentSchema()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        var provider = new FakeDataProvider();
        var cache = new FakeCacheService();
        var appState = State(provider, cache);
        appState.Dialogs = [Dialog("dialog-a", messagesCount: 150, lastMessageId: "150")];
        SeedChunksOfAnotherSchema(cache, "dialog-a", totalCount: 150);
        WorkflowTestFactory.ServeMessages(provider, appState, new() { ["dialog-a"] = 150 });

        var innerHandler = provider.RequestedMessagesHandler;
        provider.RequestedMessagesHandler = (parameters, token) =>
        {
            appState.GlobalLoading!.RequestCancellation();
            return innerHandler!(parameters, token);
        };

        var store = new GlobalSummaryStore(() => cache);
        await store.Upsert(
            Summary("dialog-a", DialogKind.Private, lastMessageId: "150", settingsHash: "0000000000000000"),
            DateTime.UtcNow, cancellationToken);

        // Act
        var progress = await RunAsync(appState, store, [Private("dialog-a")]);

        // Assert
        progress.WasCancelled.Should().BeTrue();
        var (manifestFound, _) = await cache.TryGet("dialog-a", CacheConstants.MessagesMetaStoreName, cancellationToken);
        manifestFound.Should().BeFalse("a part of the chat is no corpus to vouch for");
    }

    [Fact]
    public async Task NewMessages_ReloadBaseFromCache_AndDownloadOnlyTheDelta()
    {
        // Arrange
        var provider = new FakeDataProvider();
        var cache = new FakeCacheService();
        var appState = State(provider, cache);
        appState.Dialogs = [Dialog("dialog-a", messagesCount: 200, lastMessageId: "200")];
        SeedChunks(cache, "dialog-a", totalCount: 150);
        WorkflowTestFactory.ServeMessages(provider, appState, new() { ["dialog-a"] = 200 });

        var store = new GlobalSummaryStore(() => cache);
        await store.Upsert(
            Summary("dialog-a", DialogKind.Private, lastMessageId: "150", settingsHash: CurrentHash),
            DateTime.UtcNow, TestContext.Current.CancellationToken);

        // Act
        var progress = await RunAsync(appState, store, [Private("dialog-a")]);

        // Assert
        progress.SummarizedCount.Should().Be(1);
        var stored = await store.Get(DialogKind.Private, "dialog-a", TestContext.Current.CancellationToken);
        stored!.Summary.LastMessageId.Should().Be("200");
        stored.Summary.All.MessagesCount.Should().Be(200);

        // The cached base is reloaded via the caching middleware; the single provider call is the min_id delta.
        provider.GetRequestedMessagesCalls.Should().Be(1);
        provider.MessageDownloadParameters.Single().MinMessageId.Should().Be("150");
    }

    [Fact]
    public async Task FailingChat_IsRecorded_AndTheRunContinues()
    {
        // Arrange
        var provider = new FakeDataProvider();
        var cache = new FakeCacheService();
        var appState = State(provider, cache);
        appState.Dialogs =
        [
            Dialog("dialog-a", messagesCount: 150, lastMessageId: "150"),
            Dialog("dialog-b", messagesCount: 40, lastMessageId: "40"),
        ];
        WorkflowTestFactory.ServeMessages(provider, appState, new() { ["dialog-a"] = 150, ["dialog-b"] = 40 });

        var innerHandler = provider.RequestedMessagesHandler;
        provider.RequestedMessagesHandler = (parameters, token) =>
            parameters.InputPeer.Id == "dialog-a-user"
                ? throw new InvalidOperationException("boom")
                : innerHandler!(parameters, token);

        var store = new GlobalSummaryStore(() => cache);

        // Act
        var progress = await RunAsync(appState, store, [Private("dialog-a"), Private("dialog-b")]);

        // Assert
        progress.DoneChats.Should().Be(2);
        progress.FailedCount.Should().Be(1);
        progress.SummarizedCount.Should().Be(1);

        var failedOutcome = progress.SnapshotOutcomes().Single(outcome => outcome.Id.Id == "dialog-a");
        failedOutcome.Result.Should().Be(GlobalChatResult.Failed);
        failedOutcome.Reason.Should().Contain("boom");

        (await store.Get(DialogKind.Private, "dialog-a", TestContext.Current.CancellationToken)).Should().BeNull();
        (await store.Get(DialogKind.Private, "dialog-b", TestContext.Current.CancellationToken)).Should().NotBeNull();
        appState.Residency.HasMessageChunks("dialog-a").Should().BeFalse();
    }

    [Fact]
    public async Task FailingChat_KeepsItsReason_WhenTheHostReportsTheStepErrorLate()
    {
        // Arrange
        var provider = new FakeDataProvider();
        var cache = new FakeCacheService();
        var appState = State(provider, cache);
        appState.Dialogs = [Dialog("dialog-a", messagesCount: 40, lastMessageId: "40")];
        WorkflowTestFactory.ServeMessages(provider, appState, new() { ["dialog-a"] = 40 });
        provider.RequestedMessagesHandler = (_, _) => throw new InvalidOperationException("boom");

        // WorkflowCore marks the child Terminated before it raises OnStepError; a slow subscriber holds that window open
        // across several of RunChatWorkflowStep's 100 ms polls.
        var stepErrorReportDelay = TimeSpan.FromMilliseconds(500);

        // Act
        var progress = await RunAsync(appState, new GlobalSummaryStore(() => cache), [Private("dialog-a")], stepErrorReportDelay: stepErrorReportDelay);

        // Assert
        var outcome = progress.SnapshotOutcomes().Single();
        outcome.Result.Should().Be(GlobalChatResult.Failed);
        outcome.Reason.Should().Contain("boom");
    }

    [Fact]
    public async Task Cancellation_MidRun_FinishesCleanly_AndPersistedStateStaysConsistent()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        var provider = new FakeDataProvider();
        var cache = new FakeCacheService();
        var appState = State(provider, cache);
        appState.Dialogs =
        [
            Dialog("dialog-a", messagesCount: 40, lastMessageId: "40"),
            Dialog("dialog-b", messagesCount: 150, lastMessageId: "150"),
            Dialog("dialog-c", messagesCount: 40, lastMessageId: "40"),
        ];
        WorkflowTestFactory.ServeMessages(provider, appState, new() { ["dialog-a"] = 40, ["dialog-b"] = 150, ["dialog-c"] = 40 });

        var innerHandler = provider.RequestedMessagesHandler;
        provider.RequestedMessagesHandler = (parameters, token) =>
        {
            // The user hits Stop while the second chat's first chunk is in flight.
            if (parameters.InputPeer.Id == "dialog-b-user")
                appState.GlobalLoading!.RequestCancellation();
            return innerHandler!(parameters, token);
        };

        var store = new GlobalSummaryStore(() => cache);

        // Act
        var progress = await RunAsync(appState, store, [Private("dialog-a"), Private("dialog-b"), Private("dialog-c")]);

        // Assert
        progress.WasCancelled.Should().BeTrue();
        progress.IsRunning.Should().BeFalse();
        progress.DoneChats.Should().Be(1, "the interrupted chat records no outcome and the third never starts");

        (await store.Get(DialogKind.Private, "dialog-a", cancellationToken)).Should().NotBeNull();
        (await store.Get(DialogKind.Private, "dialog-b", cancellationToken)).Should().BeNull("no partial-corpus summary may be persisted");
        (await store.Get(DialogKind.Private, "dialog-c", cancellationToken)).Should().BeNull();
        provider.CountInputPeers.Should().NotContain(peer => peer.Id == "dialog-c-user");
        appState.Residency.HasMessageChunks("dialog-b").Should().BeFalse();
    }

    [Fact]
    public async Task EmptyGroup_IsReported_AndTheRunContinues()
    {
        // Arrange
        var provider = new FakeDataProvider();
        var cache = new FakeCacheService();
        var appState = State(provider, cache);
        appState.Dialogs = [Dialog("dialog-a", messagesCount: 40, lastMessageId: "40")];
        appState.Chats = [WorkflowTestFactory.Chat("chat-1", messagesCount: 0)];
        WorkflowTestFactory.ServeMessages(provider, appState, new() { ["dialog-a"] = 40, ["chat-1"] = 0 });

        var store = new GlobalSummaryStore(() => cache);

        // Act
        var progress = await RunAsync(
            appState, store,
            [new GlobalChatSelection { Kind = ConversationKind.Group, Id = "chat-1" }, Private("dialog-a")]);

        // Assert
        progress.DoneChats.Should().Be(2);
        progress.EmptyCount.Should().Be(1);
        progress.SummarizedCount.Should().Be(1);
        (await store.Get(DialogKind.Group, "chat-1", TestContext.Current.CancellationToken)).Should().BeNull("an empty chat has nothing to summarize");
        (await store.Get(DialogKind.Private, "dialog-a", TestContext.Current.CancellationToken)).Should().NotBeNull();

        appState.Residency.GetChatRoster("chat-1").Should().BeNull();
    }

    [Fact]
    public async Task AChatOfServiceLinesAlone_IsReportedEmpty_WithoutASummary_WhileOneMessageByAPersonAmongThemIsSummarized()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        var provider = new FakeDataProvider();
        var cache = new FakeCacheService();
        var appState = State(provider, cache);
        appState.Dialogs =
        [
            Dialog("pins-only", messagesCount: 3, lastMessageId: "3"),
            Dialog("one-message", messagesCount: 3, lastMessageId: "3"),
        ];
        WorkflowTestFactory.ServeMessages(provider, appState, new() { ["pins-only"] = 3, ["one-message"] = 3 });
        var servePeople = provider.RequestedMessagesHandler!;
        provider.RequestedMessagesHandler = async (parameters, token) =>
        {
            var page = await servePeople(parameters, token);
            var keptAuthorId = parameters.InputPeer.Id == "one-message-user" ? "2" : null;
            return [.. page.Select(message => message.MessageId == keptAuthorId ? message : ServiceLine(message))];
        };

        var store = new GlobalSummaryStore(() => cache);

        // Act
        var progress = await RunAsync(appState, store, [Private("pins-only"), Private("one-message")]);

        // Assert
        progress.DoneChats.Should().Be(2);
        progress.SnapshotOutcomes().Single(outcome => outcome.Id.Id == "pins-only").Result.Should().Be(GlobalChatResult.Empty);
        progress.EmptyCount.Should().Be(1);
        progress.SummarizedCount.Should().Be(1);
        (await store.Get(DialogKind.Private, "pins-only", cancellationToken)).Should().BeNull("no one wrote in it, so there is nothing to summarize");
        (await store.Get(DialogKind.Private, "one-message", cancellationToken))!.Summary.All.MessagesCount.Should().Be(1);
    }

    [Fact]
    public async Task AChatARunFoundEmpty_IsEmptyToTheNextRunWithoutARequest_UntilTheListShowsANewerMessage_WhoseSummaryDropsTheMark()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        var provider = new FakeDataProvider();
        var cache = new FakeCacheService();
        var appState = State(provider, cache);
        var dialog = Dialog("pins-only", messagesCount: 3, lastMessageId: "3");
        appState.Dialogs = [dialog];
        var counts = new Dictionary<string, int> { ["pins-only"] = 3 };
        WorkflowTestFactory.ServeMessages(provider, appState, counts);
        var serve = provider.RequestedMessagesHandler!;
        provider.RequestedMessagesHandler = async (parameters, token) =>
            [.. (await serve(parameters, token)).Select(message => message.MessageId == "4" ? message : ServiceLine(message))];

        var store = new GlobalSummaryStore(() => cache);
        await RunAsync(appState, store, [Private("pins-only")]);
        var mark = await store.GetEmptyMark(DialogKind.Private, "pins-only", cancellationToken);
        int RequestsSoFar() => provider.GetRequestedMessagesCalls + provider.GetLastMessageContainerCalls + provider.GetMessagesCountCalls;
        var requestsBefore = RequestsSoFar();

        // Act
        var again = await RunAsync(appState, store, [Private("pins-only")]);
        var requestsOfTheSecondRun = RequestsSoFar() - requestsBefore;

        counts["pins-only"] = 4;
        dialog.MessagesCount = 4;
        dialog.LastMessageId = "4";
        var afterAMessage = await RunAsync(appState, store, [Private("pins-only")]);

        // Assert
        mark!.LastMessageId.Should().Be("3");
        mark.ZonesKey.Should().Be(CurrentZone);
        again.SnapshotOutcomes().Single().Result.Should().Be(GlobalChatResult.Empty);
        requestsOfTheSecondRun.Should().Be(0, "the list shows nothing newer than what the first run read");
        afterAMessage.SnapshotOutcomes().Single().Result.Should().Be(GlobalChatResult.Summarized);
        (await store.GetEmptyMark(DialogKind.Private, "pins-only", cancellationToken)).Should().BeNull("a person wrote in the chat since");
    }

    [Fact]
    public async Task ASummaryTheStoreRefuses_FailsTheChat_AndKeepsItsEmptyMark()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        var provider = new FakeDataProvider();
        var cache = new FakeCacheService();
        var appState = State(provider, cache);
        var dialog = Dialog("pins-only", messagesCount: 3, lastMessageId: "3");
        appState.Dialogs = [dialog];
        var counts = new Dictionary<string, int> { ["pins-only"] = 3 };
        WorkflowTestFactory.ServeMessages(provider, appState, counts);
        var serve = provider.RequestedMessagesHandler!;
        provider.RequestedMessagesHandler = async (parameters, token) =>
            [.. (await serve(parameters, token)).Select(message => message.MessageId == "4" ? message : ServiceLine(message))];

        var store = new GlobalSummaryStore(() => cache);
        await RunAsync(appState, store, [Private("pins-only")]);
        counts["pins-only"] = 4;
        dialog.MessagesCount = 4;
        dialog.LastMessageId = "4";

        // Act
        var progress = await RunAsync(appState, new RefusingSummaryStore(store), [Private("pins-only")]);

        // Assert
        var outcome = progress.SnapshotOutcomes().Single();
        outcome.Result.Should().Be(GlobalChatResult.Failed);
        outcome.Reason.Should().Be(GlobalChatOutcomeReasons.NotSaved);
        (await store.Get(DialogKind.Private, "pins-only", cancellationToken)).Should().BeNull();
        (await store.GetEmptyMark(DialogKind.Private, "pins-only", cancellationToken)).Should().NotBeNull("no summary took its place");
    }

    [Fact]
    public async Task AnEmptyMarkTheStoreRefuses_FailsTheChat()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        var provider = new FakeDataProvider();
        var cache = new FakeCacheService();
        var appState = State(provider, cache);
        appState.Dialogs = [Dialog("pins-only", messagesCount: 3, lastMessageId: "3")];
        WorkflowTestFactory.ServeMessages(provider, appState, new() { ["pins-only"] = 3 });
        var serve = provider.RequestedMessagesHandler!;
        provider.RequestedMessagesHandler = async (parameters, token) => [.. (await serve(parameters, token)).Select(ServiceLine)];
        var store = new GlobalSummaryStore(() => cache);

        // Act
        var progress = await RunAsync(appState, new RefusingSummaryStore(store), [Private("pins-only")]);

        // Assert
        var outcome = progress.SnapshotOutcomes().Single();
        outcome.Result.Should().Be(GlobalChatResult.Failed);
        outcome.Reason.Should().Be(GlobalChatOutcomeReasons.NotSaved);
        progress.EmptyCount.Should().Be(0);
        (await store.GetEmptyMark(DialogKind.Private, "pins-only", cancellationToken)).Should().BeNull();
    }

    [Fact]
    public async Task AChatWhoseStoredSummaryOutlivedItsMessagesByPeople_LosesTheSummary_WhenItsRecomputeFindsServiceLinesAlone()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        var provider = new FakeDataProvider();
        var cache = new FakeCacheService();
        var appState = State(provider, cache);
        appState.Dialogs = [Dialog("joined-only", messagesCount: 2, lastMessageId: "2")];
        SeedChunkList(cache, "joined-only",
        [
            [.. Enumerable.Range(1, 2).Select(id => ServiceLine(WorkflowTestFactory.NumberedMessage("joined-only-user", id)))],
        ]);

        var store = new GlobalSummaryStore(() => cache);
        await store.Upsert(
            Summary("joined-only", DialogKind.Private, lastMessageId: "2", settingsHash: "0000000000000000"),
            DateTime.UtcNow, cancellationToken);

        // Act
        var progress = await RunAsync(appState, store, [Private("joined-only")], recomputeOnly: true);

        // Assert
        progress.SnapshotOutcomes().Single().Result.Should().Be(GlobalChatResult.Empty);
        (await store.Get(DialogKind.Private, "joined-only", cancellationToken)).Should().BeNull("the merge reads every stored summary");
        (await store.GetEmptyMark(DialogKind.Private, "joined-only", cancellationToken))!.LastMessageId
            .Should().Be("2", "a recompute read what the earlier summary covered");
        provider.GetRequestedMessagesCalls.Should().Be(0);
    }

    [Fact]
    public async Task RecomputeOnly_RecomputesStaleSettings_SkipsSummaryless_AndIgnoresNewMessages()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        var provider = new FakeDataProvider();
        var cache = new FakeCacheService();
        var appState = State(provider, cache);
        appState.Dialogs =
        [
            Dialog("dialog-a", messagesCount: 200, lastMessageId: "200"),
            Dialog("dialog-b", messagesCount: 40, lastMessageId: "40"),
        ];
        SeedChunks(cache, "dialog-a", totalCount: 150);

        var store = new GlobalSummaryStore(() => cache);
        await store.Upsert(
            Summary("dialog-a", DialogKind.Private, lastMessageId: "150", settingsHash: "0000000000000000"),
            DateTime.UtcNow, cancellationToken);

        // Act
        var progress = await RunAsync(appState, store, [Private("dialog-a"), Private("dialog-b")], recomputeOnly: true);

        // Assert
        progress.SummarizedCount.Should().Be(1);
        progress.SkippedCount.Should().Be(1);

        // The new-message staleness survives on purpose: a regular run still sees the chat as needs-download.
        var stored = await store.Get(DialogKind.Private, "dialog-a", cancellationToken);
        stored!.Summary.SettingsHash.Should().Be(CurrentHash);
        stored!.Summary.LastMessageId.Should().Be("150");
        (await store.Get(DialogKind.Private, "dialog-b", cancellationToken)).Should().BeNull();

        provider.GetLastMessageContainerCalls.Should().Be(0);
        provider.GetRequestedMessagesCalls.Should().Be(0);
        progress.CompletedDownloadWeight.Should().Be(0, "a recompute re-reads the cached base and fetches nothing");
    }

    [Fact]
    public async Task ARecomputeOverNewerCachedMessages_DatesTheChatByThem_ButKeepsTheCoveredStamp()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        var provider = new FakeDataProvider();
        var cache = new FakeCacheService();
        var appState = State(provider, cache);
        var listed = Dialog("dialog-a", messagesCount: 200, lastMessageId: "200");
        listed.LastMessageDate = WorkflowTestFactory.BaseDate.AddMinutes(200);
        appState.Dialogs = [listed];
        // The chat's page cached the newer messages after the run that summarized the first 150.
        SeedChunks(cache, "dialog-a", totalCount: 200);

        var store = new GlobalSummaryStore(() => cache);
        await store.Upsert(
            Summary("dialog-a", DialogKind.Private, lastMessageId: "150", settingsHash: "0000000000000000"),
            DateTime.UtcNow, cancellationToken);

        // Act
        await RunAsync(appState, store, [Private("dialog-a")], recomputeOnly: true);

        // Assert
        var summary = (await store.Get(DialogKind.Private, "dialog-a", cancellationToken))!.Summary;
        summary.LastMessageDate.Should().Be(WorkflowTestFactory.BaseDate.AddMinutes(200));
        summary.CoveredLastMessageDate.Should().Be(WorkflowTestFactory.BaseDate.AddMinutes(150));
        ChatSummaryStaleness.Classify(summary, new SummaryBasis(CurrentHash, CurrentZone), "200", listed.LastMessageDate, null)
            .Should().Be(SummaryStaleness.NeedsDownload, "the newer messages were never downloaded by a run");

        var merged = Summaries.Result(summary);
        merged.Coverage!.Value.End.Should().Be(StatisticsSettings.Default.ToConfiguration().DayBoundary.DayOf(merged.CorpusEnd!.Value));
    }

    [Fact]
    public async Task ARecomputeInAnotherZone_DatesTheCoveredMessageInIt_SoTheChatIsFreshAgain()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        var cache = new FakeCacheService();
        var appState = State(new FakeDataProvider(), cache);
        var tokyo = TimeZoneInfo.FindSystemTimeZoneById("Asia/Tokyo");
        appState.UserPrincipal = TestCircuit.SignedIn(new Claim(CustomClaimTypes.Timezone, TimeZoneClaim.ValueOf(tokyo))).UserPrincipal;
        var listed = Dialog("dialog-a", messagesCount: 150, lastMessageId: "150");
        listed.LastMessageDate = WorkflowTestFactory.BaseDate.AddMinutes(150);
        appState.Dialogs = [listed];
        SeedChunks(cache, "dialog-a", totalCount: 150);

        var store = new GlobalSummaryStore(() => cache);
        await store.Upsert(Summary("dialog-a", DialogKind.Private, lastMessageId: "150", settingsHash: CurrentHash), DateTime.UtcNow, cancellationToken);

        // Act
        await RunAsync(appState, store, [Private("dialog-a")], recomputeOnly: true);

        // Assert
        var summary = (await store.Get(DialogKind.Private, "dialog-a", cancellationToken))!.Summary;
        summary.CoveredLastMessageDate.Should().Be(WorkflowTestFactory.BaseDate.AddMinutes(150).AddHours(9));
        ChatSummaryStaleness.Classify(
                summary, new SummaryBasis(CurrentHash, appState.ZoneTimeline.Key), listed.LastMessageId, appState.ToDisplayTime(listed.LastMessageDate), null)
            .Should().Be(SummaryStaleness.Fresh);
    }

    [Fact]
    public async Task ARecomputeInAnotherZoneOfAChatWithNewerMessages_LeavesThemToADownload()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        var cache = new FakeCacheService();
        var appState = State(new FakeDataProvider(), cache);
        var tokyo = TimeZoneInfo.FindSystemTimeZoneById("Asia/Tokyo");
        appState.UserPrincipal = TestCircuit.SignedIn(new Claim(CustomClaimTypes.Timezone, TimeZoneClaim.ValueOf(tokyo))).UserPrincipal;
        var listed = Dialog("dialog-a", messagesCount: 200, lastMessageId: "200");
        listed.LastMessageDate = WorkflowTestFactory.BaseDate.AddMinutes(200);
        appState.Dialogs = [listed];
        SeedChunks(cache, "dialog-a", totalCount: 150);

        var store = new GlobalSummaryStore(() => cache);
        await store.Upsert(Summary("dialog-a", DialogKind.Private, lastMessageId: "150", settingsHash: CurrentHash), DateTime.UtcNow, cancellationToken);

        // Act
        await RunAsync(appState, store, [Private("dialog-a")], recomputeOnly: true);

        // Assert
        var summary = (await store.Get(DialogKind.Private, "dialog-a", cancellationToken))!.Summary;
        summary.LastMessageId.Should().Be("150");
        summary.CoveredLastMessageDate.Should().Be(WorkflowTestFactory.BaseDate.AddMinutes(150));
        ChatSummaryStaleness.Classify(
                summary, new SummaryBasis(CurrentHash, appState.ZoneTimeline.Key), listed.LastMessageId, appState.ToDisplayTime(listed.LastMessageDate), null)
            .Should().Be(SummaryStaleness.NeedsDownload);
    }

    [Fact]
    public async Task ARecomputeOfAGroupOutOfTheLists_ReadsWhatThisComputerKeeps_NamesItsPeopleAfterItsSummary_AndAsksTheProviderNothing()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        var provider = new FakeDataProvider();
        var cache = new FakeCacheService();
        var appState = State(provider, cache);
        SeedChunks(cache, "left", totalCount: 150, ConversationKind.Group);
        var store = new GlobalSummaryStore(() => cache);
        await store.Upsert(
            Summary("left", DialogKind.Group, lastMessageId: "151", settingsHash: "0000000000000000") with
            {
                Name = "Hikers",
                Authors = [new ChatSummaryAuthor { Id = "left-user", Name = "Pat Partner", IsBot = true }],
            },
            DateTime.UtcNow, cancellationToken);

        // Act
        var progress = await RunAsync(appState, store, [new GlobalChatSelection { Kind = ConversationKind.Group, Id = "left" }], recomputeOnly: true);

        // Assert
        progress.SnapshotChats().Should().ContainSingle().Which.Should().BeEquivalentTo(
            new { State = GlobalRunChatState.Summarized, Chat = new { Name = "Hikers" } });
        var summary = (await store.Get(DialogKind.Group, "left", cancellationToken))!.Summary;
        summary.SettingsHash.Should().Be(CurrentHash);
        summary.Name.Should().Be("Hikers");
        summary.All.MessagesCount.Should().Be(150);
        summary.LastMessageId.Should().Be("151", "a recompute covers what the earlier summary did");
        summary.Authors.Should().ContainSingle(author => author.Id == "left-user").Which.Should().BeEquivalentTo(new { Name = "Pat Partner", IsBot = true });
        CallsOf(provider).Should().Be(0);
    }

    [Fact]
    public async Task ARecomputeInAnotherZone_OfAPrivateChatOutOfTheLists_DatesTheCoveredMessageInIt()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        var provider = new FakeDataProvider();
        var cache = new FakeCacheService();
        var appState = State(provider, cache);
        appState.UserPrincipal = TestCircuit.SignedIn(
            new Claim(CustomClaimTypes.Timezone, TimeZoneClaim.ValueOf(TimeZoneInfo.FindSystemTimeZoneById("Asia/Tokyo")))).UserPrincipal;
        SeedChunks(cache, "gone", totalCount: 150);
        var store = new GlobalSummaryStore(() => cache);
        await store.Upsert(
            Summary("gone", DialogKind.Private, lastMessageId: "150", settingsHash: CurrentHash) with { Name = "Pat Partner" },
            DateTime.UtcNow, cancellationToken);

        // Act
        await RunAsync(appState, store, [Private("gone")], recomputeOnly: true);

        // Assert
        var summary = (await store.Get(DialogKind.Private, "gone", cancellationToken))!.Summary;
        summary.Name.Should().Be("Pat Partner");
        summary.All.MessagesCount.Should().Be(150);
        summary.CoveredLastMessageDate.Should().Be(WorkflowTestFactory.BaseDate.AddMinutes(150).AddHours(9));
        CallsOf(provider).Should().Be(0);
    }

    [Theory]
    [InlineData("nothing kept")]
    [InlineData("kept under another schema")]
    [InlineData("a chunk short")]
    [InlineData("keeping turned off")]
    public async Task ARecomputeOfAChatOutOfTheLists_ThatThisComputerDoesNotKeepWhole_RemovesItsSummary_AndSaysSo(string kept)
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        var provider = new FakeDataProvider();
        var cache = new FakeCacheService();
        var appState = State(provider, cache);
        switch (kept)
        {
            case "kept under another schema":
                SeedChunksOfAnotherSchema(cache, "gone", totalCount: 150);
                break;
            case "a chunk short":
                SeedChunks(cache, "gone", totalCount: 150);
                await cache.Delete(MessageCacheStores.ChunkKey("gone", 0), CacheConstants.MessagesStoreName, cancellationToken);
                break;
            case "keeping turned off":
                SeedChunks(cache, "gone", totalCount: 150);
                appState.Settings = UserSettings.None;
                break;
        }

        var store = new GlobalSummaryStore(() => cache);
        await store.Upsert(
            Summary("gone", DialogKind.Private, lastMessageId: "150", settingsHash: "0000000000000000") with { Name = "Pat Partner" },
            DateTime.UtcNow, cancellationToken);

        // Act
        var progress = await RunAsync(appState, store, [Private("gone")], recomputeOnly: true);

        // Assert
        progress.SnapshotChats().Should().ContainSingle().Which.Should().BeEquivalentTo(new
        {
            State = GlobalRunChatState.Removed,
            Reason = GlobalChatOutcomeReasons.NothingKeptToRecompute,
            Chat = new { Name = "Pat Partner" },
        });
        progress.HasFailures.Should().BeFalse("there is nothing to try again");
        progress.RemovedCount.Should().Be(1);
        (await store.GetAll(DialogKind.Private, cancellationToken)).Should().BeEmpty();
        CallsOf(provider).Should().Be(0);
    }

    [Fact]
    public async Task AChatTheListsDoNotHold_KeepsItsSummary_WhileTheyAreNotRead()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        var cache = new FakeCacheService();
        var appState = State(new FakeDataProvider(), cache);
        appState.IsConversationListLoaded = false;
        var store = new GlobalSummaryStore(() => cache);
        await store.Upsert(
            Summary("unread", DialogKind.Private, lastMessageId: "150", settingsHash: "0000000000000000"), DateTime.UtcNow, cancellationToken);

        // Act
        var progress = await RunAsync(appState, store, [Private("unread")], recomputeOnly: true);

        // Assert
        var outcome = progress.SnapshotOutcomes().Single();
        (outcome.Result, outcome.Reason).Should().Be((GlobalChatResult.Failed, GlobalChatOutcomeReasons.NotInConversationLists));
        (await store.Get(DialogKind.Private, "unread", cancellationToken)).Should().NotBeNull();
    }

    [Fact]
    public async Task AChatOutOfTheListsWithACurrentSummary_IsUpToDate_AndOneWithoutASummaryFails()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        var cache = new FakeCacheService();
        var appState = State(new FakeDataProvider(), cache);
        var store = new GlobalSummaryStore(() => cache);
        await store.Upsert(Summary("gone", DialogKind.Private, lastMessageId: "150", settingsHash: CurrentHash), DateTime.UtcNow, cancellationToken);

        // Act
        var progress = await RunAsync(appState, store, [Private("gone"), Private("unknown")]);

        // Assert
        progress.SnapshotOutcomes().Select(outcome => (outcome.Result, outcome.Reason)).Should().Equal(
            (GlobalChatResult.Skipped, null),
            (GlobalChatResult.Failed, GlobalChatOutcomeReasons.NotInConversationLists));
        (await store.Get(DialogKind.Private, "gone", cancellationToken)).Should().NotBeNull();
    }

    [Fact]
    public async Task DownloadWeights_CountOnlyWhatTheRunFetches()
    {
        // Arrange
        var provider = new FakeDataProvider();
        var cache = new FakeCacheService();
        var appState = State(provider, cache);
        appState.Dialogs =
        [
            Dialog("fresh", messagesCount: 150, lastMessageId: "150"),
            Dialog("tail", messagesCount: 250, lastMessageId: "250"),
            Dialog("new", messagesCount: 40, lastMessageId: "40"),
        ];
        SeedChunks(cache, "tail", totalCount: 200);
        WorkflowTestFactory.ServeMessages(provider, appState, new() { ["fresh"] = 150, ["tail"] = 250, ["new"] = 40 });

        var store = new GlobalSummaryStore(() => cache);
        var cancellationToken = TestContext.Current.CancellationToken;
        await store.Upsert(
            Summary("fresh", DialogKind.Private, lastMessageId: "150", settingsHash: CurrentHash),
            DateTime.UtcNow, cancellationToken);
        await store.Upsert(
            Summary("tail", DialogKind.Private, lastMessageId: "200", settingsHash: CurrentHash),
            DateTime.UtcNow, cancellationToken);

        // Act
        var progress = await RunAsync(
            appState, store,
            [Private("fresh"), Private("tail"), Private("new"), new GlobalChatSelection { Kind = ConversationKind.Channel, Id = "channel" }]);

        // Assert — the 50-message tail beyond the cached base plus the uncached chat; the skip and the channel fetch nothing.
        progress.CompletedDownloadWeight.Should().Be(90);
        progress.CompletedDownloadWeight.Should().Be(90);
        progress.FailedCount.Should().Be(1);
        progress.CompletedWeight.Should().Be(progress.TotalWeight, "the channel fails before it begins, yet its weight completes");
    }

    [Fact]
    public async Task DownloadWeights_ReadTheRecordedCachedCount_SoAStaleChatsNewMessagesCount()
    {
        // Arrange — a full chunk plus a 3-message tail from an earlier refresh; read as two full chunks the base would
        // cover the scouted 110 and hide the 7 new messages.
        var provider = new FakeDataProvider();
        var cache = new FakeCacheService();
        var appState = State(provider, cache);
        appState.Dialogs = [Dialog("stale", messagesCount: 110, lastMessageId: "110")];
        SeedChunkSizes(cache, "stale", 100, 3);
        WorkflowTestFactory.ServeMessages(provider, appState, new() { ["stale"] = 110 });

        var store = new GlobalSummaryStore(() => cache);
        await store.Upsert(
            Summary("stale", DialogKind.Private, lastMessageId: "103", settingsHash: CurrentHash),
            DateTime.UtcNow, TestContext.Current.CancellationToken);

        // Act
        var progress = await RunAsync(appState, store, [Private("stale")]);

        // Assert
        progress.CompletedDownloadWeight.Should().Be(7);
        progress.CompletedDownloadWeight.Should().Be(7);
        provider.GetRequestedMessagesCalls.Should().Be(1);
    }

    [Fact]
    public async Task ServiceTailChat_StampsTheScoutedCursor_AndStaysFresh()
    {
        // Arrange
        var provider = new FakeDataProvider();
        var cache = new FakeCacheService();
        var appState = State(provider, cache);
        var listed = Dialog("dialog-a", messagesCount: 200, lastMessageId: "210");
        listed.LastMessageDate = WorkflowTestFactory.BaseDate.AddMinutes(210);
        appState.Dialogs = [listed];
        WorkflowTestFactory.ServeMessages(provider, appState, new() { ["dialog-a"] = 200 });
        // The chat's newest message is one the download never maps (a service event): scouting reports the raw top id 210,
        // while the count probe and the downloadable corpus both end at the newest mapped message, 200.
        provider.LastMessageContainerHandler = (_, _) => Task.FromResult(new DtoMessagesContainer
        {
            Count = 200,
            Messages = [WorkflowTestFactory.NumberedMessage("dialog-a-user", 200)],
        });

        var store = new GlobalSummaryStore(() => cache);

        // Act
        var progress = await RunAsync(appState, store, [Private("dialog-a")]);

        // Assert
        progress.SummarizedCount.Should().Be(1);
        var stored = await store.Get(DialogKind.Private, "dialog-a", TestContext.Current.CancellationToken);
        stored!.Summary.LastMessageId.Should().Be("210", "coverage is the scouted cursor, not the analyzed tail");
        stored.Summary.All.MessagesCount.Should().Be(200);
        stored.Summary.CoveredLastMessageDate.Should().Be(WorkflowTestFactory.BaseDate.AddMinutes(210));
        stored.Summary.LastMessageDate.Should().Be(WorkflowTestFactory.BaseDate.AddMinutes(200), "the chat is dated by what it shows");

        // The next scouting pass reports the same raw top id again.
        appState.Dialogs[0].LastMessageId = "210";
        var second = await RunAsync(appState, store, [Private("dialog-a")]);
        second.SkippedCount.Should().Be(1, "the refreshed summary must not re-flag as stale");
    }

    [Fact]
    public async Task ChatWhoseListIsOlderThanItsMessages_StampsTheProbedCursor_AndStaysFresh()
    {
        // Arrange — the list was fetched before messages 151–200 came; the count probe sees 200.
        var provider = new FakeDataProvider();
        var cache = new FakeCacheService();
        var appState = State(provider, cache);
        var listed = Dialog("dialog-a", messagesCount: 150, lastMessageId: "150");
        appState.Dialogs = [listed];
        WorkflowTestFactory.ServeMessages(provider, appState, new() { ["dialog-a"] = 200 });

        var store = new GlobalSummaryStore(() => cache);

        // Act
        var progress = await RunAsync(appState, store, [Private("dialog-a")]);
        var second = await RunAsync(appState, store, [Private("dialog-a")]);

        // Assert
        progress.SummarizedCount.Should().Be(1);
        var stored = await store.Get(DialogKind.Private, "dialog-a", TestContext.Current.CancellationToken);
        stored!.Summary.LastMessageId.Should().Be("200", "the count probe saw a newer message than the list");
        listed.LastMessageId.Should().Be("200");
        second.SkippedCount.Should().Be(1, "nothing came after the run");
    }

    [Fact]
    public async Task AnEmptyChatWhoseListIsOlderThanItsMessages_MarksTheProbedCursor_SoTheNextRunAsksNothing()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        var provider = new FakeDataProvider();
        var cache = new FakeCacheService();
        var appState = State(provider, cache);
        appState.Dialogs = [Dialog("pins-only", messagesCount: 2, lastMessageId: "2")];
        WorkflowTestFactory.ServeMessages(provider, appState, new() { ["pins-only"] = 3 });
        var serve = provider.RequestedMessagesHandler!;
        provider.RequestedMessagesHandler = async (parameters, token) => [.. (await serve(parameters, token)).Select(ServiceLine)];

        var store = new GlobalSummaryStore(() => cache);
        await RunAsync(appState, store, [Private("pins-only")]);
        var mark = await store.GetEmptyMark(DialogKind.Private, "pins-only", cancellationToken);
        int RequestsSoFar() => provider.GetRequestedMessagesCalls + provider.GetLastMessageContainerCalls + provider.GetMessagesCountCalls;
        var requestsBefore = RequestsSoFar();

        // Act
        var again = await RunAsync(appState, store, [Private("pins-only")]);

        // Assert
        mark!.LastMessageId.Should().Be("3");
        again.SnapshotOutcomes().Single().Result.Should().Be(GlobalChatResult.Empty);
        (RequestsSoFar() - requestsBefore).Should().Be(0);
    }

    [Theory]
    [InlineData("210", "200", "210")]
    [InlineData("150", "200", "200")]
    [InlineData("150", null, "150")]
    [InlineData(null, "200", "200")]
    [InlineData("", "", null)]
    [InlineData("abc", "200", "abc")]
    public void NewestCursor_TakesTheLaterOfTheScoutedAndProbedIds(string? scouted, string? probed, string? expected)
    {
        // Act
        var newest = SummarizeChatStep.NewestCursor(scouted, probed);

        // Assert
        newest.Should().Be(expected);
    }

    [Fact]
    public async Task ChatClaimedElsewhereWhileItsSummaryIsRead_IsReportedAndKeepsTheOtherLoadsScratch()
    {
        // Arrange
        var provider = new FakeDataProvider();
        var cache = new FakeCacheService();
        var appState = State(provider, cache);
        appState.Dialogs =
        [
            Dialog("dialog-a", messagesCount: 150, lastMessageId: "150"),
            Dialog("dialog-b", messagesCount: 40, lastMessageId: "40"),
        ];
        WorkflowTestFactory.ServeMessages(provider, appState, new() { ["dialog-a"] = 150, ["dialog-b"] = 40 });

        var store = new ClaimingSummaryStore(new GlobalSummaryStore(() => cache), appState, "dialog-a");

        // Act
        var progress = await RunAsync(appState, store, [Private("dialog-a"), Private("dialog-b")]);

        // Assert
        var outcomeA = progress.SnapshotOutcomes().Single(outcome => outcome.Id.Id == "dialog-a");
        outcomeA.Result.Should().Be(GlobalChatResult.Failed);
        outcomeA.Reason.Should().Contain("being loaded elsewhere");

        appState.Residency.GetMessageChunks("dialog-a").Should().BeSameAs(store.ClaimedList).And.BeEmpty();
        provider.MessageDownloadParameters.Should().NotContain(p => p.InputPeer.Id == "dialog-a-user");

        progress.SnapshotOutcomes().Single(outcome => outcome.Id.Id == "dialog-b").Result.Should().Be(GlobalChatResult.Summarized);
    }

    [Fact]
    public async Task AChatBeingLoadedElsewhere_IsPassedOverWhileItsSummaryIsFresh_AndFailsOnceItIsStale()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        var provider = new FakeDataProvider();
        var cache = new FakeCacheService();
        var appState = State(provider, cache);
        appState.Dialogs =
        [
            Dialog("dialog-fresh", messagesCount: 150, lastMessageId: "150"),
            Dialog("dialog-stale", messagesCount: 40, lastMessageId: "40"),
        ];
        var store = new GlobalSummaryStore(() => cache);
        await store.Upsert(Summary("dialog-fresh", DialogKind.Private, lastMessageId: "150", CurrentHash), DateTime.UtcNow, cancellationToken);
        await store.Upsert(Summary("dialog-stale", DialogKind.Private, lastMessageId: "30", CurrentHash), DateTime.UtcNow, cancellationToken);
        appState.Residency.TryClaimMessageChunks("dialog-fresh");
        appState.Residency.TryClaimMessageChunks("dialog-stale");

        // Act
        var progress = await RunAsync(appState, store, [Private("dialog-fresh"), Private("dialog-stale")]);

        // Assert
        progress.SnapshotOutcomes().Select(outcome => (outcome.Id.Id, outcome.Result, outcome.Reason)).Should().Equal(
            ("dialog-fresh", GlobalChatResult.Skipped, null),
            ("dialog-stale", GlobalChatResult.Failed, GlobalChatOutcomeReasons.BeingLoadedElsewhere));
    }

    private static GlobalChatSelection Private(string dialogId)
        => new() { Kind = ConversationKind.Private, Id = dialogId };

    private static DtoMessage ServiceLine(DtoMessage message)
    {
        message.FromId = string.Empty;
        return message;
    }

    /// <summary>A chat page claims the chat while the run classifies it, not when the download weighing reads its
    /// summary earlier.</summary>
    private sealed class ClaimingSummaryStore(IGlobalSummaryStore inner, ScopedAppState appState, string dialogId) : IGlobalSummaryStore
    {
        public IReadOnlyList<MessageChunk>? ClaimedList { get; private set; }

        public Task<StoredChatSummary?> Get(DialogKind kind, string id, CancellationToken cancellationToken = default)
        {
            if (ClaimedList is null && appState.GlobalLoading?.CurrentChat?.Selection.Id.Id == dialogId)
            {
                appState.Residency.TryClaimMessageChunks(dialogId);
                ClaimedList = appState.Residency.GetMessageChunks(dialogId);
            }

            return inner.Get(kind, id, cancellationToken);
        }

        public Task<IReadOnlyList<StoredChatSummary>> GetAll(DialogKind kind, CancellationToken cancellationToken = default)
            => inner.GetAll(kind, cancellationToken);

        public Task<bool> Upsert(ChatSummary summary, DateTime summarizedAtUtc, CancellationToken cancellationToken = default)
            => inner.Upsert(summary, summarizedAtUtc, cancellationToken);

        public Task<bool> Remove(DialogKind kind, string id, CancellationToken cancellationToken = default)
            => inner.Remove(kind, id, cancellationToken);

        public Task<EmptyChatMark?> GetEmptyMark(DialogKind kind, string id, CancellationToken cancellationToken = default)
            => inner.GetEmptyMark(kind, id, cancellationToken);

        public Task<IReadOnlyList<EmptyChatMark>> GetEmptyMarks(DialogKind kind, CancellationToken cancellationToken = default)
            => inner.GetEmptyMarks(kind, cancellationToken);

        public Task<bool> MarkEmpty(EmptyChatMark mark, CancellationToken cancellationToken = default)
            => inner.MarkEmpty(mark, cancellationToken);

        public Task<bool> ForgetEmpty(DialogKind kind, string id, CancellationToken cancellationToken = default)
            => inner.ForgetEmpty(kind, id, cancellationToken);
    }

    /// <summary>A store whose writes fail, as a full disk or a locked file makes them.</summary>
    private sealed class RefusingSummaryStore(IGlobalSummaryStore inner) : IGlobalSummaryStore
    {
        public Task<StoredChatSummary?> Get(DialogKind kind, string id, CancellationToken cancellationToken = default)
            => inner.Get(kind, id, cancellationToken);

        public Task<IReadOnlyList<StoredChatSummary>> GetAll(DialogKind kind, CancellationToken cancellationToken = default)
            => inner.GetAll(kind, cancellationToken);

        public Task<bool> Upsert(ChatSummary summary, DateTime summarizedAtUtc, CancellationToken cancellationToken = default)
            => Task.FromResult(false);

        public Task<bool> Remove(DialogKind kind, string id, CancellationToken cancellationToken = default)
            => inner.Remove(kind, id, cancellationToken);

        public Task<EmptyChatMark?> GetEmptyMark(DialogKind kind, string id, CancellationToken cancellationToken = default)
            => inner.GetEmptyMark(kind, id, cancellationToken);

        public Task<IReadOnlyList<EmptyChatMark>> GetEmptyMarks(DialogKind kind, CancellationToken cancellationToken = default)
            => inner.GetEmptyMarks(kind, cancellationToken);

        public Task<bool> MarkEmpty(EmptyChatMark mark, CancellationToken cancellationToken = default)
            => Task.FromResult(false);

        public Task<bool> ForgetEmpty(DialogKind kind, string id, CancellationToken cancellationToken = default)
            => inner.ForgetEmpty(kind, id, cancellationToken);
    }

    private static ScopedAppState State(FakeDataProvider provider, FakeCacheService cache)
    {
        var appState = WorkflowTestFactory.State(provider, cache, UserSettings.EnableCaching | UserSettings.CacheMessages);
        appState.User = WorkflowTestFactory.User();
        appState.IsConversationListLoaded = true;
        return appState;
    }

    private static int CallsOf(FakeDataProvider provider) =>
        provider.GetRequestedMessagesCalls + provider.GetLastMessageContainerCalls + provider.GetMessagesCountCalls
        + provider.GetChatRosterCalls + provider.MessageAuthorBatches.Count + provider.GetMessageReactorsCalls;

    private static DtoDialog Dialog(string id, int? messagesCount, string lastMessageId)
    {
        var dialog = WorkflowTestFactory.Dialog(id, messagesCount: messagesCount);
        dialog.LastMessageId = lastMessageId;
        return dialog;
    }

    private static void SeedChunks(FakeCacheService cache, string dialogId, int totalCount, ConversationKind kind = ConversationKind.Private)
    {
        var sizes = Enumerable.Range(0, (totalCount + DialogLoadingWorkflow.MessageChunkSize - 1) / DialogLoadingWorkflow.MessageChunkSize)
            .Select(index => Math.Min(DialogLoadingWorkflow.MessageChunkSize, totalCount - index * DialogLoadingWorkflow.MessageChunkSize))
            .ToArray();
        SeedChunkSizes(cache, dialogId, kind, sizes);
    }

    private static void SeedChunksOfAnotherSchema(FakeCacheService cache, string dialogId, int totalCount)
    {
        SeedChunks(cache, dialogId, totalCount);
        cache.Seed(dialogId, CacheConstants.MessagesMetaStoreName, new CachedMessagesManifest
        {
            SchemaVersion = CachedMessagesManifest.CurrentSchemaVersion - 1,
            ChunkCount = (totalCount + DialogLoadingWorkflow.MessageChunkSize - 1) / DialogLoadingWorkflow.MessageChunkSize,
            MessageCount = totalCount,
        });
    }

    private static void SeedChunkSizes(FakeCacheService cache, string dialogId, params int[] sizes) =>
        SeedChunkSizes(cache, dialogId, ConversationKind.Private, sizes);

    private static void SeedChunkSizes(FakeCacheService cache, string dialogId, ConversationKind kind, int[] sizes)
    {
        var chunks = new List<DtoMessage[]>();
        var nextId = 1;
        foreach (var size in sizes)
        {
            chunks.Add([.. Enumerable.Range(nextId, size).Select(id => WorkflowTestFactory.NumberedMessage(dialogId + "-user", id))]);
            nextId += size;
        }

        SeedChunkList(cache, dialogId, chunks, kind);
    }

    private static void SeedChunkList(
        FakeCacheService cache, string dialogId, IReadOnlyList<DtoMessage[]> chunks, ConversationKind kind = ConversationKind.Private)
    {
        for (var index = 0; index < chunks.Count; index++)
            cache.Seed(MessageCacheStores.ChunkKey(dialogId, index), MessageCacheStores.Chunks(kind), chunks[index]);

        cache.Seed(dialogId, MessageCacheStores.Manifest(kind), new CachedMessagesManifest
        {
            SchemaVersion = CachedMessagesManifest.CurrentSchemaVersion,
            ChunkCount = chunks.Count,
            MessageCount = chunks.Sum(chunk => chunk.Length),
        });
    }

    private static ChatSummary Summary(string dialogId, DialogKind kind, string lastMessageId, string settingsHash) =>
        Summaries.Chat(dialogId, kind: kind, last: WorkflowTestFactory.BaseDate.AddMinutes(int.Parse(lastMessageId, CultureInfo.InvariantCulture))) with
        {
            LastMessageId = lastMessageId,
            SettingsHash = settingsHash,
            ZonesKey = CurrentZone,
        };

    private static async Task<GlobalLoadingProgress> RunAsync(
        ScopedAppState appState,
        IGlobalSummaryStore store,
        IReadOnlyList<GlobalChatSelection> selections,
        bool recomputeOnly = false,
        TimeSpan stepErrorReportDelay = default)
    {
        using (var host = WorkflowTestHost.Start(
                   workflows =>
                   {
                       workflows.RegisterWorkflow<GlobalLoadingWorkflow, GlobalLoadingRun>();
                       workflows.RegisterWorkflow<GlobalChatWorkflow, GlobalLoadingRun>();
                   },
                   services => services
                       .AddWorkflowStepMiddleware<WorkflowFailureReasonMiddleware>()
                       .AddWorkflowStepMiddleware<WorkflowStepCachingMiddleware>(),
                   stepErrorReportDelay))
        {
            var orchestrator = new WorkflowOrchestrator(host.Host, store);
            var started = await orchestrator.StartGlobalLoadingAsync(appState, selections, recomputeOnly);
            started.Should().BeTrue();

            await host.WaitUntilAsync(() => appState.GlobalLoading?.IsRunning == false, "global run completion");
        }

        return appState.GlobalLoading!;
    }
}
