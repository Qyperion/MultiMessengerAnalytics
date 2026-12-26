using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.Application.Workflows;
using MultiMessengerAnalytics.Application.Workflows.Middlewares;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Services;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using System.Collections.Concurrent;
using System.Reflection;
using System.Runtime.ExceptionServices;

using WorkflowCore.Interface;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Services;

public class WorkflowOrchestratorGlobalStartTests
{
    [Fact]
    public async Task AStartTheHostRefuses_LeavesNoRunGoing_SoTheNextStartRunsOnce()
    {
        // Arrange
        var appState = State();
        var topics = new ConcurrentQueue<StateTopic>();
        appState.Notifier.StateChanged += (_, topic) => topics.Enqueue(topic);
        using var host = StartHost();
        var gated = GatedWorkflowHost.Over(host.Host, refusals: 1);
        var orchestrator = new WorkflowOrchestrator(gated.Host, new GlobalSummaryStore(() => new FakeCacheService()));

        // Act
        var refused = () => orchestrator.StartGlobalLoadingAsync(appState, [Private("dialog-a")]);
        await refused.Should().ThrowAsync<InvalidOperationException>();
        var afterRefusal = appState.GlobalLoading;
        var toldOfRefusal = topics.Contains(StateTopic.GlobalLoading);
        var started = await orchestrator.StartGlobalLoadingAsync(appState, [Private("dialog-a")]);
        await host.WaitUntilAsync(() => appState.GlobalLoading?.IsRunning == false, "global run completion");

        // Assert
        afterRefusal.Should().BeNull();
        toldOfRefusal.Should().BeTrue();
        started.Should().BeTrue();
        gated.StartedCount.Should().Be(1);
        host.StepErrors.Should().BeEmpty();
    }

    [Fact]
    public async Task AStartTheHostRefuses_PutsBackTheFinishedRunBeforeIt_WhoseFinishIsNotTheRefusedOnes()
    {
        // Arrange
        var appState = State();
        var finished = GlobalRuns.Of(150);
        finished.Finish(cancelled: false);
        appState.GlobalLoading = finished;
        using var host = StartHost();
        var gated = GatedWorkflowHost.Over(host.Host, refusals: 1);
        var orchestrator = new WorkflowOrchestrator(gated.Host, new GlobalSummaryStore(() => new FakeCacheService()));

        // Act
        var refused = () => orchestrator.StartGlobalLoadingAsync(appState, [Private("dialog-a")]);
        await refused.Should().ThrowAsync<InvalidOperationException>();

        // Assert
        appState.GlobalLoading.Should().BeSameAs(finished);
        gated.RefusedRun.Should().NotBeNull();
        GlobalLoadingProgress.FinishedOf(gated.RefusedRun, appState.GlobalLoading).Should().BeNull();
        GlobalLoadingProgress.FinishedOf(finished, appState.GlobalLoading).Should().BeSameAs(finished);
    }

    [Fact]
    public async Task ASecondStart_WhileTheFirstIsStillStarting_IsRefused()
    {
        // Arrange
        var appState = State();
        using var host = StartHost();
        var gated = GatedWorkflowHost.Over(host.Host, refusals: 0);
        var orchestrator = new WorkflowOrchestrator(gated.Host, new GlobalSummaryStore(() => new FakeCacheService()));
        var gate = gated.HoldStarts();

        // Act
        var first = orchestrator.StartGlobalLoadingAsync(appState, [Private("dialog-a")]);
        var second = await orchestrator.StartGlobalLoadingAsync(appState, [Private("dialog-a")]);
        gate.SetResult();
        var firstStarted = await first;
        await host.WaitUntilAsync(() => appState.GlobalLoading?.IsRunning == false, "global run completion");

        // Assert
        second.Should().BeFalse();
        firstStarted.Should().BeTrue();
        gated.StartedCount.Should().Be(1);
    }

    [Fact]
    public async Task ARun_CountsPeoplesMessages_NotTheServiceRowsAnImportTellsApart()
    {
        // Arrange
        var appState = State();
        appState.Dialogs[0].ServiceMessagesCount = 15;
        using var host = StartHost();
        var orchestrator = new WorkflowOrchestrator(host.Host, new GlobalSummaryStore(() => new FakeCacheService()));

        // Act
        await orchestrator.StartGlobalLoadingAsync(appState, [Private("dialog-a")]);
        await host.WaitUntilAsync(() => appState.GlobalLoading?.IsRunning == false, "global run completion");

        // Assert
        appState.GlobalLoading!.TotalWeight.Should().Be(25);
    }

    private static WorkflowTestHost StartHost() => WorkflowTestHost.Start(
        workflows =>
        {
            workflows.RegisterWorkflow<GlobalLoadingWorkflow, GlobalLoadingRun>();
            workflows.RegisterWorkflow<GlobalChatWorkflow, GlobalLoadingRun>();
        },
        services => services
            .AddWorkflowStepMiddleware<WorkflowFailureReasonMiddleware>()
            .AddWorkflowStepMiddleware<WorkflowStepCachingMiddleware>());

    private static ScopedAppState State()
    {
        var provider = new FakeDataProvider();
        var appState = WorkflowTestFactory.State(provider, new FakeCacheService(), UserSettings.EnableCaching | UserSettings.CacheMessages);
        appState.User = WorkflowTestFactory.User();
        var dialog = WorkflowTestFactory.Dialog("dialog-a", messagesCount: 40);
        dialog.LastMessageId = "40";
        appState.Dialogs = [dialog];
        WorkflowTestFactory.ServeMessages(provider, appState, new() { ["dialog-a"] = 40 });
        return appState;
    }

    private static GlobalChatSelection Private(string dialogId) => new() { Kind = ConversationKind.Private, Id = dialogId };

    /// <summary>Refuses the first starts as a failing host would, and can hold a start to stand for a slow one.</summary>
    internal class GatedWorkflowHost : DispatchProxy
    {
        private IWorkflowHost _inner = null!;
        private int _refusalsLeft;
        private Task _gate = Task.CompletedTask;
        private int _startedCount;

        public IWorkflowHost Host { get; private set; } = null!;

        public int StartedCount => Volatile.Read(ref _startedCount);

        public GlobalLoadingProgress? RefusedRun { get; private set; }

        public static GatedWorkflowHost Over(IWorkflowHost inner, int refusals)
        {
            var host = Create<IWorkflowHost, GatedWorkflowHost>();
            var gated = (GatedWorkflowHost)(object)host;
            gated._inner = inner;
            gated._refusalsLeft = refusals;
            gated.Host = host;
            return gated;
        }

        public TaskCompletionSource HoldStarts()
        {
            var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _gate = gate.Task;
            return gate;
        }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            ArgumentNullException.ThrowIfNull(targetMethod);
            return targetMethod.Name == nameof(IWorkflowController.StartWorkflow)
                ? StartAsync(targetMethod, args)
                : Forward(targetMethod, args);
        }

        private async Task<string> StartAsync(MethodInfo startWorkflow, object?[]? args)
        {
            await _gate;
            if (_refusalsLeft > 0)
            {
                _refusalsLeft--;
                RefusedRun = (args?.OfType<GlobalLoadingRun>().SingleOrDefault())?.Progress;
                throw new InvalidOperationException("The workflow host refused the start.");
            }

            var id = await (Task<string>)Forward(startWorkflow, args)!;
            Interlocked.Increment(ref _startedCount);
            return id;
        }

        private object? Forward(MethodInfo method, object?[]? args)
        {
            try
            {
                return method.Invoke(_inner, args);
            }
            catch (TargetInvocationException ex) when (ex.InnerException is { } inner)
            {
                ExceptionDispatchInfo.Throw(inner);
                throw;
            }
        }
    }
}
