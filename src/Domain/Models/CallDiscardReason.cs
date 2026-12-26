namespace MultiMessengerAnalytics.Domain.Models;

/// <summary><see cref="None"/> covers unknown ends and group calls. <see cref="Answered"/> is a call the callee took
/// whose end and length the source does not keep.</summary>
public enum CallDiscardReason
{
    None,
    Missed,
    Busy,
    Hangup,
    Disconnect,
    Answered,
}
