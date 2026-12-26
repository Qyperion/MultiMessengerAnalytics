using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Workflows.Steps;

using WorkflowCore.Interface;
using WorkflowCore.Models;

namespace MultiMessengerAnalytics.Application.Workflows.Middlewares;

/// <summary>WorkflowCore marks the workflow Terminated before raising <c>OnStepError</c>, so a reason from that event can
/// arrive after <c>RunChatWorkflowStep</c>'s poll recorded the outcome; here it precedes termination.</summary>
public class WorkflowFailureReasonMiddleware : IWorkflowStepMiddleware
{
    public async Task<ExecutionResult> HandleAsync(
        IStepExecutionContext context,
        IStepBody body,
        WorkflowStepDelegate next)
    {
        try
        {
            return await next().ConfigureAwait(false);
        }
        // Nothing failed: the workflow's own check of the stop, which follows each such step, ends the chat unfinished.
        catch (LoadStoppedException)
        {
            return ExecutionResult.Next();
        }
        // A stopping host cancels its steps: nothing failed.
        catch (Exception exception) when (!context.CancellationToken.IsCancellationRequested)
        {
            HandOver(context.Workflow, exception);
            throw;
        }
    }

    private static void HandOver(WorkflowInstance workflow, Exception exception)
    {
        // Before the reason, so the page that redraws for it already leads to sign-in.
        if (workflow.Data is IAppStateData { AppState: var session } && LoadFailureReason.SessionEndIn(exception) is not null)
            session.Services.SessionEnded = true;

        switch (workflow)
        {
            case { WorkflowDefinitionId: GlobalChatWorkflow.WorkflowId, Data: GlobalLoadingRun run }:
                run.CurrentFailureReason = LoadFailureReason.Of(exception);
                break;
            case { WorkflowDefinitionId: DialogLoadingWorkflow.WorkflowId, Data: DialogLoadingRun run }:
                run.Fail(LoadFailureReason.Of(exception));
                break;
            case { WorkflowDefinitionId: MainDashboardWorkflow.WorkflowId, Data: ScopedAppState appState }:
                appState.DashboardFailure = LoadFailureReason.Of(exception);
                appState.ForgetWorkflowStarted(MainDashboardWorkflow.WorkflowId);
                appState.Notifier.StateHasChangedSafe(StateTopic.Session | StateTopic.DialogsList);
                break;
        }
    }
}
