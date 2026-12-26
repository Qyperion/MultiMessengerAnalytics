namespace MultiMessengerAnalytics.ConversationProvider.Models.Utility;

/// <summary><see cref="None"/> covers ongoing/unknown ends and all group calls. <see cref="Answered"/> is a call the
/// callee took whose end and length the source does not keep.</summary>
public enum DtoCallDiscardReason
{
    None,
    Missed,
    Busy,
    Hangup,
    Disconnect,
    Answered,
}
