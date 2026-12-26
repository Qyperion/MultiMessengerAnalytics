using ProtoBuf;

namespace MultiMessengerAnalytics.ConversationProvider.Models.Utility;

[ProtoContract(SkipConstructor = true)]
public record UserId
{
    [ProtoMember(1)] public string Id { get; set; } = string.Empty;

    public static implicit operator string(UserId dialogId) => dialogId.Id;
    public static implicit operator UserId(string id) => new() { Id = id };

    public override string ToString() => Id;
}
