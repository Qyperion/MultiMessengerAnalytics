using MultiMessengerAnalytics.Application.Workflows.Steps;

using Serilog;

using WorkflowCore.Interface;
using WorkflowCore.Models;

namespace MultiMessengerAnalytics.Application.Workflows.Middlewares;

public class WorkflowStepCachingMiddleware : IWorkflowStepMiddleware
{
    public async Task<ExecutionResult> HandleAsync(
        IStepExecutionContext context,
        IStepBody body,
        WorkflowStepDelegate next)
    {
        var cacheService = (context.Workflow.Data as IAppStateData)?.AppState.Services.CacheService;
        if (cacheService is null || body is not ICacheableStepBody cacheableStepBody || !cacheableStepBody.ShouldBeCached())
            return await next().ConfigureAwait(false);

        var workflowName = context.Workflow.WorkflowDefinitionId;
        var stepName = cacheableStepBody.GetStepName();
        var storeName = cacheableStepBody.GetStoreName();

        var (found, stepResult) = await cacheService.TryGet(stepName, storeName, context.CancellationToken).ConfigureAwait(false);
        if (found && stepResult is not null)
        {
            cacheableStepBody.SetStepResult(stepResult);
            Log.Debug("Workflow '{WorkflowName}': step '{StepName}' result was loaded from storage.", workflowName, stepName);
            return ExecutionResult.Next();
        }

        var executionResult = await next().ConfigureAwait(false);
        stepResult = cacheableStepBody.GetStepResult();
        if (stepResult is null)
        {
            Log.Debug("Workflow '{WorkflowName}': step '{StepName}' produced no result — skipping cache write.", workflowName, stepName);
            return executionResult;
        }

        await cacheService.Save(stepName, stepResult, storeName, context.CancellationToken).ConfigureAwait(false);
        Log.Debug("Workflow '{WorkflowName}': step '{StepName}' result was saved to storage.", workflowName, stepName);
        return executionResult;
    }
}
