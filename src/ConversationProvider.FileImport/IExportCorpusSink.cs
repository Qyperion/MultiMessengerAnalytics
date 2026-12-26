using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

namespace MultiMessengerAnalytics.ConversationProvider.FileImport;

/// <summary>Takes the chats of an import. A format that holds each chat together writes the one chat between
/// <see cref="BeginConversationAsync"/> and <see cref="CompleteConversationAsync"/>; a format whose chats interleave
/// opens each chat on its own (<see cref="OpenConversationAsync"/>). Either way a chat is listed when it completes, and
/// every chat opened is completed before the reader returns.</summary>
public interface IExportCorpusSink
{
    ValueTask<IExportConversationSink> OpenConversationAsync(ConversationKind kind, string conversationId, CancellationToken cancellationToken);

    ValueTask BeginConversationAsync(ConversationKind kind, string conversationId, CancellationToken cancellationToken);

    /// <summary>To the chat begun last; see <see cref="IExportConversationSink.MessageAsync"/>.</summary>
    ValueTask MessageAsync(DtoMessage message, CancellationToken cancellationToken);

    ValueTask CompleteConversationAsync(ExportConversation conversation, CancellationToken cancellationToken);

    /// <summary>Drops the chat begun last, with every row written of it: a format that tells who is in a chat only by
    /// its messages learns on the way that the chat is one to pass over.</summary>
    ValueTask PassOverConversationAsync(CancellationToken cancellationToken);
}

/// <summary>One chat of an import, written beside any other open one.</summary>
public interface IExportConversationSink
{
    /// <summary>Oldest first, and no id below the one before it: the corpus finds where a message lies by the first id
    /// of each page of its chat, so an id that went down would hide the messages around it from every count up to an
    /// id. Such a message is turned down.</summary>
    ValueTask MessageAsync(DtoMessage message, CancellationToken cancellationToken);

    ValueTask CompleteAsync(ExportConversation conversation, CancellationToken cancellationToken);
}

public sealed record ExportReadProgress(long BytesRead, int Conversations, long Messages, string? CurrentChatName)
{
    public const int MessagesPerReport = 5000;

    /// <summary>Often enough for progress to move while a reader passes over what is no message, such as media.</summary>
    public const long BytesPerReport = 1 << 20;
}

/// <summary>Reads one file of a provider's format, front to back, into <paramref name="sink"/>.</summary>
public delegate Task<ExportSummary> ExportFileReader(
    Stream stream, IExportCorpusSink sink, IProgress<ExportReadProgress>? progress, CancellationToken cancellationToken);
