namespace MultiMessengerAnalytics.Domain.Models;

public record Call
{
    public CallType Type { get; set; }
    public int Duration { get; set; }
    public CallDiscardReason DiscardReason { get; set; }

    /// <summary>Only a one-to-one call has one: a group call keeps its duration alone. A call answered without a kept
    /// length is completed; any other call without an end reason falls back to the duration: 0 means missed.</summary>
    public CallOutcome? Outcome => Type is not (CallType.AudioCall or CallType.VideoCall)
        ? null
        : DiscardReason switch
        {
            CallDiscardReason.Busy => CallOutcome.Declined,
            CallDiscardReason.Missed => CallOutcome.Missed,
            CallDiscardReason.Answered => CallOutcome.Completed,
            _ => Duration > 0 ? CallOutcome.Completed : CallOutcome.Missed,
        };

    /// <summary>How long the call talked: a missed or declined call has no conversation, even where the source keeps
    /// how long it rang (an Instagram missed call).</summary>
    public int TalkSeconds => Outcome is CallOutcome.Missed or CallOutcome.Declined ? 0 : Duration;
}
