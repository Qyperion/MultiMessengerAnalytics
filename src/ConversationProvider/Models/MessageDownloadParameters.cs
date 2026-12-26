using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

namespace MultiMessengerAnalytics.ConversationProvider.Models;

public record MessageDownloadParameters
{
    public required DtoInputPeer InputPeer { get; set; }
    public string? LastMessageId { get; set; }
    public int Offset { get; set; }

    // Exclusive: only messages newer than this id are returned.
    public string? MinMessageId { get; set; }

    /// <summary>The page <paramref name="offset"/> messages down from the conversation's top.</summary>
    public static MessageDownloadParameters Of(ConversationDescriptor conversation, int offset, string? minMessageId = null) => new()
    {
        InputPeer = conversation.InputPeer,
        LastMessageId = conversation.LastMessageId,
        Offset = offset,
        MinMessageId = minMessageId,
    };
}
