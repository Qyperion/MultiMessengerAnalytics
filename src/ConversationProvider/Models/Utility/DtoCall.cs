using ProtoBuf;

namespace MultiMessengerAnalytics.ConversationProvider.Models.Utility;

[ProtoContract(SkipConstructor = true)]
public record DtoCall
{
    [ProtoMember(1)] public DtoCallType Type { get; set; }
    [ProtoMember(2)] public int Duration { get; set; }
    [ProtoMember(3)] public DtoCallDiscardReason DiscardReason { get; set; }
}
