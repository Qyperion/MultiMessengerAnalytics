using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.Application.Workflows;
using MultiMessengerAnalytics.Application.Workflows.Middlewares;
using MultiMessengerAnalytics.Application.Workflows.Steps;
using MultiMessengerAnalytics.ConversationProvider.Exceptions;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Services;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using System.Collections.Concurrent;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Workflows;

[Collection(NoRetryDelay.Collection)]
public class LoadingFailureTests
{
    private static readonly DialogId DialogA = "dialog-a";

    private readonly FakeDataProvider _provider = new();
    private readonly FakeCacheService _cache = new();
    private readonly RecordingSessionManager _sessions = new();
    private readonly ScopedAppState _appState;

    public LoadingFailureTests()
    {
        _appState = WorkflowTestFactory.State(_provider, _cache);
        _appState.SessionId = "session-failure";
        _appState.User = WorkflowTestFactory.User();
        var dialog = WorkflowTestFactory.Dialog("dialog-a", messagesCount: 150);
        dialog.LastMessageId = "150";
        _appState.Dialogs = [dialog];
        WorkflowTestFactory.ServeMessages(_provider, _appState, new() { ["dialog-a"] = 150 });
    }

    [Fact]
    public async Task AFailedLoad_SaysWhy_AndLeavesTheConversationFreeForTheNextLoad()
    {
        // Arrange
        var topics = new ConcurrentQueue<StateTopic>();
        _appState.Notifier.StateChanged += (_, topic) => topics.Enqueue(topic);
        _provider.RequestedMessagesHandler = (_, _) => throw new InvalidOperationException("CHANNEL_PRIVATE");
        using var host = StartHost();
        var orchestrator = Orchestrator(host);

        // Act
        await orchestrator.StartDialogLoadingAsync(_appState, "dialog-a");
        await PublishDashboardAsync(host);
        await WaitForFailureAsync(host);

        // Assert
        _appState.Residency.GetLoadFailure(DialogA).Should().Be("The load stopped with an error: CHANNEL_PRIVATE");
        _appState.Residency.HasMessageChunks(DialogA).Should().BeFalse();
        _appState.Residency.IsLoadStarted(DialogA).Should().BeFalse();
        topics.Should().Contain(StateTopic.DialogLoading);
    }

    [Fact]
    public async Task ALoadAfterAFailedOne_ForgetsTheFailureAndFinishes()
    {
        // Arrange
        var serving = _provider.RequestedMessagesHandler;
        _provider.RequestedMessagesHandler = (_, _) => throw new InvalidOperationException("CHANNEL_PRIVATE");
        using var host = StartHost();
        var orchestrator = Orchestrator(host);
        await orchestrator.StartDialogLoadingAsync(_appState, "dialog-a");
        await PublishDashboardAsync(host);
        await WaitForFailureAsync(host);
        _provider.RequestedMessagesHandler = serving;

        // Act
        await orchestrator.StartDialogLoadingAsync(_appState, "dialog-a");
        await host.WaitUntilAsync(() => _appState.Residency.HasStatistics(DialogA), "the second load's statistics");

        // Assert
        _appState.Residency.GetLoadFailure(DialogA).Should().BeNull();
        _appState.Residency.IsLoadStarted(DialogA).Should().BeTrue();
        _appState.Residency.GetStatistics(DialogA)!.Messages.Should().HaveCount(150);
    }

    [Fact]
    public async Task AGlobalRunAfterAFailedLoad_SummarizesTheChat()
    {
        // Arrange
        _appState.Settings = UserSettings.EnableCaching | UserSettings.CacheMessages;
        var serving = _provider.RequestedMessagesHandler;
        _provider.RequestedMessagesHandler = (_, _) => throw new InvalidOperationException("CHANNEL_PRIVATE");
        using var host = StartHost();
        var orchestrator = Orchestrator(host);
        await orchestrator.StartDialogLoadingAsync(_appState, "dialog-a");
        await PublishDashboardAsync(host);
        await WaitForFailureAsync(host);
        _provider.RequestedMessagesHandler = serving;

        // Act
        await orchestrator.StartGlobalLoadingAsync(_appState, [new GlobalChatSelection { Kind = ConversationKind.Private, Id = "dialog-a" }]);
        await host.WaitUntilAsync(() => _appState.GlobalLoading?.IsRunning == false, "global run completion");

        // Assert
        var outcome = _appState.GlobalLoading!.SnapshotOutcomes().Should().ContainSingle().Subject;
        outcome.Reason.Should().NotBe(GlobalChatOutcomeReasons.BeingLoadedElsewhere);
        outcome.Result.Should().NotBe(GlobalChatResult.Failed);
    }

    [Fact]
    public async Task AGlobalChatThatFails_SaysWhy_AsItsOwnPageWould()
    {
        // Arrange
        _appState.Settings = UserSettings.EnableCaching | UserSettings.CacheMessages;
        _provider.RequestedMessagesHandler = (_, _) => throw new InvalidOperationException("CHANNEL_PRIVATE");
        using var host = StartHost();

        // Act
        await Orchestrator(host).StartGlobalLoadingAsync(_appState, [new GlobalChatSelection { Kind = ConversationKind.Private, Id = "dialog-a" }]);
        await host.WaitUntilAsync(() => _appState.GlobalLoading?.IsRunning == false, "global run completion");

        // Assert
        var outcome = _appState.GlobalLoading!.SnapshotOutcomes().Should().ContainSingle().Subject;
        outcome.Result.Should().Be(GlobalChatResult.Failed);
        outcome.Reason.Should().Be("The load stopped with an error: CHANNEL_PRIVATE");
    }

    [Fact]
    public async Task AWaitTooLong_IsToldInItsOwnWords()
    {
        // Arrange
        _provider.RequestedMessagesHandler = (_, _) => throw new ProviderThrottledException(
            "Telegram", TimeSpan.FromMinutes(12), new InvalidOperationException("FLOOD_WAIT_720"));
        using var host = StartHost();

        // Act
        await Orchestrator(host).StartDialogLoadingAsync(_appState, "dialog-a");
        await PublishDashboardAsync(host);
        await WaitForFailureAsync(host);

        // Assert
        _appState.Residency.GetLoadFailure(DialogA)
            .Should().Be("Telegram asked to wait 12 min before continuing — please try again later.");
    }

    [Fact]
    public async Task ALoadOfASessionTheMessengerEnded_SaysSo_AndMarksTheSessionEnded()
    {
        // Arrange
        var calls = 0;
        _provider.RequestedMessagesHandler = (_, _) =>
        {
            Interlocked.Increment(ref calls);
            throw SessionEnded();
        };
        using var host = StartHost();

        // Act
        await Orchestrator(host).StartDialogLoadingAsync(_appState, "dialog-a");
        await PublishDashboardAsync(host);
        await WaitForFailureAsync(host);

        // Assert
        _appState.Residency.GetLoadFailure(DialogA).Should().Be("Telegram ended this session. Sign in again to go on.");
        _appState.Services.SessionEnded.Should().BeTrue();
        calls.Should().Be(1);
    }

    [Fact]
    public async Task AChatListOfASessionTheMessengerEnded_SaysSo_AndMarksTheSessionEnded()
    {
        // Arrange
        _appState.Dialogs = [];
        _provider.UserInfoHandler = _ => Task.FromResult(WorkflowTestFactory.User());
        _provider.UserConversationsHandler = _ => throw SessionEnded();
        using var host = StartHost();

        // Act
        await Orchestrator(host).StartDashboardAsync(_appState);
        await host.WaitUntilAsync(() => _appState.DashboardFailure is not null, "the dashboard's failure");

        // Assert
        _appState.DashboardFailure.Should().Be("Telegram ended this session. Sign in again to go on.");
        _appState.Services.SessionEnded.Should().BeTrue();
    }

    [Fact]
    public async Task AGlobalRunWhoseSessionTheMessengerEnded_StopsAfterThatChat()
    {
        // Arrange
        _appState.Settings = UserSettings.EnableCaching | UserSettings.CacheMessages;
        var second = WorkflowTestFactory.Dialog("dialog-b", messagesCount: 150);
        second.LastMessageId = "150";
        _appState.Dialogs = [.. _appState.Dialogs, second];
        _provider.RequestedMessagesHandler = (_, _) => throw SessionEnded();
        using var host = StartHost();

        // Act
        await Orchestrator(host).StartGlobalLoadingAsync(_appState,
        [
            new GlobalChatSelection { Kind = ConversationKind.Private, Id = "dialog-a" },
            new GlobalChatSelection { Kind = ConversationKind.Private, Id = "dialog-b" },
        ]);
        await host.WaitUntilAsync(() => _appState.GlobalLoading?.IsRunning == false, "global run completion");

        // Assert
        var run = _appState.GlobalLoading!;
        var outcome = run.SnapshotOutcomes().Should().ContainSingle().Subject;
        outcome.Id.Should().Be(DialogA);
        outcome.Reason.Should().Be("Telegram ended this session. Sign in again to go on.");
        run.SnapshotChats()[1].State.Should().Be(GlobalRunChatState.Queued);
        run.WasCancelled.Should().BeTrue();
    }

    [Fact]
    public async Task APhotoThatDoesNotLoad_KeepsTheGeneratedAvatar_AndTheStatisticsCome()
    {
        // Arrange
        _appState.Settings = UserSettings.CacheEverything;
        _provider.PhotoHandler = (_, _) => throw new InvalidOperationException("LOCATION_INVALID");
        using var host = StartHost();

        // Act
        await Orchestrator(host).StartDialogLoadingAsync(_appState, "dialog-a");
        await PublishDashboardAsync(host);
        await host.WaitUntilAsync(() => _appState.Residency.HasStatistics(DialogA), "the statistics");

        // Assert
        _appState.Residency.GetLoadFailure(DialogA).Should().BeNull();
        _appState.Dialogs[0].Recipient!.Photo!.PhotoSrc.Should().NotBeNullOrEmpty();
        _cache.SavedEntries.Should().NotContain(entry => entry.Store == MessageCacheStores.Photos(ConversationKind.Private));
    }

    [Fact]
    public async Task ALoadThatWaitedForAFailedOne_TakesOverItsMarker()
    {
        // Arrange
        _appState.Residency.TryClaimMessageChunks(DialogA);
        using var host = StartHost();
        await Orchestrator(host).StartDialogLoadingAsync(_appState, "dialog-a");
        await PublishDashboardAsync(host);

        // Act
        _appState.Residency.RecordLoadFailure(DialogA, "the earlier load's reason");
        _appState.Residency.ReleaseChunks(DialogA);
        await host.WaitUntilAsync(() => _appState.Residency.HasStatistics(DialogA), "the waiting load's statistics");

        // Assert
        _appState.Residency.GetLoadFailure(DialogA).Should().BeNull();
        _appState.Residency.IsLoadStarted(DialogA).Should().BeTrue();
    }

    [Fact]
    public void AFailureAfterTheChunksWereReleased_LeavesThoseOfTheNextHolder()
    {
        // Arrange
        var run = new DialogLoadingRun { AppState = _appState, Conversation = _appState.AllConversations.Single() };
        _appState.Residency.TryClaimMessageChunks(DialogA);

        // Act
        run.Fail("reason");

        // Assert
        _appState.Residency.HasMessageChunks(DialogA).Should().BeTrue();
        _appState.Residency.GetLoadFailure(DialogA).Should().Be("reason");
    }

    [Fact]
    public async Task AChatListThatDoesNotLoad_SaysWhy_AndComesWhenAskedForAgain()
    {
        // Arrange
        _appState.Dialogs = [];
        _provider.UserInfoHandler = _ => Task.FromResult(WorkflowTestFactory.User());
        _provider.UserConversationsHandler = _ => throw new InvalidOperationException("AUTH_KEY_UNREGISTERED");
        using var host = StartHost();
        var orchestrator = Orchestrator(host);

        // Act
        await orchestrator.StartDashboardAsync(_appState);
        await host.WaitUntilAsync(() => !_appState.IsWorkflowStarted(MainDashboardWorkflow.WorkflowId), "the dashboard's failure");
        var failure = _appState.DashboardFailure;
        var isListLoadedAfterFailure = _appState.IsConversationListLoaded;
        _provider.UserConversationsHandler = _ => Task.FromResult(new DtoUserConversations { Dialogs = [WorkflowTestFactory.Dialog()] });
        await orchestrator.StartDashboardAsync(_appState);
        await host.WaitUntilAsync(() => _appState.IsConversationListLoaded, "the chat list");

        // Assert
        failure.Should().Be("The load stopped with an error: AUTH_KEY_UNREGISTERED");
        isListLoadedAfterFailure.Should().BeFalse();
        _appState.DashboardFailure.Should().BeNull();
        _appState.Dialogs.Should().ContainSingle();
    }

    [Fact]
    public async Task AskedForAgain_AChatListThatFailed_IsWaitedForAtOnce_NotFromTheFirstAnswer()
    {
        // Arrange
        var account = new TaskCompletionSource<DtoUser>();
        _appState.DashboardFailure = "The connection was lost.";
        _provider.UserInfoHandler = _ => account.Task;
        var topics = new ConcurrentQueue<StateTopic>();
        _appState.Notifier.StateChanged += (_, topic) => topics.Enqueue(topic);
        using var host = StartHost();

        // Act
        await Orchestrator(host).StartDashboardAsync(_appState);

        // Assert
        _appState.DashboardFailure.Should().BeNull();
        topics.Should().Contain(StateTopic.DialogsList);
        account.SetResult(WorkflowTestFactory.User());
    }

    [Fact]
    public async Task AStartTheHostRefuses_LeavesNoMarker()
    {
        // Arrange
        using var host = WorkflowTestHost.Start(_ => { });
        var orchestrator = Orchestrator(host);

        // Act
        var load = () => orchestrator.StartDialogLoadingAsync(_appState, "dialog-a");
        var dashboard = () => orchestrator.StartDashboardAsync(_appState);

        // Assert
        await load.Should().ThrowAsync<Exception>();
        await dashboard.Should().ThrowAsync<Exception>();
        _appState.Residency.IsLoadStarted(DialogA).Should().BeFalse();
        _appState.IsWorkflowStarted(MainDashboardWorkflow.WorkflowId).Should().BeFalse();
    }

    private WorkflowTestHost StartHost() => WorkflowTestHost.Start(
        workflows =>
        {
            workflows.RegisterWorkflow<MainDashboardWorkflow, ScopedAppState>();
            workflows.RegisterWorkflow<DialogLoadingWorkflow, DialogLoadingRun>();
            workflows.RegisterWorkflow<GlobalLoadingWorkflow, GlobalLoadingRun>();
            workflows.RegisterWorkflow<GlobalChatWorkflow, GlobalLoadingRun>();
        },
        services => services
            .AddSingleton<ISessionManager>(_sessions)
            .AddWorkflowStepMiddleware<WorkflowFailureReasonMiddleware>()
            .AddWorkflowStepMiddleware<WorkflowStepCachingMiddleware>());

    private static WorkflowOrchestrator Orchestrator(WorkflowTestHost host) =>
        new(host.Host, new GlobalSummaryStore(() => new FakeCacheService()));

    private Task PublishDashboardAsync(WorkflowTestHost host) =>
        host.PublishWhenAwaitedAsync(nameof(MainDashboardWorkflow), _appState.CircuitId, _appState.CircuitId);

    private static ProviderSessionEndedException SessionEnded() =>
        new("Telegram", new InvalidOperationException("AUTH_KEY_UNREGISTERED"));

    private Task WaitForFailureAsync(WorkflowTestHost host) =>
        host.WaitUntilAsync(() => _appState.Residency.GetLoadFailure(DialogA) is not null, "the load's failure");
}
