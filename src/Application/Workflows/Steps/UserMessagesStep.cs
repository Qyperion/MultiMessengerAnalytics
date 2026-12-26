using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Models;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;

using System.Globalization;

using WorkflowCore.Interface;
using WorkflowCore.Models;

namespace MultiMessengerAnalytics.Application.Workflows.Steps;

public class UserMessagesStep : ProviderStep, ICacheableStepBody
{
    public int ChunkIndex { get; set; }
    public ConversationDescriptor Conversation { get; set; } = default!;

    public MessageChunk Chunk { get; set; } = default!;

    protected override async Task<ExecutionResult> RunAsync(IDataProvider provider, IStepExecutionContext context)
    {
        var parameters = MessageDownloadParameters.Of(Conversation, ChunkIndex * DialogLoadingWorkflow.MessageChunkSize);
        var messages = await WorkflowRetryHelper.RequiredAsync(
            token => provider.GetRequestedMessages(parameters, token),
            string.Create(CultureInfo.InvariantCulture, $"{nameof(UserMessagesStep)}:{Conversation.Id}:{ChunkIndex}"),
            context.CancellationToken).ConfigureAwait(false);
        SetChunk(messages);

        return ExecutionResult.Next();
    }

    public bool ShouldBeCached() => AppState.Caches(UserSettings.CacheMessages);
    public string GetStoreName() => MessageCacheStores.Chunks(Conversation.Kind);
    public string GetStepName() => MessageCacheStores.ChunkKey(Conversation.Id, ChunkIndex);
    public object GetStepResult() => Chunk.ToArray();

    public void SetStepResult(object result)
    {
        var messages = (DtoMessage[])result;
        SetChunk(messages);
    }

    private void SetChunk(IReadOnlyCollection<DtoMessage> messages)
    {
        Chunk = new MessageChunk(messages);
        AppState.Residency.AppendMessageChunk(Conversation.ResidencyKey, Chunk);
    }
}
