using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

using WorkflowCore.Interface;
using WorkflowCore.Models;

namespace MultiMessengerAnalytics.Application.Workflows.Steps;

/// <summary>A step rather than part of the start: the weights need async reads, and the start must stay synchronous to
/// remain the double-start guard.</summary>
public class WeighGlobalDownloadsStep : StepBodyAsync
{
    public GlobalLoadingRun Run { get; set; } = default!;

    public override async Task<ExecutionResult> RunAsync(IStepExecutionContext context)
    {
        // Messages already on this computer are read in seconds: nothing to pace and no wait to forecast.
        if (!Run.AppState.Services.Has(ProviderCapabilities.RemoteHistory))
            return ExecutionResult.Next();

        // The weights come from this computer's stores, which a wait does not mend.
        if (await WorkflowRetryHelper.OptionalAsync(
                WeighAsync,
                nameof(WeighGlobalDownloadsStep),
                "the run goes on without a pace or ETA",
                context.CancellationToken,
                maxAttempts: 1).ConfigureAwait(false) is { } weights)
            Run.Progress.AssignDownloadWeights(weights);

        return ExecutionResult.Next();
    }

    private async Task<long[]> WeighAsync(CancellationToken cancellationToken)
    {
        var conversations = Run.AppState.AllConversationsById();

        var weights = new long[Run.Selections.Count];
        for (var index = 0; index < weights.Length; index++)
        {
            var selection = Run.Selections[index];
            // Fails before any download.
            if (selection.Kind == ConversationKind.Channel)
                continue;

            var kind = selection.Kind.ToDialogKind();
            // The messenger is never asked about a chat out of the lists, and only its summary still names it.
            if (!conversations.TryGetValue((selection.Kind, selection.Id), out var conversation))
            {
                if (await Run.SummaryStore.Get(kind, selection.Id.Id, cancellationToken).ConfigureAwait(false) is { } kept)
                    Run.Progress.NameChat(index, GlobalPresentationContext.ResolveChatName(kept.Summary.Name, selection.Id.Id));

                continue;
            }

            var stored = await Run.SummaryStore.Get(kind, conversation.Id.Id, cancellationToken).ConfigureAwait(false);
            var empty = stored is null ? await Run.SummaryStore.GetEmptyMark(kind, conversation.Id.Id, cancellationToken).ConfigureAwait(false) : null;
            var route = BeginGlobalChatStep.RouteFor(
                Run, stored, empty, conversation.LastMessageId, Run.AppState.ToDisplayTime(conversation.LastMessageDate), conversation.ContentStamp);
            weights[index] = GlobalDownloadVolume.ForRoute(
                route, conversation.MessagesCount,
                await MessageCacheStores.CurrentManifestAsync(Run.AppState, conversation.Kind, conversation.Id, cancellationToken).ConfigureAwait(false));
        }

        return weights;
    }
}
