using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

using WorkflowCore.Interface;
using WorkflowCore.Models;

namespace MultiMessengerAnalytics.Application.Workflows.Steps;

public class SaveMessagesManifestStep : StepBodyAsync, IAppStateStep
{
    public ScopedAppState AppState { get; set; } = default!;
    public ConversationDescriptor Conversation { get; set; } = default!;

    public override async Task<ExecutionResult> RunAsync(IStepExecutionContext context)
    {
        await MessageCacheStores.SaveManifestAsync(AppState, Conversation).ConfigureAwait(false);
        return ExecutionResult.Next();
    }
}
