namespace MultiMessengerAnalytics.Application.Models.Circuit;

/// <summary>Why a loaded conversation has no analysis.</summary>
public enum EmptyConversationKind
{
    NoMessages,

    /// <summary>Only lines no one wrote, such as a pin, a new photo or a member event: no count of messages takes them.</summary>
    ServiceLinesOnly,
}
