using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;

using ProtoBuf;

namespace MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

[ProtoContract(SkipConstructor = true)]
public record DtoChat : IConversationSource, IHasPhoto
{
    [ProtoMember(1)] public string Id { get; set; } = string.Empty;
    [ProtoMember(2)] public string Title { get; set; } = string.Empty;
    [ProtoMember(3)] public int MembersCount { get; set; }
    [ProtoMember(4)] public DtoPhoto? Photo { get; set; }

    // Written through by the descriptor; persisted so a re-opened group reuses them.
    [ProtoMember(5)] public int? MessagesCount { get; set; }
    [ProtoMember(6)] public string? LastMessageId { get; set; }

    // As of the dialog-list fetch, then of the last load; not a loading cursor.
    [ProtoMember(7)] public DateTime? LastMessageDate { get; set; }

    [ProtoMember(8)] public string? ContentStamp { get; set; }
    [ProtoMember(9)] public ProviderData? Data { get; set; }
    [ProtoMember(10)] public int? ServiceMessagesCount { get; set; }
    [ProtoMember(11)] public int? MemberEventsCount { get; set; }

    /// <summary><see langword="null"/> for a group its id alone addresses; set for a
    /// <see cref="DtoInputPeerType.Supergroup"/>.</summary>
    [ProtoMember(12)] public string? AccessHash { get; set; }

    /// <summary>The id this group went by before the messenger gave it another one: its messages from then are among this
    /// one's, and the chat of that id is listed no more. Null when none is known.</summary>
    [ProtoMember(13)] public string? FormerId { get; set; }

    public DtoInputPeer InputPeer => new()
    {
        Id = Id,
        PeerType = AccessHash is null ? DtoInputPeerType.Chat : DtoInputPeerType.Supergroup,
        AccessHash = AccessHash,
    };
}
