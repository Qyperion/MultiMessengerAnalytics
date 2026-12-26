using ProtoBuf;

namespace MultiMessengerAnalytics.ConversationProvider.Models.Base;

public enum DtoServiceEventKind
{
    Other,
    Pinned,
    ChatPhotoChanged,
    ChatPhotoRemoved,
    ThemeChanged,
    WallpaperChanged,
    AutoDeleteTimerChanged,
    Gift,
    Boost,
    Screenshot,
    ContactJoined,
    HistoryCleared,
    GameScore,
    GroupCallInvite,
    GroupCallScheduled,
    ChatUpgraded,
    TopicCreated,
    TopicEdited,
    CustomAction,
    Payment,

    /// <summary>Its author deleted a message for everyone; the actor is the author, and nothing of the message is kept.</summary>
    MessageUnsent,
}

/// <summary>What a service line other than a member event, a rename or a call was about.</summary>
[ProtoContract(SkipConstructor = true)]
public class DtoServiceEvent
{
    [ProtoMember(1)] public DtoServiceEventKind Kind { get; set; }
    [ProtoMember(2)] public string? ActorUserId { get; set; }

    /// <summary>The pinned message of a <see cref="DtoServiceEventKind.Pinned"/> event.</summary>
    [ProtoMember(3)] public string? TargetMessageId { get; set; }

    /// <summary>The new setting (a timer in seconds, a theme's emoji), a gift's kind, or the provider's own name of an
    /// <see cref="DtoServiceEventKind.Other"/> event.</summary>
    [ProtoMember(4)] public string? Value { get; set; }
}
