using ProtoBuf;

namespace MultiMessengerAnalytics.ConversationProvider.Models.Base;

[ProtoContract(SkipConstructor = true)]
public record DtoMessagesContainer
{
    [ProtoMember(1)] public int Count { get; set; }
    [ProtoMember(2)] public IReadOnlyCollection<DtoMessage> Messages { get; set; } = [];
}
