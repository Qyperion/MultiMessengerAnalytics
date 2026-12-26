using MultiMessengerAnalytics.Infrastructure.DAL.Diagnostics;

using Serilog;

using System.Globalization;

using WorkflowCore.Interface;
using WorkflowCore.Models;

namespace MultiMessengerAnalytics.Application.Workflows.Middlewares;

public class WorkflowStepLoggingMiddleware(IWorkflowExecutionLog executionLog) : IWorkflowStepMiddleware
{
    public async Task<ExecutionResult> HandleAsync(
        IStepExecutionContext context,
        IStepBody body,
        WorkflowStepDelegate next)
    {
        var instanceId = context.Workflow.Id;
        var workflowName = context.Workflow.WorkflowDefinitionId;
        var stepName = context.Step.Name ?? string.Create(CultureInfo.InvariantCulture, $"<unknown> - {context.Step.Id}");

        // Record the start lazily on the first step — the instance id is null during PreWorkflow middleware.
        if (!executionLog.IsRunning(instanceId))
        {
            executionLog.EnsureStarted(
                instanceId,
                workflowName,
                context.Workflow.Version,
                (context.Workflow.Data as IAppStateData)?.AppState.SessionId,
                WorkflowParameterSummarizer.Summarize(context.Workflow.Data));
        }

        executionLog.RecordStepStarted(instanceId, stepName);

        try
        {
            Log.Debug("Workflow '{WorkflowName}': starting step '{StepName}'", workflowName, stepName);
            var executionResult = await next().ConfigureAwait(false);
            Log.Debug("Workflow '{WorkflowName}': step '{StepName}' succeeded!", workflowName, stepName);

            executionLog.RecordStepCompleted(instanceId, stepName);
            return executionResult;
        }
        catch (Exception e)
        {
            executionLog.RecordStepFailed(instanceId, stepName, e.Message);
            Log.Error(e, "Workflow '{WorkflowName}': step '{StepName}' failed!", workflowName, stepName);
            throw;
        }
    }
}
