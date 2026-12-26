using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Workflows.Steps;

using WorkflowCore.Interface;
using WorkflowCore.Models;

namespace MultiMessengerAnalytics.Application.Workflows;

public class MainDashboardWorkflow : IWorkflow<ScopedAppState>
{
    public const string WorkflowId = "MainDashboard";
    public string Id => WorkflowId;
    public int Version => 1;

    public void Build(IWorkflowBuilder<ScopedAppState> builder)
    {
        builder
            .UseDefaultErrorBehavior(WorkflowErrorHandling.Terminate)
            .StartWith<MyUserInfoStep>().WithAppState()
            .Output(data => data.User, step => step.User)
            .ThenRefresh(StateTopic.Session)
            .Then<MyConversationsStep>().WithAppState()
            .Output(data => data.Chats, step => step.Chats)
            .Output(data => data.Dialogs, step => step.Dialogs)
            .Output(data => data.Channels, step => step.Channels)
            .Output(data => data.ConversationsFetchedAtUtc, step => step.FetchedAtUtc)
            .Output(data => data.IsConversationListLoaded, step => true)
            .ThenRefresh(StateTopic.DialogsList)
            .Then<UserPhotoStep>().WithAppState()
            .Input(step => step.User, data => data.User)
            .ThenRefresh(StateTopic.Session)
            .Then<RememberAccountStep>().WithAppState()
            .Input(step => step.User, data => data.User)
            .Then<QueueDialogScoutingStep>().WithAppState()
            .Then<PublishEventStep>()
            .Input(step => step.EventName, data => nameof(MainDashboardWorkflow))
            .Input(step => step.EventKey, data => data.CircuitId);
    }
}
