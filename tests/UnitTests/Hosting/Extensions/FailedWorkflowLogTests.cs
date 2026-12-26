using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using MultiMessengerAnalytics.Application.Workflows.Middlewares;
using MultiMessengerAnalytics.Hosting.Extensions;
using MultiMessengerAnalytics.Infrastructure.DAL.Diagnostics;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using WorkflowCore.Interface;
using WorkflowCore.Models;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Hosting.Extensions;

public class FailedWorkflowLogTests
{
    [Fact]
    public async Task ARunItsStepEnded_IsNoLongerRunning_AndKeepsItsReasonThroughARestart()
    {
        // Arrange
        using var temp = TemporaryDirectory.Create();
        var options = new DiagnosticsOptions { DatabasePath = temp.GetFilePath("diagnostics.db") };
        using (var store = new DiagnosticsDbStore(options))
        {
            var log = new LiteDbWorkflowExecutionLog(store);
            using var host = WorkflowTestHost.Start(
                workflows =>
                {
                    workflows.RegisterWorkflow<FailingWorkflow>();
                    workflows.OnLifeCycleEvent += lifeCycleEvent => SharedServiceExtensions.RecordTerminated(log, lifeCycleEvent);
                },
                services => services.AddSingleton<IWorkflowExecutionLog>(log).AddWorkflowStepMiddleware<WorkflowStepLoggingMiddleware>());

            // Act
            await host.Host.StartWorkflow(nameof(FailingWorkflow));
            await host.WaitUntilAsync(() => host.StepErrors.Count > 0 && log.GetRunning().Count == 0, "the run's end");
            await host.WaitUntilAsync(() => log.GetAll().Any(run => run.Status != WorkflowExecutionStatus.Running), "the run's record");
        }

        using var reopened = new DiagnosticsDbStore(options);
        var run = new LiteDbWorkflowExecutionLog(reopened).GetAll().Should().ContainSingle().Subject;

        // Assert
        (run.Status, run.Error, run.StepsFailed).Should().Be((WorkflowExecutionStatus.Failed, "CHANNEL_PRIVATE", 1));
        run.CompletedUtc.Should().NotBeNull();
    }

    private sealed class FailingWorkflow : IWorkflow
    {
        public string Id => nameof(FailingWorkflow);
        public int Version => 1;

        public void Build(IWorkflowBuilder<object> builder) => builder
            .UseDefaultErrorBehavior(WorkflowErrorHandling.Terminate)
            .StartWith(_ => throw new InvalidOperationException("CHANNEL_PRIVATE"));
    }
}
