using Serilog;

using WorkflowCore.Interface;
using WorkflowCore.Models;

namespace MultiMessengerAnalytics.Application.Workflows.Middlewares;

public class WorkflowLoggingPreMiddleware : IWorkflowMiddleware
{
    public WorkflowMiddlewarePhase Phase => WorkflowMiddlewarePhase.PreWorkflow;

    public async Task HandleAsync(WorkflowInstance workflow, WorkflowDelegate next)
    {
        Log.Information("Workflow '{WorkflowDefinitionId}' started", workflow.WorkflowDefinitionId);
        await next().ConfigureAwait(false);
    }
}
