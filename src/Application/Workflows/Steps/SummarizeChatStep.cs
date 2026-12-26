using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Models;

using System.Globalization;

using WorkflowCore.Interface;
using WorkflowCore.Models;

namespace MultiMessengerAnalytics.Application.Workflows.Steps;

/// <summary>Never publishes into Residency: open dialog pages and the eviction must not see global work.</summary>
public class SummarizeChatStep(TimeProvider? clock = null) : StepBodyAsync
{
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;

    public GlobalLoadingRun Run { get; set; } = default!;

    public override async Task<ExecutionResult> RunAsync(IStepExecutionContext context)
    {
        var token = context.CancellationToken;
        // Reached only after BeginGlobalChatStep stored CurrentConversation.
        var conversation = Run.CurrentConversation!;
        var zones = Run.Zones;

        var kind = conversation.Kind.ToDialogKind();
        var chunks = Run.AppState.Residency.GetMessageChunks(conversation.ResidencyKey);
        var messages = MessageAssembly.Assemble(chunks ?? [], zones);
        if (!DialogAnalysisResult.HasAnalyzableMessages(messages))
        {
            await MarkEmptyAsync(conversation, messages, token).ConfigureAwait(false);
            return ExecutionResult.Next();
        }

        var summary = await Task.Run(() =>
        {
            var summarized = ConversationParticipants.Summarize(
                Run.AppState, conversation, Run.CurrentPeople, messages, Run.AppState.AnalysisConfigurationOf(conversation, Run.Configuration), zones, token);
            var built = summarized with { ZonesKey = Run.Basis.ZonesKey };
            // A chat that lists nothing of its own carries what its provider gives such a chat, which a later version may
            // widen: its summary keeps no list, so the merge reads the provider's at the time.
            return conversation.Data is null ? built with { KnownData = null } : built;
        }, token).ConfigureAwait(false);

        // A download stamps the newest cursor it saw and the scouted content (else a chat ending in unmapped service events,
        // or one the list caught up with only through the count probe, re-flags as stale); a recompute saw neither new
        // messages nor other content, so it keeps the previous stamps, the date told in the zones of this run.
        if (Run.CurrentRoute == GlobalChatRoute.Download)
        {
            summary = summary with
            {
                LastMessageId = NewestCursor(Run.CurrentScoutedLastMessageId, conversation.LastMessageId) ?? summary.LastMessageId,
                CoveredLastMessageDate = Run.CurrentScoutedLastMessageDate > summary.LastMessageDate
                    ? Run.CurrentScoutedLastMessageDate.Value
                    : summary.LastMessageDate,
                ContentStamp = Run.CurrentScoutedContentStamp,
            };
        }
        else if (await Run.SummaryStore.Get(conversation.Kind.ToDialogKind(), conversation.Id, token).ConfigureAwait(false) is { } previous)
        {
            summary = summary with
            {
                LastMessageId = previous.Summary.LastMessageId,
                CoveredLastMessageDate = CoveredDateInRunZones(previous.Summary, messages),
                ContentStamp = previous.Summary.ContentStamp,
            };
        }

        if (!await Run.SummaryStore.Upsert(summary, _clock.GetUtcNow().UtcDateTime, token).ConfigureAwait(false))
        {
            Run.CurrentOutcome = NotSaved(conversation);
            return ExecutionResult.Next();
        }

        await DropOutlivedAsync(kind, conversation, token).ConfigureAwait(false);
        Run.CurrentOutcome = GlobalChatOutcome.For(Run.Selections[Run.CurrentIndex], conversation, GlobalChatResult.Summarized);
        return ExecutionResult.Next();
    }

    private async Task DropOutlivedAsync(DialogKind kind, ConversationDescriptor conversation, CancellationToken token)
    {
        await Run.SummaryStore.ForgetEmpty(kind, conversation.Id, token).ConfigureAwait(false);

        // The merge reads every stored summary: the one of the group's former id would count its early messages twice.
        if (conversation.FormerId is { } formerId)
            await Run.SummaryStore.Remove(kind, formerId, token).ConfigureAwait(false);
    }

    // The stored date is a wall clock of the zones it was summarized in; the scout has the same moment in this run's zones
    // only while the message is the same. No scout sees a chat out of the lists: its own message has the moment.
    private DateTime? CoveredDateInRunZones(ChatSummary previous, IReadOnlyList<Message> messages)
    {
        if (string.Equals(previous.ZonesKey, Run.Basis.ZonesKey, StringComparison.Ordinal))
            return previous.CoveredLastMessageDate;

        var moment = Run.IsCurrentUnlisted
            ? messages.LastOrDefault(message => string.Equals(message.MessageId, previous.LastMessageId, StringComparison.Ordinal))?.Date
            : string.Equals(previous.LastMessageId, Run.CurrentScoutedLastMessageId, StringComparison.Ordinal)
                ? Run.CurrentScoutedLastMessageDate
                : null;
        return moment ?? previous.CoveredLastMessageDate;
    }

    private GlobalChatOutcome NotSaved(ConversationDescriptor conversation) =>
        GlobalChatOutcome.Failed(Run.Selections[Run.CurrentIndex], conversation, GlobalChatOutcomeReasons.NotSaved);

    private async Task MarkEmptyAsync(ConversationDescriptor conversation, IReadOnlyList<Message> messages, CancellationToken token)
    {
        var kind = conversation.Kind.ToDialogKind();
        var previous = Run.CurrentRoute == GlobalChatRoute.Download
            ? null
            : await Run.SummaryStore.Get(kind, conversation.Id, token).ConfigureAwait(false);

        // The merge reads every stored summary, and one written while the chat still had a person's message would keep it
        // among the analyzed chats.
        await Run.SummaryStore.Remove(kind, conversation.Id, token).ConfigureAwait(false);
        Run.CurrentOutcome = await Run.SummaryStore.MarkEmpty(EmptyMarkOf(conversation, messages, previous), token).ConfigureAwait(false)
            ? GlobalChatOutcome.For(Run.Selections[Run.CurrentIndex], conversation, GlobalChatResult.Empty)
            : NotSaved(conversation);
    }

    // Stamped as a summary is: a download covered what the scout saw, and the date moves on to the last line read, as the
    // count probe moves the list's; a recompute covered what the earlier summary did.
    private EmptyChatMark EmptyMarkOf(ConversationDescriptor conversation, IReadOnlyList<Message> messages, StoredChatSummary? previous)
    {
        var kind = conversation.Kind.ToDialogKind();
        if (previous is { Summary: var covered })
            return new(kind, conversation.Id, covered.LastMessageId, covered.CoveredLastMessageDate, covered.ContentStamp, covered.ZonesKey);

        DateTime? lastRead = messages.Count > 0 ? messages.Max(message => message.Date) : null;
        var lastMessageDate = Run.CurrentScoutedLastMessageDate is { } scouted && (lastRead is not { } read || scouted > read) ? scouted : lastRead;
        return new(
            kind, conversation.Id, NewestCursor(Run.CurrentScoutedLastMessageId, conversation.LastMessageId), lastMessageDate,
            Run.CurrentScoutedContentStamp, Run.Basis.ZonesKey);
    }

    /// <summary>The scout saw the raw top message, the count probe the newest mapped one, and either may be the later: a
    /// chat ending in an unmapped service event, or a list older than the chat. Ids grow with time
    /// (<see cref="ConversationProvider.IDataProvider"/>); one that is not a number leaves the scouted cursor.</summary>
    internal static string? NewestCursor(string? scouted, string? probed)
    {
        if (string.IsNullOrEmpty(probed))
            return string.IsNullOrEmpty(scouted) ? null : scouted;
        if (string.IsNullOrEmpty(scouted))
            return probed;

        return long.TryParse(scouted, NumberStyles.Integer, CultureInfo.InvariantCulture, out var scoutedId)
            && long.TryParse(probed, NumberStyles.Integer, CultureInfo.InvariantCulture, out var probedId)
            && probedId > scoutedId
                ? probed
                : scouted;
    }
}
