using WorkflowCore.Interface;
using WorkflowCore.Models;

namespace MultiMessengerAnalytics.Application.Workflows.Steps;

public class PublishEventStep(IWorkflowHost host) : StepBodyAsync
{
    public string EventName { get; set; } = default!;
    public string EventKey { get; set; } = default!;

    public override async Task<ExecutionResult> RunAsync(IStepExecutionContext context)
    {
        await host.PublishEvent(EventName, EventKey, EventKey).ConfigureAwait(false);
        return ExecutionResult.Next();
    }
}
