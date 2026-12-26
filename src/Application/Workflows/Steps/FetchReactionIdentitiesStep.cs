using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;

using Serilog;

using WorkflowCore.Interface;
using WorkflowCore.Models;

namespace MultiMessengerAnalytics.Application.Workflows.Steps;

/// <summary>One rate-limited call per reacted message not yet attributed; inline <c>recent_reactions</c> cost none, and
/// enriched chunks are re-persisted so a later load makes no calls.</summary>
public class FetchReactionIdentitiesStep : ProviderStep
{
    // A runaway backstop, not a routine limit; messages past it stay unattributed.
    public const int MaxReactionListCallsPerLoad = 2000;

    public ConversationDescriptor Conversation { get; set; } = default!;

    /// <summary>The object, not its flag: WorkflowCore evaluates inputs once, and Stop must be read live.</summary>
    public GlobalLoadingProgress? GlobalRunProgress { get; set; }

    protected override async Task<ExecutionResult> RunAsync(IDataProvider provider, IStepExecutionContext context)
    {
        if (Conversation.Kind != ConversationKind.Group
            || !AppState.Services.Has(ProviderCapabilities.ReactorLookup)
            || !AppState.Settings.HasFlag(UserSettings.FetchReactionIdentities))
            return ExecutionResult.Next();

        var chunks = AppState.Residency.GetMessageChunks(Conversation.ResidencyKey);
        if (chunks is null)
            return ExecutionResult.Next();

        var (tally, modifiedChunks) = await AttributeAsync(provider, chunks, context.CancellationToken).ConfigureAwait(false);
        await MessageCacheStores.SaveChunksAsync(AppState, Conversation, chunks, modifiedChunks, context.CancellationToken).ConfigureAwait(false);
        LogTally(tally);
        return ExecutionResult.Next();
    }

    private readonly record struct ReactorFetchTally(int CallsMade, int SatisfiedWithoutFetch, bool CapReached);

    private async Task<(ReactorFetchTally Tally, HashSet<int> ModifiedChunks)> AttributeAsync(
        IDataProvider provider, IReadOnlyList<MessageChunk> chunks, CancellationToken cancellationToken)
    {
        var callsMade = 0;
        var satisfiedWithoutFetch = 0;
        var capReached = false;
        var stopped = false;
        var calls = new OptionalCallRound(endsWhenTriesRunOut: true);
        var modifiedChunks = new HashSet<int>();

        for (var chunkIndex = 0; chunkIndex < chunks.Count && !capReached && !stopped; chunkIndex++)
        {
            foreach (var message in chunks[chunkIndex])
            {
                if (message.Reactions is not { Count: > 0 } reactions)
                    continue;

                if (message.ReactorsFetched)
                {
                    satisfiedWithoutFetch++;
                    continue;
                }

                if (callsMade >= MaxReactionListCallsPerLoad)
                {
                    capReached = true;
                    break;
                }

                if (calls.HasEnded || GlobalRunProgress?.CancellationRequested is true)
                {
                    stopped = true;
                    break;
                }

                // Failures count too, so un-fetchable messages cannot loop past the cap.
                callsMade++;
                if (await TryFetchReactorsAsync(provider, message, reactions, calls, cancellationToken).ConfigureAwait(false))
                    modifiedChunks.Add(chunkIndex);
            }
        }

        return (new ReactorFetchTally(callsMade, satisfiedWithoutFetch, capReached), modifiedChunks);
    }

    private async Task<bool> TryFetchReactorsAsync(
        IDataProvider provider, DtoMessage message, List<DtoReaction> reactions, OptionalCallRound calls, CancellationToken cancellationToken)
    {
        // ReactorsFetched stays false without an answer, so a later load asks again.
        var reactors = await WorkflowRetryHelper.OptionalAsync(
            token => provider.GetMessageReactors(Conversation.InputPeer, message.MessageId, token),
            $"{nameof(FetchReactionIdentitiesStep)}:{Conversation.Id}:{message.MessageId}",
            "leaving it unattributed",
            cancellationToken,
            round: calls).ConfigureAwait(false);
        if (reactors is null)
            return false;

        ReactorAttribution.Assign(reactions, reactors);

        // The count is the cached one and the reactors are live: a reaction added since would otherwise attribute
        // more than the total.
        foreach (var reaction in reactions)
            reaction.Count = Math.Max(reaction.Count, reaction.ReactorUserIds?.Count ?? 0);

        message.ReactorsFetched = true;
        return true;
    }

    private void LogTally(ReactorFetchTally tally)
    {
        if (tally.CallsMade > 0 || tally.SatisfiedWithoutFetch > 0)
            Log.Information(
                "FetchReactionIdentitiesStep: {DialogId} reactor identities — {Satisfied} message(s) satisfied without a call (inline harvest / cache), {Fetched} fetched via reaction-list API.",
                Conversation.Id, tally.SatisfiedWithoutFetch, tally.CallsMade);

        if (tally.CapReached)
            Log.Information(
                "FetchReactionIdentitiesStep: reaction-list call cap ({Cap}) reached for {DialogId}; remaining reacted messages left unattributed.",
                MaxReactionListCallsPerLoad, Conversation.Id);
    }
}
