using MultiMessengerAnalytics.Infrastructure.DAL.Diagnostics;

using Serilog;

using WorkflowCore.Interface;
using WorkflowCore.Models;

namespace MultiMessengerAnalytics.Application.Workflows.Middlewares;

/// <summary>Runs only for a workflow that completes: one its step's error ended is recorded on its life-cycle event.</summary>
public class WorkflowLoggingPostMiddleware(IWorkflowExecutionLog executionLog) : IWorkflowMiddleware
{
    public WorkflowMiddlewarePhase Phase => WorkflowMiddlewarePhase.PostWorkflow;

    public async Task HandleAsync(WorkflowInstance workflow, WorkflowDelegate next)
    {
        await next().ConfigureAwait(false);

        executionLog.RecordCompleted(workflow.Id, workflow.WorkflowDefinitionId, workflow.Version, success: true);

        // CreateTime is UTC; the span deliberately includes queueing and flood-wait backoff.
        Log.Information("Workflow '{WorkflowDefinitionId}' finished in {Elapsed:0.0}s",
            workflow.WorkflowDefinitionId, (DateTime.UtcNow - workflow.CreateTime).TotalSeconds);
    }
}
