using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

namespace MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

internal sealed class RecordingCorpusSink : IExportCorpusSink
{
    private List<DtoMessage>? _current;

    public List<(ConversationKind Kind, string Id, List<DtoMessage> Messages)> Started { get; } = [];

    public List<ExportConversation> Completed { get; } = [];

    public ValueTask BeginConversationAsync(ConversationKind kind, string conversationId, CancellationToken cancellationToken)
    {
        _current = [];
        Started.Add((kind, conversationId, _current));
        return ValueTask.CompletedTask;
    }

    public ValueTask MessageAsync(DtoMessage message, CancellationToken cancellationToken)
    {
        _current!.Add(message);
        return ValueTask.CompletedTask;
    }

    public ValueTask CompleteConversationAsync(ExportConversation conversation, CancellationToken cancellationToken)
    {
        Completed.Add(conversation);
        return ValueTask.CompletedTask;
    }

    public List<(ConversationKind Kind, string Id)> PassedOver { get; } = [];

    public ValueTask PassOverConversationAsync(CancellationToken cancellationToken)
    {
        var (kind, id, _) = Started[^1];
        Started.RemoveAt(Started.Count - 1);
        PassedOver.Add((kind, id));
        _current = null;
        return ValueTask.CompletedTask;
    }

    public ValueTask<IExportConversationSink> OpenConversationAsync(ConversationKind kind, string conversationId, CancellationToken cancellationToken)
    {
        List<DtoMessage> messages = [];
        Started.Add((kind, conversationId, messages));
        return ValueTask.FromResult<IExportConversationSink>(new RecordingConversationSink(messages, Completed));
    }

    private sealed class RecordingConversationSink(List<DtoMessage> messages, List<ExportConversation> completed) : IExportConversationSink
    {
        public ValueTask MessageAsync(DtoMessage message, CancellationToken cancellationToken)
        {
            messages.Add(message);
            return ValueTask.CompletedTask;
        }

        public ValueTask CompleteAsync(ExportConversation conversation, CancellationToken cancellationToken)
        {
            completed.Add(conversation);
            return ValueTask.CompletedTask;
        }
    }
}
