using ProtoBuf;

namespace MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

[ProtoContract(SkipConstructor = true)]
public record DtoUserConversations
{
    [ProtoMember(1)] public IReadOnlyCollection<DtoChat> Chats { get; set; } = [];
    [ProtoMember(2)] public IReadOnlyCollection<DtoDialog> Dialogs { get; set; } = [];

    [ProtoMember(3)] public IReadOnlyCollection<DtoChannel> Channels { get; set; } = [];

    /// <summary>Stamped by the app when it caches the list; providers leave it null.</summary>
    [ProtoMember(4)] public DateTime? FetchedAtUtc { get; set; }
}
