using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;

using WorkflowCore.Interface;
using WorkflowCore.Models;

namespace MultiMessengerAnalytics.Application.Workflows.Steps;

public class MessageCountStep : ProviderStep
{
    public ConversationDescriptor Conversation { get; set; } = default!;

    protected override async Task<ExecutionResult> RunAsync(IDataProvider provider, IStepExecutionContext context)
    {
        var container = await WorkflowRetryHelper.RequiredAsync(
            token => provider.GetLastMessageContainer(Conversation.InputPeer, token),
            $"{nameof(MessageCountStep)}:{Conversation.Id}",
            context.CancellationToken).ConfigureAwait(false);

        Conversation.MessagesCount = container.Count;

        // Only when present, so a transient empty response cannot blank a valid cursor; the date moves with the id.
        var newestMessage = container.Messages?.FirstOrDefault();
        if (!string.IsNullOrEmpty(newestMessage?.MessageId))
        {
            Conversation.LastMessageId = newestMessage.MessageId;
            if (newestMessage.Date != default)
                Conversation.LastMessageDate = newestMessage.Date;
        }

        if (AppState.CacheFor(UserSettings.CacheMessagesCount) is { } cache)
            await cache.Save(Conversation.Id, container.Count, MessageCacheStores.Count(Conversation.Kind), context.CancellationToken).ConfigureAwait(false);

        return ExecutionResult.Next();
    }
}
