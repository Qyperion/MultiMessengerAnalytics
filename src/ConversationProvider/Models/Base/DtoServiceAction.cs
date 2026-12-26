using ProtoBuf;

namespace MultiMessengerAnalytics.ConversationProvider.Models.Base;

public enum DtoMembershipEventType
{
    Joined,
    Left,
    TitleChanged,
}

[ProtoContract(SkipConstructor = true)]
public class DtoServiceAction
{
    [ProtoMember(1)] public DtoMembershipEventType Type { get; set; }
    [ProtoMember(2)] public List<string>? AffectedUserIds { get; set; } = [];
    [ProtoMember(3)] public string ActorUserId { get; set; } = string.Empty;
    [ProtoMember(4)] public string? NewTitle { get; set; }
}
