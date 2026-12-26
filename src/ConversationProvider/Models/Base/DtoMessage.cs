using MultiMessengerAnalytics.ConversationProvider.Models.Utility;

using ProtoBuf;

namespace MultiMessengerAnalytics.ConversationProvider.Models.Base;

[ProtoContract(SkipConstructor = true)]
public class DtoMessage
{
    [ProtoMember(1)] public string MessageId { get; set; } = string.Empty;
    [ProtoMember(2)] public string FromId { get; set; } = string.Empty;
    [ProtoMember(3)] public DateTime Date { get; set; }
    [ProtoMember(4)] public string? Text { get; set; }
    [ProtoMember(5)] public DtoMedia Media { get; set; } = new();
    [ProtoMember(6)] public DtoCall Call { get; set; } = new();
    [ProtoMember(7)] public string? ReplyToMessageId { get; set; }
    [ProtoMember(8)] public DateTime? EditDate { get; set; }
    [ProtoMember(9)] public List<DtoReaction>? Reactions { get; set; } = [];
    [ProtoMember(10)] public DtoServiceAction? ServiceAction { get; set; }

    // Distinguishes "fetched, no attributable reactors" from "never fetched", so a reload makes no reaction-list calls
    // even when every reactor is anonymous.
    [ProtoMember(11)] public bool ReactorsFetched { get; set; }

    [ProtoMember(12)] public DtoForwardInfo? ForwardInfo { get; set; }

    public bool IsForwarded => ForwardInfo is not null;

    [ProtoMember(13)] public List<DtoTextEntity>? Entities { get; set; } = [];
    [ProtoMember(14)] public string? ViaBotId { get; set; }

    /// <summary>Album id; empty = not part of an album.</summary>
    [ProtoMember(15)] public string? GroupedId { get; set; }

    [ProtoMember(16)] public bool IsPinned { get; set; }

    // Channel-post counters: snapshots as of the fetch, null on dialog and group messages.
    [ProtoMember(17)] public int? Views { get; set; }

    /// <summary>Outbound forwards, unlike the inbound <see cref="IsForwarded"/>.</summary>
    [ProtoMember(18)] public int? ForwardsCount { get; set; }

    /// <summary>Null = no comment section; 0 = an empty one.</summary>
    [ProtoMember(19)] public int? CommentsCount { get; set; }

    /// <summary>A display name, not an id; on profile-signed posts <see cref="FromId"/> is also set and wins.</summary>
    [ProtoMember(20)] public string? PostAuthor { get; set; }

    [ProtoMember(21)] public bool IsPost { get; set; }

    [ProtoMember(22)] public string? ViaBotName { get; set; }

    /// <summary>Set only on a service line that <see cref="ServiceAction"/> and <see cref="Call"/> do not describe.</summary>
    [ProtoMember(23)] public DtoServiceEvent? ServiceEvent { get; set; }

    public override bool Equals(object? obj)
    {
        if (obj is null)
            return false;
        if (ReferenceEquals(this, obj))
            return true;
        if (obj.GetType() != GetType())
            return false;
        return Equals((DtoMessage)obj);
    }

    // A cached message written without an id deserializes with a null one.
    public override int GetHashCode() => MessageId is null ? 0 : StringComparer.Ordinal.GetHashCode(MessageId);

    protected bool Equals(DtoMessage other)
    {
        return MessageId == other.MessageId;
    }
}
