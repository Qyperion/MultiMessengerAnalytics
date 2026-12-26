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
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Services;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Workflows;

/// <summary>A Global run stopped while the messenger's pause lasts: a pause that ends only when it is cut short.</summary>
[Collection(NoRetryDelay.Collection)]
public class StoppedGlobalRunTests : IDisposable
{
    private readonly FakeDataProvider _provider = new();
    private readonly FakeCacheService _cache = new();
    private readonly ScopedAppState _appState;
    private readonly GlobalSummaryStore _summaries;

    public StoppedGlobalRunTests()
    {
        _appState = WorkflowTestFactory.State(_provider, _cache, UserSettings.EnableCaching | UserSettings.CacheMessages);
        _appState.User = WorkflowTestFactory.User();
        _summaries = new GlobalSummaryStore(() => _cache);
        WorkflowRetryHelper.DelayAsync = (_, token) => Task.Delay(Timeout.InfiniteTimeSpan, token);
    }

    [Fact]
    public async Task APauseOfADownload_EndsAtOnce_AndTheChatIsLeftForALaterRun()
    {
        // Arrange
        var dialog = WorkflowTestFactory.Dialog("dialog-a", messagesCount: 250);
        dialog.LastMessageId = "250";
        _appState.Dialogs = [dialog];
        WorkflowTestFactory.ServeMessages(_provider, _appState, new() { ["dialog-a"] = 250 });
        var serving = _provider.RequestedMessagesHandler!;
        var pages = 0;
        _provider.RequestedMessagesHandler = (parameters, token) => ++pages == 2 ? throw AsksToWait() : serving(parameters, token);

        // Act
        var (run, stepErrors) = await StopInThePauseAsync(new GlobalChatSelection { Kind = ConversationKind.Private, Id = "dialog-a" });

        // Assert
        run.WasCancelled.Should().BeTrue();
        run.CurrentWait.Should().BeNull();
        run.SnapshotChats().Should().ContainSingle().Which.State.Should().Be(GlobalRunChatState.Queued);
        pages.Should().Be(2, "a stopped run asks the messenger nothing more");
        stepErrors.Should().BeEmpty("nothing failed");
        _cache.SavedEntries.Where(entry => entry.Store == MessageCacheStores.Chunks(ConversationKind.Private)).Should()
            .ContainSingle("the page that was not given is not kept as an empty one");
    }

    [Fact]
    public async Task APauseBeforeTheRoster_EndsAtOnce_AndTheGroupGetsNoSummaryWithoutIt()
    {
        // Arrange
        var chat = WorkflowTestFactory.Chat("chat-1", "Walkers", membersCount: 3, messagesCount: 40);
        chat.LastMessageId = "40";
        _appState.Chats = [chat];
        WorkflowTestFactory.ServeMessages(_provider, _appState, new() { ["chat-1"] = 40 });
        _provider.ChatRosterHandler = (_, _) => throw AsksToWait();

        // Act
        var (run, stepErrors) = await StopInThePauseAsync(new GlobalChatSelection { Kind = ConversationKind.Group, Id = "chat-1" });

        // Assert
        run.SnapshotOutcomes().Should().BeEmpty();
        stepErrors.Should().BeEmpty();
        (await _summaries.Get(DialogKind.Group, "chat-1", TestContext.Current.CancellationToken)).Should().BeNull();
        _appState.Residency.HasMessageChunks("chat-1").Should().BeFalse();
    }

    private async Task<(GlobalLoadingProgress Run, IReadOnlyList<string> StepErrors)> StopInThePauseAsync(GlobalChatSelection chat)
    {
        using var host = WorkflowTestHost.Start(
            workflows =>
            {
                workflows.RegisterWorkflow<GlobalLoadingWorkflow, GlobalLoadingRun>();
                workflows.RegisterWorkflow<GlobalChatWorkflow, GlobalLoadingRun>();
            },
            services => services
                .AddWorkflowStepMiddleware<WorkflowFailureReasonMiddleware>()
                .AddWorkflowStepMiddleware<WorkflowStepCachingMiddleware>());
        var orchestrator = new WorkflowOrchestrator(host.Host, _summaries);
        await orchestrator.StartGlobalLoadingAsync(_appState, [chat]);
        var run = _appState.GlobalLoading!;
        await host.WaitUntilAsync(() => run.CurrentWait is not null, "the messenger's pause");

        orchestrator.CancelGlobalLoading(_appState);
        await host.WaitUntilAsync(() => !run.IsRunning, "the end of the stopped run");
        return (run, host.StepErrors);
    }

    private static ProviderThrottledException AsksToWait() =>
        new("Lumen", TimeSpan.FromMinutes(4), new InvalidOperationException("Wait."));

    public void Dispose() => WorkflowRetryHelper.DelayAsync = NoRetryDelay.Skip;
}
