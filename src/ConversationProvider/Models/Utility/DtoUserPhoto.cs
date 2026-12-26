using ProtoBuf;

namespace MultiMessengerAnalytics.ConversationProvider.Models.Utility;

[ProtoContract(SkipConstructor = true)]
public record DtoUserPhoto
{
    [ProtoMember(1)] public UserId UserId { get; set; } = string.Empty;
    [ProtoMember(2)] public string? PhotoSrc { get; set; }
}
