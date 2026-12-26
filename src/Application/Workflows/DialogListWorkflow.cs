using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Workflows.Steps;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

using WorkflowCore.Interface;

namespace MultiMessengerAnalytics.Application.Workflows;

public class DialogListWorkflow : IWorkflow<ScopedAppState>
{
    public const string WorkflowId = "DialogList";
    public string Id => WorkflowId;
    public int Version => 1;

    public void Build(IWorkflowBuilder<ScopedAppState> builder)
    {
        builder
            .WaitFor(nameof(MainDashboardWorkflow), data => data.CircuitId, data => data.CreationTime)
            .ForEach(data => data.Dialogs)
            .Do(loop =>
                loop
                    .StartWith<GenerateUserAvatarStep>()
                    .Input(step => step.User, (data, context) => ((DtoDialog)context.Item).Recipient))
            .ThenRefresh(StateTopic.DialogsList)
            // Counts (main DC) and photos (Media DC) run in parallel: different DCs have separate rate limits.
            .While(data => data.DialogScoutingQueue.Count > 0)
            .Do(loop =>
                loop
                    .StartWith<BatchDialogScoutingStep>().WithAppState())
            .ThenRefresh(StateTopic.Scouting);
    }
}
