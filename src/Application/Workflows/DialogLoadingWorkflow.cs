using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Workflows.Steps;
using MultiMessengerAnalytics.ConversationProvider;

using WorkflowCore.Interface;
using WorkflowCore.Models;

namespace MultiMessengerAnalytics.Application.Workflows;

public class DialogLoadingWorkflow : IWorkflow<DialogLoadingRun>
{
    public const string WorkflowId = "DialogLoading";
    public string Id => WorkflowId;
    public int Version => 1;
    public const int MessageChunkSize = ProviderLimits.MessagePageSize;

    /// <summary>The pages that hold this many messages: every page before the last is full.</summary>
    public static int ChunksOf(int messages) => (messages + MessageChunkSize - 1) / MessageChunkSize;

    // A global run or an earlier open still holds the scratch; once released, this load reads the cache it just filled.
    private static readonly TimeSpan ScratchRetryInterval = TimeSpan.FromSeconds(1);

    public void Build(IWorkflowBuilder<DialogLoadingRun> builder)
    {
        builder
            .UseDefaultErrorBehavior(WorkflowErrorHandling.Terminate)
            .WaitFor(nameof(MainDashboardWorkflow), data => data.AppState.CircuitId, data => data.AppState.CreationTime)
            .Then(ClaimMessageChunks)
            .Then<GenerateUserAvatarStep>()
            .Input(step => step.User, data => data.Conversation.Recipient)
            .ThenRefresh(StateTopic.DialogLoading)
            .Then<UserPhotoStep>().WithAppState()
            .Input(step => step.User, data => data.Conversation.Recipient)
            .ThenRefresh(StateTopic.DialogLoading)
            .Then<MessageCountStep>().WithAppState()
            .Input(step => step.Conversation, data => data.Conversation)
            .ThenRefresh(StateTopic.DialogLoading)
            .Then<ComputeExpectedChunksStep>().WithAppState()
            .Input(step => step.Conversation, data => data.Conversation)
            .While(data => data.AppState.Residency.GetLoadedChunkCount(data.ResidencyKey) < data.AppState.Residency.GetExpectedChunkCount(data.ResidencyKey))
            .Do(loop =>
                loop
                    .StartWith<UserMessagesStep>().WithAppState()
                    .Input(step => step.ChunkIndex, data => data.AppState.Residency.GetLoadedChunkCount(data.ResidencyKey))
                    .Input(step => step.Conversation, data => data.Conversation)
                    .ThenRefresh(StateTopic.DialogLoading))
            .Then<DownloadNewMessagesStep>().WithAppState()
            .Input(step => step.Conversation, data => data.Conversation)
            .ThenRefresh(StateTopic.DialogLoading)
            .Then<FetchReactionIdentitiesStep>().WithAppState()
            .Input(step => step.Conversation, data => data.Conversation)
            .ThenRefresh(StateTopic.DialogLoading)
            .Then<RefreshPostCountersStep>().WithAppState()
            .Input(step => step.Conversation, data => data.Conversation)
            .ThenRefresh(StateTopic.DialogLoading)
            // Before the messages are assembled: a time zone saved while the messenger is asked would outdate them.
            .Then<ChatUsersStep>().WithAppState()
            .Input(step => step.Conversation, data => data.Conversation)
            .Output(data => data.People, step => step.People)
            .Then<PeopleOutsideRosterStep>().WithAppState()
            .Input(step => step.AsksForPeopleOfEvents, data => true)
            .Input(step => step.Conversation, data => data.Conversation)
            .Input(step => step.People, data => data.People)
            .Output(data => data.People, step => step.People)
            .Then(AssembleMessages)
            .ThenRefresh(StateTopic.DialogLoading)
            // Before the analysis: chunks outweigh the corpus they produced (~541 B a message against ~400), so keeping them
            // doubles its live set.
            .Then(ReleaseMessageChunks)
            .Then<CalculateStatisticsStep>()
            .Input(step => step.Run, data => data)
            .ThenRefresh(StateTopic.DialogLoading)
            .Then(RegisterLoadedDialog)
            // A load that ended without a result is asked for again by the page that waits for it.
            .ThenRefresh(StateTopic.DialogLoading);
    }

    private static ExecutionResult ClaimMessageChunks(IStepExecutionContext context)
    {
        var run = (DialogLoadingRun)context.Workflow.Data;
        if (run.AppState.Residency.TryClaimMessageChunks(run.ResidencyKey))
        {
            run.HoldsMessageChunks = true;
            // The load this one waited for may have failed and taken the marker with it.
            run.AppState.Residency.MarkLoadStarted(run.ResidencyKey);
            return ExecutionResult.Next();
        }

        run.AppState.Notifier.StateHasChangedSafe(StateTopic.DialogLoading);
        return ExecutionResult.Sleep(ScratchRetryInterval, null);
    }

    private static ExecutionResult AssembleMessages(IStepExecutionContext context)
    {
        var run = (DialogLoadingRun)context.Workflow.Data;
        // Provider timestamps are UTC; the domain sees them projected once into the user's zones (UTC when none is set).
        run.Zones = run.AppState.ZoneTimeline;
        run.Messages = MessageAssembly.Assemble(run.AppState.Residency.GetMessageChunks(run.ResidencyKey) ?? [], run.Zones);
        run.AppState.Residency.MarkMessagesAssembled(run.ResidencyKey);
        return ExecutionResult.Next();
    }

    private static ExecutionResult ReleaseMessageChunks(IStepExecutionContext context)
    {
        var run = (DialogLoadingRun)context.Workflow.Data;
        run.AppState.Residency.ReleaseChunks(run.ResidencyKey);
        run.HoldsMessageChunks = false;
        return ExecutionResult.Next();
    }

    // Last on purpose: eviction drops statistics.
    private static ExecutionResult RegisterLoadedDialog(IStepExecutionContext context)
    {
        var run = (DialogLoadingRun)context.Workflow.Data;
        // The run's own cursor: a list refresh may have moved the list's past what this run downloaded.
        var cursor = new LoadedCursor(run.Conversation.MessagesCount, run.Conversation.LastMessageId);
        run.AppState.Residency.RegisterLoadedDialogAndEvict(run.ResidencyKey, cursor);
        return ExecutionResult.Next();
    }
}
