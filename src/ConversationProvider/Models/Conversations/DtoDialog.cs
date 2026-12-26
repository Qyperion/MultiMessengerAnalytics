using MultiMessengerAnalytics.ConversationProvider.Models.Utility;

using ProtoBuf;

namespace MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

[ProtoContract(SkipConstructor = true)]
public record DtoDialog : IConversationSource
{
    [ProtoMember(1)] public DialogId Id { get; set; } = string.Empty;
    [ProtoMember(2)] public string? LastMessageId { get; set; }
    [ProtoMember(3)] public DtoUser? Recipient { get; set; }
    [ProtoMember(4)] public int? MessagesCount { get; set; }
    [ProtoMember(5)] public DateTime? LastMessageDate { get; set; }
    [ProtoMember(6)] public string? ContentStamp { get; set; }
    [ProtoMember(7)] public ProviderData? Data { get; set; }
    [ProtoMember(8)] public int? ServiceMessagesCount { get; set; }
    [ProtoMember(9)] public int? MemberEventsCount { get; set; }
}
