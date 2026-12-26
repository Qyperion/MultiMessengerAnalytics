using MultiMessengerAnalytics.Application.Models.Circuit;

using WorkflowCore.Interface;
using WorkflowCore.Models;

namespace MultiMessengerAnalytics.Application.Workflows.Steps;

public class QueueDialogScoutingStep : StepBodyAsync, IAppStateStep
{
    public ScopedAppState AppState { get; set; } = default!;

    public override Task<ExecutionResult> RunAsync(IStepExecutionContext context)
    {
        lock (AppState.Lock)
        {
            // Rebuilt, not appended to: a refresh can run before the first scout ever drained the queue.
            AppState.LoadedPhotoDialogIds.Clear();
            AppState.FailedPhotoDialogIds.Clear();
            AppState.DialogScoutingQueue.Clear();
            foreach (var dialog in AppState.Dialogs)
                AppState.DialogScoutingQueue.AddLast(dialog);
        }

        return Task.FromResult(ExecutionResult.Next());
    }
}
