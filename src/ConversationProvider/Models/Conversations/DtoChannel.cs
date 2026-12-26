using MultiMessengerAnalytics.ConversationProvider.Models.Utility;

using ProtoBuf;

namespace MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

[ProtoContract(SkipConstructor = true)]
public record DtoChannel : IConversationSource, IHasPhoto
{
    [ProtoMember(1)] public string Id { get; set; } = string.Empty;
    [ProtoMember(2)] public string AccessHash { get; set; } = string.Empty;
    [ProtoMember(3)] public string Title { get; set; } = string.Empty;

    /// <summary>Empty when the channel is private (invite-only).</summary>
    [ProtoMember(4)] public string Username { get; set; } = string.Empty;

    /// <summary>A snapshot as of the dialog-list fetch.</summary>
    [ProtoMember(5)] public int SubscribersCount { get; set; }

    [ProtoMember(6)] public DtoPhoto? Photo { get; set; }

    // Written through by the descriptor; persisted so a re-opened channel reuses them.
    [ProtoMember(7)] public int? MessagesCount { get; set; }
    [ProtoMember(8)] public string? LastMessageId { get; set; }

    // As of the dialog-list fetch, then of the last load; not a loading cursor.
    [ProtoMember(9)] public DateTime? LastMessageDate { get; set; }

    [ProtoMember(10)] public string? ContentStamp { get; set; }
    [ProtoMember(11)] public ProviderData? Data { get; set; }
    [ProtoMember(12)] public int? ServiceMessagesCount { get; set; }
    [ProtoMember(13)] public int? MemberEventsCount { get; set; }
}
