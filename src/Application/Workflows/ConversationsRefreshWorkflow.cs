using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Workflows.Steps;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

using WorkflowCore.Interface;
using WorkflowCore.Models;

namespace MultiMessengerAnalytics.Application.Workflows;

/// <summary>Re-runs only the scouts this circuit already started, shorter lists first so the Groups and Channels pages
/// are not held behind the private list.</summary>
public class ConversationsRefreshWorkflow : IWorkflow<ScopedAppState>
{
    public const string WorkflowId = "ConversationsRefresh";
    public string Id => WorkflowId;
    public int Version => 1;

    private const StateTopic ListAndScouting = StateTopic.DialogsList | StateTopic.Scouting;

    public void Build(IWorkflowBuilder<ScopedAppState> builder)
    {
        builder
            .StartWith<RefreshConversationsStep>().WithAppState()
            .ThenRefresh(ListAndScouting)
            .ForEach(data => data.Dialogs)
            .Do(loop =>
                loop
                    .StartWith<GenerateUserAvatarStep>()
                    .Input(step => step.User, (data, context) => ((DtoDialog)context.Item).Recipient))
            .Then<QueueDialogScoutingStep>().WithAppState()
            .ThenRefresh(ListAndScouting)
            .If(data => data.IsWorkflowStarted(ChannelListWorkflow.WorkflowId))
            .Do(channels => channels.StartWith<BatchChannelScoutingStep>().WithAppState())
            .If(data => data.IsWorkflowStarted(GroupListWorkflow.WorkflowId))
            .Do(groups => groups.StartWith<BatchGroupScoutingStep>().WithAppState())
            .If(data => data.IsWorkflowStarted(DialogListWorkflow.WorkflowId))
            .Do(dialogs => dialogs.StartWith<BatchDialogScoutingStep>().WithAppState())
            .Then(CompleteRefresh);
    }

    private static ExecutionResult CompleteRefresh(IStepExecutionContext context)
    {
        var appState = (ScopedAppState)context.Workflow.Data;
        appState.IsRefreshingConversations = false;
        appState.Notifier.StateHasChangedSafe(ListAndScouting);
        return ExecutionResult.Next();
    }
}
