using ProtoBuf;

namespace MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

[ProtoContract(SkipConstructor = true)]
public record DtoChatParticipant
{
    [ProtoMember(1)] public string UserId { get; set; } = string.Empty;

    /// <summary>Null for the creator or on a provider without inviters.</summary>
    [ProtoMember(2)] public string? InviterUserId { get; set; }

    /// <summary>UTC.</summary>
    [ProtoMember(3)] public DateTime? JoinedDate { get; set; }

    [ProtoMember(4)] public DtoChatParticipantRank Rank { get; set; }
}
