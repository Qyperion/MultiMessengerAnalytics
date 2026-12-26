using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Models;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;

using System.Globalization;

using WorkflowCore.Interface;
using WorkflowCore.Models;

namespace MultiMessengerAnalytics.Application.Workflows.Steps;

public class DownloadNewMessagesStep : ProviderStep
{
    public ConversationDescriptor Conversation { get; set; } = default!;

    protected override async Task<ExecutionResult> RunAsync(IDataProvider provider, IStepExecutionContext context)
    {
        var chunks = AppState.Residency.GetMessageChunks(Conversation.ResidencyKey);
        if (chunks is null)
            return ExecutionResult.Next();

        var newestCachedMessageId = NewestMessageId(chunks);
        if (ParseMessageId(Conversation.LastMessageId) > newestCachedMessageId)
        {
            // Appended only once every page is in: a page failing mid-delta must not leave the earlier ones behind, or
            // the retry would take their newest id for the cached top and never fetch the gap below them.
            var deltaPages = await DownloadDeltaAsync(provider, newestCachedMessageId, context.CancellationToken).ConfigureAwait(false);
            foreach (var page in deltaPages)
                await AppendChunkAsync(page, context.CancellationToken).ConfigureAwait(false);
        }

        await MessageCacheStores.SaveManifestAsync(AppState, Conversation).ConfigureAwait(false);
        return ExecutionResult.Next();
    }

    private async Task<List<DtoMessage[]>> DownloadDeltaAsync(IDataProvider provider, long newestCachedMessageId, CancellationToken cancellationToken)
    {
        var pages = new List<DtoMessage[]>();

        // A provider returns only messages above MinMessageId, so none of them is cached already.
        var minMessageId = newestCachedMessageId == long.MinValue
            ? null
            : newestCachedMessageId.ToString(CultureInfo.InvariantCulture);

        // Can't need more pages than the whole conversation and one that comes back empty; guards against a runaway loop.
        var safetyMaxPages = DialogLoadingWorkflow.ChunksOf(Conversation.MessagesCount ?? 0) + 1;
        var offset = 0;
        for (var page = 0; page < safetyMaxPages; page++)
        {
            var parameters = MessageDownloadParameters.Of(Conversation, offset, minMessageId);
            var messages = await WorkflowRetryHelper.RequiredAsync(
                token => provider.GetRequestedMessages(parameters, token),
                string.Create(CultureInfo.InvariantCulture, $"{nameof(DownloadNewMessagesStep)}:{Conversation.Id}:{offset}"),
                cancellationToken).ConfigureAwait(false);

            if (messages.Count == 0)
                break;

            pages.Add(messages.ToArray());

            if (messages.Count < DialogLoadingWorkflow.MessageChunkSize)
                break;

            offset += DialogLoadingWorkflow.MessageChunkSize;
        }

        return pages;
    }

    private async Task AppendChunkAsync(DtoMessage[] newMessages, CancellationToken cancellationToken)
    {
        var chunkIndex = AppState.Residency.GetLoadedChunkCount(Conversation.ResidencyKey);
        AppState.Residency.AppendMessageChunk(Conversation.ResidencyKey, new MessageChunk(newMessages));

        await MessageCacheStores.SaveChunkAsync(AppState, Conversation, chunkIndex, newMessages, cancellationToken).ConfigureAwait(false);

        AppState.Notifier.StateHasChangedSafe(StateTopic.DialogLoading);
    }

    private static long NewestMessageId(IEnumerable<MessageChunk> chunks)
        => chunks.SelectMany(chunk => chunk)
            .Select(message => ParseMessageId(message.MessageId))
            .DefaultIfEmpty(long.MinValue)
            .Max();

    private static long ParseMessageId(string? messageId)
        => long.TryParse(messageId, CultureInfo.InvariantCulture, out var value) ? value : long.MinValue;
}
