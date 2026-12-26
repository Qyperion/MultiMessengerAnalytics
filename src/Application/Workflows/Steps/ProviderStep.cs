using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.ConversationProvider;

using WorkflowCore.Interface;
using WorkflowCore.Models;

namespace MultiMessengerAnalytics.Application.Workflows.Steps;

/// <summary>A step that asks the session's provider; without one it moves on doing nothing. Each pause the messenger asks
/// for while it runs reaches the page of its load, when its workflow's Data shows one (<see cref="IShowsProviderWaits"/>).</summary>
public abstract class ProviderStep : StepBodyAsync, IAppStateStep
{
    public ScopedAppState AppState { get; set; } = default!;

    public sealed override async Task<ExecutionResult> RunAsync(IStepExecutionContext context)
    {
        if (AppState.Services.DataProvider is not { } provider)
            return ExecutionResult.Next();

        using (WorkflowRetryHelper.ShowWaitsTo(context.Workflow.Data as IShowsProviderWaits))
            return await RunAsync(provider, context).ConfigureAwait(false);
    }

    protected abstract Task<ExecutionResult> RunAsync(IDataProvider provider, IStepExecutionContext context);
}
