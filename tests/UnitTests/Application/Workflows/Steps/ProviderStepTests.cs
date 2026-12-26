using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Workflows;
using MultiMessengerAnalytics.Application.Workflows.Steps;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Exceptions;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using WorkflowCore.Interface;
using WorkflowCore.Models;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Workflows.Steps;

[Collection(NoRetryDelay.Collection)]
public class ProviderStepTests : IDisposable
{
    [Fact]
    public async Task RunAsync_WithTheSessionProvider_HandsItToTheStep()
    {
        // Arrange
        var provider = new FakeDataProvider();
        var appState = WorkflowTestFactory.State(provider);
        var step = new AskingStep { AppState = appState };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        step.AskedProvider.Should().BeSameAs(provider);
    }

    [Fact]
    public async Task RunAsync_WithoutAProvider_MovesOnWithoutRunningTheStep()
    {
        // Arrange
        var appState = new ScopedAppState();
        var step = new AskingStep { AppState = appState };

        // Act
        var result = await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        result.Proceed.Should().BeTrue();
        step.AskedProvider.Should().BeNull();
    }

    [Fact]
    public async Task RunAsync_WhenTheMessengerAsksAChatsLoadToWait_ShowsThePauseOnItsPageWhileItLasts()
    {
        // Arrange
        var appState = WorkflowTestFactory.State(new FakeDataProvider());
        var run = new DialogLoadingRun { AppState = appState, Conversation = ConversationDescriptor.FromDialog(WorkflowTestFactory.Dialog()) };
        var step = new ThrottledOnceStep { AppState = appState };
        ProviderWait? duringThePause = null;
        WorkflowRetryHelper.DelayAsync = (_, _) =>
        {
            duringThePause = appState.Residency.GetProviderWait(run.ResidencyKey);
            return Task.CompletedTask;
        };

        // Act
        await step.RunAsync(new FakeStepExecutionContext { Workflow = new WorkflowInstance { Data = run } });

        // Assert
        duringThePause.Should().BeEquivalentTo(new { MessengerName = ThrottledOnceStep.Messenger });
        appState.Residency.GetProviderWait(run.ResidencyKey).Should().BeNull();
        step.Calls.Should().Be(2);
    }

    [Fact]
    public async Task RunAsync_WhenTheMessengerAsksAGlobalRunToWait_ShowsThePauseInTheRunWhileItLasts()
    {
        // Arrange
        var appState = WorkflowTestFactory.State(new FakeDataProvider());
        var run = new GlobalLoadingRun { AppState = appState, Progress = GlobalRuns.Of(100) };
        var step = new ThrottledOnceStep { AppState = appState };
        ProviderWait? duringThePause = null;
        WorkflowRetryHelper.DelayAsync = (_, _) =>
        {
            duringThePause = run.Progress.CurrentWait;
            return Task.CompletedTask;
        };

        // Act
        await step.RunAsync(new FakeStepExecutionContext { Workflow = new WorkflowInstance { Data = run } });

        // Assert
        duringThePause.Should().NotBeNull();
        run.Progress.CurrentWait.Should().BeNull();
    }

    [Fact]
    public async Task RunAsync_InARunTheUserStopped_AsksNothing()
    {
        // Arrange
        var appState = WorkflowTestFactory.State(new FakeDataProvider());
        var run = new GlobalLoadingRun { AppState = appState, Progress = GlobalRuns.Of(100) };
        var step = new ThrottledOnceStep { AppState = appState };
        run.Progress.RequestCancellation();

        // Act
        var act = () => step.RunAsync(new FakeStepExecutionContext { Workflow = new WorkflowInstance { Data = run } });

        // Assert
        await act.Should().ThrowAsync<LoadStoppedException>();
        step.Calls.Should().Be(0);
    }

    [Fact]
    public async Task RunAsync_InAWorkflowWhoseLoadNoPageShows_SitsThePauseOutAsBefore()
    {
        // Arrange
        var appState = WorkflowTestFactory.State(new FakeDataProvider());
        var step = new ThrottledOnceStep { AppState = appState };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        step.Calls.Should().Be(2);
    }

    public void Dispose() => WorkflowRetryHelper.DelayAsync = NoRetryDelay.Skip;

    private sealed class ThrottledOnceStep : ProviderStep
    {
        public const string Messenger = "Lumen";

        public int Calls { get; private set; }

        protected override async Task<ExecutionResult> RunAsync(IDataProvider provider, IStepExecutionContext context)
        {
            await WorkflowRetryHelper.RequiredAsync(
                _ => ++Calls == 1
                    ? throw new ProviderThrottledException(Messenger, TimeSpan.FromSeconds(3), new InvalidOperationException("Wait."))
                    : Task.FromResult("ok"),
                "throttled-once",
                context.CancellationToken);
            return ExecutionResult.Next();
        }
    }

    private sealed class AskingStep : ProviderStep
    {
        public IDataProvider? AskedProvider { get; private set; }

        protected override Task<ExecutionResult> RunAsync(IDataProvider provider, IStepExecutionContext context)
        {
            AskedProvider = provider;
            return Task.FromResult(ExecutionResult.Next());
        }
    }
}
