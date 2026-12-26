using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Workflows.Steps;

using WorkflowCore.Interface;
using WorkflowCore.Models;

namespace MultiMessengerAnalytics.Application.Workflows;

/// <summary>Strictly sequential, so at most one chat's corpus is ever in memory; a chat's failure ends only its
/// <see cref="GlobalChatWorkflow"/> child, so this run itself always completes — short of the rest of its chats when the
/// failure was the session's end.</summary>
public class GlobalLoadingWorkflow : IWorkflow<GlobalLoadingRun>
{
    public const string WorkflowId = "GlobalLoading";
    public string Id => WorkflowId;
    public int Version => 1;

    public void Build(IWorkflowBuilder<GlobalLoadingRun> builder)
    {
        builder
            .StartWith(AnnounceRun)
            .Then<WeighGlobalDownloadsStep>()
            .Input(step => step.Run, data => data)
            .While(data => data.HasPendingChats)
            .Do(loop => loop
                .StartWith<BeginGlobalChatStep>()
                .Input(step => step.Run, data => data)
                .If(data => data.CurrentRoute != GlobalChatRoute.Skip)
                .Do(chat => chat
                    .StartWith<RunChatWorkflowStep>()
                    .Input(step => step.Run, data => data))
                .Then(CompleteChat))
            .Then(FinalizeRun);
    }

    private static ExecutionResult AnnounceRun(IStepExecutionContext context)
    {
        var run = (GlobalLoadingRun)context.Workflow.Data;
        run.AppState.Notifier.StateHasChangedSafe(StateTopic.GlobalLoading);
        return ExecutionResult.Next();
    }

    private static ExecutionResult CompleteChat(IStepExecutionContext context)
    {
        var run = (GlobalLoadingRun)context.Workflow.Data;
        var conversation = run.CurrentConversation;

        if (conversation is not null && run.CurrentRoute != GlobalChatRoute.Skip)
            run.AppState.Residency.ReleaseChunks(conversation.ResidencyKey);

        // Null after cancellation leaves the chat pending for the next run; any other silent end is reported.
        var outcome = run.CurrentOutcome;
        if (outcome is null && !run.Progress.CancellationRequested && conversation is not null)
            outcome = GlobalChatOutcome.Failed(
                run.Selections[run.CurrentIndex], conversation, GlobalChatOutcomeReasons.NoOutcomeRecorded);

        if (outcome is not null)
            run.Progress.CompleteChat(run.CurrentIndex, outcome);

        run.CurrentIndex++;
        run.CurrentConversation = null;
        run.CurrentOutcome = null;
        run.CurrentPeople = GroupPeople.None;
        run.IsCurrentUnlisted = false;
        run.CurrentFailureReason = null;
        run.Progress.NotifyThrottled(run.AppState.Notifier);
        return ExecutionResult.Next();
    }

    private static ExecutionResult FinalizeRun(IStepExecutionContext context)
    {
        var run = (GlobalLoadingRun)context.Workflow.Data;
        // A run the session's end stopped short is stopped too, though no one asked.
        run.Progress.Finish(run.Progress.CancellationRequested || run.CurrentIndex < run.Selections.Count);
        run.AppState.Notifier.StateHasChangedSafe(StateTopic.GlobalLoading);
        return ExecutionResult.Next();
    }
}
