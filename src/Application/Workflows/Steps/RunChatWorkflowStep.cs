using MultiMessengerAnalytics.Application.Models.Global;

using WorkflowCore.Interface;
using WorkflowCore.Models;

namespace MultiMessengerAnalytics.Application.Workflows.Steps;

/// <summary>Turns the child's termination into a recorded outcome, never into an exception: in the run's own workflow
/// WorkflowCore would repeat the step without end. Holds one workflow-pool slot while the child runs.</summary>
public class RunChatWorkflowStep(IWorkflowHost host, IPersistenceProvider persistence) : StepBodyAsync
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(100);

    public GlobalLoadingRun Run { get; set; } = default!;

    public override async Task<ExecutionResult> RunAsync(IStepExecutionContext context)
    {
        var childWorkflowId = await host.StartWorkflow(GlobalChatWorkflow.WorkflowId, Run).ConfigureAwait(false);

        WorkflowInstance child;
        do
        {
            await Task.Delay(PollInterval, context.CancellationToken).ConfigureAwait(false);
            child = await persistence.GetWorkflowInstance(childWorkflowId, context.CancellationToken).ConfigureAwait(false);
        }
        while (child.Status == WorkflowStatus.Runnable);

        if (child.Status != WorkflowStatus.Complete && Run.CurrentOutcome is null)
        {
            Run.CurrentOutcome = GlobalChatOutcome.Failed(
                Run.Selections[Run.CurrentIndex], Run.CurrentConversation,
                Run.CurrentFailureReason ?? GlobalChatOutcomeReasons.LoadFailed);
        }

        return ExecutionResult.Next();
    }
}
