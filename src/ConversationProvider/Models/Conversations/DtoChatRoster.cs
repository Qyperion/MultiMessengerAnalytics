using ProtoBuf;

namespace MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

/// <summary><see cref="Participants"/> is empty when the API refuses it; hidden members appear in neither.</summary>
[ProtoContract(SkipConstructor = true)]
public record DtoChatRoster
{
    [ProtoMember(1)] public IReadOnlyCollection<DtoUser> Users { get; set; } = [];
    [ProtoMember(2)] public IReadOnlyCollection<DtoChatParticipant> Participants { get; set; } = [];
}
