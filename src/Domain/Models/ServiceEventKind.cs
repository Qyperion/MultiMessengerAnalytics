namespace MultiMessengerAnalytics.Domain.Models;

public enum ServiceEventKind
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
