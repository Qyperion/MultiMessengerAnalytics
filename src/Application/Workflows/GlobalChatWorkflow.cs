using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Workflows.Steps;

using WorkflowCore.Interface;
using WorkflowCore.Models;

namespace MultiMessengerAnalytics.Application.Workflows;

/// <summary>A separate workflow only as the per-chat failure boundary: a saga inside the parent's loop would not do, as
/// WorkflowCore's compensation walk fails every ancestor scope, killing the loop itself.</summary>
public class GlobalChatWorkflow : IWorkflow<GlobalLoadingRun>
{
    public const string WorkflowId = "GlobalChatLoading";
    public string Id => WorkflowId;
    public int Version => 1;

    public void Build(IWorkflowBuilder<GlobalLoadingRun> builder)
    {
        builder
            .UseDefaultErrorBehavior(WorkflowErrorHandling.Terminate)
            .StartWith(context => ExecutionResult.Next())
            .If(data => data.CurrentRoute == GlobalChatRoute.Download)
            .Do(download => download
                .StartWith<MessageCountStep>().WithAppState()
                .Input(step => step.Conversation, data => data.CurrentConversation))
            .Then<ComputeExpectedChunksStep>().WithAppState()
            .Input(step => step.Conversation, data => data.CurrentConversation)
            // Neither the list nor the cache tells how long the chat is: taken for an empty one, it would lose its summary.
            .If(data => data.CurrentConversation!.MessagesCount == null
                && data.AppState.Residency.GetExpectedChunkCount(data.CurrentResidencyKey!) == 0)
            .Do(count => count
                .StartWith<MessageCountStep>().WithAppState()
                .Input(step => step.Conversation, data => data.CurrentConversation)
                .Then<ComputeExpectedChunksStep>().WithAppState()
                .Input(step => step.Conversation, data => data.CurrentConversation))
            .While(data => !data.Progress.CancellationRequested
                && data.AppState.Residency.GetLoadedChunkCount(data.CurrentResidencyKey!)
                    < data.AppState.Residency.GetExpectedChunkCount(data.CurrentResidencyKey!))
            .Do(chunkLoop => chunkLoop
                .StartWith<UserMessagesStep>().WithAppState()
                .Input(step => step.ChunkIndex, data => data.AppState.Residency.GetLoadedChunkCount(data.CurrentResidencyKey!))
                .Input(step => step.Conversation, data => data.CurrentConversation)
                .Then(PublishChunkProgress))
            // A chat whose cache was of another schema came from the network just now; for one read from the cache
            // this writes the same numbers again.
            .If(data => data.CurrentRoute == GlobalChatRoute.Recompute && !data.Progress.CancellationRequested)
            .Do(recompute => recompute
                .StartWith<SaveMessagesManifestStep>().WithAppState()
                .Input(step => step.Conversation, data => data.CurrentConversation))
            .If(data => data.CurrentRoute == GlobalChatRoute.Download && !data.Progress.CancellationRequested)
            .Do(delta => delta
                .StartWith(context => EnterStage(context, GlobalChatStage.DownloadingNew))
                .Then<DownloadNewMessagesStep>().WithAppState()
                .Input(step => step.Conversation, data => data.CurrentConversation)
                .Then<FetchReactionIdentitiesStep>().WithAppState()
                .Input(step => step.Conversation, data => data.CurrentConversation)
                .Input(step => step.GlobalRunProgress, data => data.Progress))
            .If(data => !data.Progress.CancellationRequested)
            .Do(analyze => analyze
                .StartWith(context => EnterStage(context, GlobalChatStage.Summarizing))
                .If(data => !data.IsCurrentUnlisted)
                .Do(people => people
                    .StartWith<ChatUsersStep>().WithAppState()
                    .Input(step => step.Conversation, data => data.CurrentConversation)
                    .Output(data => data.CurrentPeople, step => step.People)
                    .Then<PeopleOutsideRosterStep>().WithAppState()
                    .Input(step => step.Conversation, data => data.CurrentConversation)
                    .Input(step => step.People, data => data.CurrentPeople)
                    .Output(data => data.CurrentPeople, step => step.People))
                // A stop leaves the steps above without the people they ask for.
                .If(data => !data.Progress.CancellationRequested)
                .Do(summarize => summarize
                    .StartWith<SummarizeChatStep>()
                    .Input(step => step.Run, data => data)));
    }

    private static ExecutionResult PublishChunkProgress(IStepExecutionContext context)
    {
        var run = (GlobalLoadingRun)context.Workflow.Data;
        var residencyKey = run.CurrentResidencyKey!;
        run.Progress.UpdateChunkProgress(
            run.AppState.Residency.GetLoadedChunkCount(residencyKey),
            run.AppState.Residency.GetExpectedChunkCount(residencyKey));
        run.Progress.NotifyThrottled(run.AppState.Notifier);
        return ExecutionResult.Next();
    }

    // Unthrottled: a swallowed notice would leave a stale stage on screen for the whole of a long summarize.
    private static ExecutionResult EnterStage(IStepExecutionContext context, GlobalChatStage stage)
    {
        var run = (GlobalLoadingRun)context.Workflow.Data;
        run.Progress.EnterStage(stage);
        run.AppState.Notifier.StateHasChangedSafe(StateTopic.GlobalLoading);
        return ExecutionResult.Next();
    }
}
