using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Media;

/// <summary>A group call of whoever started it, or of the author of its only message where it has no start among the
/// messages.</summary>
/// <param name="Opening">Its start, or its only message.</param>
/// <param name="DurationSeconds">Null while no end follows the start among the messages: the call is still open, or it
/// ended outside them. Zero where the source keeps no length.</param>
public sealed record GroupCallRecord(Message Opening, int? DurationSeconds)
{
    public string StarterId => Opening.FromId;

    public bool IsStillOpen => DurationSeconds is null;

    /// <summary>A voice chat a group never closed: its length says nothing of a call, so it stays out of every sum.</summary>
    public bool IsLeftOpen => DurationSeconds > StatisticsConstants.Calls.GroupCallLeftOpenAfter.TotalSeconds;

    public bool IsTimed => DurationSeconds > 0 && !IsLeftOpen;

    /// <summary>A group holds one call at a time, so an end closes the latest start still open; a start that a later
    /// start passes stays open.</summary>
    /// <param name="messagesInOrder">The whole chat's, or slice's, messages in time order: an end needs its start.</param>
    public static IReadOnlyList<GroupCallRecord> Of(IEnumerable<Message> messagesInOrder)
    {
        var calls = new List<GroupCallRecord>();
        int? openStart = null;
        foreach (var message in messagesInOrder)
        {
            switch (message.Call.Type)
            {
                case CallType.GroupCallStart:
                    calls.Add(new GroupCallRecord(message, DurationSeconds: null));
                    openStart = calls.Count - 1;
                    break;
                case CallType.GroupCall when openStart is { } start:
                    calls[start] = calls[start] with { DurationSeconds = message.Call.Duration };
                    openStart = null;
                    break;
                case CallType.GroupCall:
                    calls.Add(new GroupCallRecord(message, message.Call.Duration));
                    break;
            }
        }

        return calls;
    }
}
