using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Models;

using Serilog;

using WorkflowCore.Interface;
using WorkflowCore.Models;

namespace MultiMessengerAnalytics.Application.Workflows.Steps;

/// <summary>Classification spends no network call, so a re-run over hundreds of fresh chats takes seconds.</summary>
public class BeginGlobalChatStep : StepBodyAsync
{
    public GlobalLoadingRun Run { get; set; } = default!;

    public override async Task<ExecutionResult> RunAsync(IStepExecutionContext context)
    {
        Run.CurrentConversation = null;
        Run.CurrentOutcome = null;
        Run.CurrentFailureReason = null;
        Run.CurrentRoute = GlobalChatRoute.Skip;
        Run.CurrentScoutedLastMessageId = null;
        Run.CurrentScoutedLastMessageDate = null;
        Run.CurrentScoutedContentStamp = null;
        Run.CurrentPeople = GroupPeople.None;
        Run.IsCurrentUnlisted = false;

        var selection = Run.Selections[Run.CurrentIndex];
        try
        {
            await ClassifyAsync(selection, context.CancellationToken).ConfigureAwait(false);
        }
        // This step runs in the run's own workflow, where WorkflowCore would answer an exception by repeating the step
        // without end: the chat fails as its child workflow would, with the reason worded and the exception in the log.
        catch (Exception ex) when (!context.CancellationToken.IsCancellationRequested)
        {
            Log.Error(ex, "Classifying chat {ChatId} of the Global run failed", selection.Id);
            Run.CurrentRoute = GlobalChatRoute.Skip;
            Run.CurrentOutcome = GlobalChatOutcome.Failed(selection, Run.CurrentConversation, LoadFailureReason.Of(ex));
        }

        // A non-Skip route implies a stored CurrentConversation. A chat page's load may own the chunk scratch; sharing it
        // would interleave two writers over one list.
        if (Run.CurrentRoute != GlobalChatRoute.Skip
            && !Run.AppState.Residency.TryClaimMessageChunks(Run.CurrentConversation!.ResidencyKey))
        {
            Run.CurrentOutcome = GlobalChatOutcome.Failed(
                selection, Run.CurrentConversation, GlobalChatOutcomeReasons.BeingLoadedElsewhere);
            Run.CurrentConversation = null;
            Run.CurrentRoute = GlobalChatRoute.Skip;
        }

        if (Run.CurrentRoute != GlobalChatRoute.Skip)
        {
            Run.AppState.Notifier.StateHasChangedSafe(StateTopic.GlobalLoading);
        }
        else
        {
            Run.Progress.NotifyThrottled(Run.AppState.Notifier);
        }

        return ExecutionResult.Next();
    }

    private async Task ClassifyAsync(GlobalChatSelection selection, CancellationToken cancellationToken)
    {
        if (selection.Kind == ConversationKind.Channel)
        {
            Run.CurrentOutcome = GlobalChatOutcome.Failed(selection, null, GlobalChatOutcomeReasons.ChannelOutOfScope);
            return;
        }

        var conversation = Run.AppState.AllConversations
            .FirstOrDefault(c => c.Kind == selection.Kind && c.Id == selection.Id);
        if (conversation is null)
        {
            await ClassifyUnlistedAsync(selection, cancellationToken).ConfigureAwait(false);
            return;
        }

        Run.CurrentConversation = conversation;
        // Captured before the count probe moves the cursor: the summary must carry what the staleness check compared.
        Run.CurrentScoutedLastMessageId = conversation.LastMessageId;
        Run.CurrentScoutedLastMessageDate = Run.AppState.ToDisplayTime(conversation.LastMessageDate);
        Run.CurrentScoutedContentStamp = conversation.ContentStamp;
        Run.Progress.BeginChat(Run.CurrentIndex);

        var kind = selection.Kind.ToDialogKind();
        var stored = await Run.SummaryStore.Get(kind, conversation.Id.Id, cancellationToken).ConfigureAwait(false);
        var empty = stored is null ? await Run.SummaryStore.GetEmptyMark(kind, conversation.Id.Id, cancellationToken).ConfigureAwait(false) : null;
        Run.CurrentRoute = RouteFor(
            Run, stored, empty, Run.CurrentScoutedLastMessageId, Run.CurrentScoutedLastMessageDate, Run.CurrentScoutedContentStamp);
        if (Run.CurrentRoute != GlobalChatRoute.Skip)
            return;

        Run.CurrentOutcome = empty?.HoldsFor(
            Run.Basis.ZonesKey, Run.CurrentScoutedLastMessageId, Run.CurrentScoutedLastMessageDate, Run.CurrentScoutedContentStamp) == true
            ? GlobalChatOutcome.For(selection, conversation, GlobalChatResult.Empty)
            : GlobalChatOutcome.For(
                selection, conversation, GlobalChatResult.Skipped, stored is null ? GlobalChatOutcomeReasons.NoSummaryToRecompute : null);
    }

    /// <summary>What is on this computer is all there is of a chat the lists hold no more: its summary is counted again from
    /// the messages kept, and dropped once they are not, as nothing could bring it up to date.</summary>
    private async Task ClassifyUnlistedAsync(GlobalChatSelection selection, CancellationToken cancellationToken)
    {
        var kind = selection.Kind.ToDialogKind();
        // Until the lists are read, a chat they lack may still be the account's.
        if (!Run.AppState.IsConversationListLoaded
            || await Run.SummaryStore.Get(kind, selection.Id.Id, cancellationToken).ConfigureAwait(false) is not { } stored)
        {
            Run.CurrentOutcome = GlobalChatOutcome.Failed(selection, null, GlobalChatOutcomeReasons.NotInConversationLists);
            return;
        }

        Run.Progress.BeginChat(Run.CurrentIndex);
        var isStale = RouteFor(Run, stored, empty: null, scoutedLastMessageId: null, scoutedLastMessageDate: null, scoutedContentStamp: null)
            != GlobalChatRoute.Skip;
        var keptMessages = isStale
            ? await MessageCacheStores.KeptWholeAsync(Run.AppState, selection.Kind, selection.Id, cancellationToken).ConfigureAwait(false)
            : null;
        var conversation = UnlistedConversation.Of(stored.Summary, keptMessages);
        if (!isStale)
        {
            Run.CurrentOutcome = GlobalChatOutcome.For(selection, conversation, GlobalChatResult.Skipped);
            return;
        }

        if (keptMessages is null)
        {
            await Run.SummaryStore.Remove(kind, selection.Id.Id, cancellationToken).ConfigureAwait(false);
            Run.CurrentOutcome = GlobalChatOutcome.For(
                selection, conversation, GlobalChatResult.Removed, GlobalChatOutcomeReasons.NothingKeptToRecompute);
            return;
        }

        Run.CurrentConversation = conversation;
        Run.CurrentPeople = UnlistedConversation.PeopleOf(stored.Summary);
        Run.IsCurrentUnlisted = true;
        Run.CurrentRoute = GlobalChatRoute.Recompute;
    }

    /// <summary>Also drives WeighGlobalDownloadsStep, so the ETA weights follow the routes the run takes.</summary>
    /// <param name="empty">Read only for a chat without a summary.</param>
    internal static GlobalChatRoute RouteFor(
        GlobalLoadingRun run, StoredChatSummary? stored, EmptyChatMark? empty,
        string? scoutedLastMessageId, DateTime? scoutedLastMessageDate, string? scoutedContentStamp)
    {
        // A chat a run found empty is read again only once the list shows a newer message or other content.
        if (stored is null)
            return run.RecomputeOnly
                || empty?.HoldsFor(run.Basis.ZonesKey, scoutedLastMessageId, scoutedLastMessageDate, scoutedContentStamp) == true
                ? GlobalChatRoute.Skip
                : GlobalChatRoute.Download;

        // Scout-blind on purpose: the summary's LastMessageId does not move, so a later regular run still downloads.
        var staleness = ChatSummaryStaleness.Classify(
            stored.Summary,
            run.Basis,
            run.RecomputeOnly ? null : scoutedLastMessageId,
            run.RecomputeOnly ? null : scoutedLastMessageDate,
            run.RecomputeOnly ? null : scoutedContentStamp);

        return staleness switch
        {
            SummaryStaleness.NeedsRecompute => GlobalChatRoute.Recompute,
            SummaryStaleness.NeedsDownload => GlobalChatRoute.Download,
            _ => GlobalChatRoute.Skip,
        };
    }
}
