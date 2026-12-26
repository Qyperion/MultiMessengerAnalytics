using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Media;
using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Application.Models;

public enum CallMapKind
{
    Audio,
    Video,
    Missed,
    Declined,
}

/// <param name="Day">The call's day on the day boundary, so a call after midnight stands with its evening.</param>
/// <param name="HourOfDay">Counted from midnight of <paramref name="Day"/>: 26.5 is half past two the next morning.</param>
/// <param name="BySecondCaller">In a two-person chat, whether the second participant placed the call.</param>
public sealed record CallMapPoint(
    string MessageId,
    DateTime Day,
    double HourOfDay,
    CallMapKind Kind,
    bool BySecondCaller,
    int DurationSeconds,
    IReadOnlyList<string> TooltipLines);

/// <param name="TellsKinds">False where audio and video calls are not told apart: every answered call is a plain call.</param>
public sealed record CallMap(IReadOnlyList<CallMapPoint> Points, int DayStartHour, bool TellsKinds = true)
{
    public static CallMap Empty { get; } = new([], 0);

    public static string NameOf(CallMapKind kind) => kind switch
    {
        CallMapKind.Audio => "Audio call",
        CallMapKind.Video => "Video call",
        CallMapKind.Missed => "Missed",
        CallMapKind.Declined => "Declined",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "No name for this kind."),
    };

    public string LegendName(CallMapKind kind) => kind == CallMapKind.Audio && !TellsKinds ? "Call" : NameOf(kind);

    /// <param name="secondCallerId">Null where the callers are not told apart by shape.</param>
    /// <param name="tellsDurations">False where the source keeps no length of a call: no tooltip names one.</param>
    public static CallMap Of(
        IReadOnlyList<CallRecord> calls,
        DayBoundary dayBoundary,
        Func<string, string> nameOf,
        string? secondCallerId = null,
        bool tellsKinds = true,
        bool tellsDurations = true) =>
        new(
            [
                .. calls.Select(call =>
                {
                    var day = dayBoundary.DayOf(call.Date);
                    return new CallMapPoint(
                        call.MessageId,
                        day,
                        (call.Date - day).TotalHours,
                        KindOf(call),
                        secondCallerId is not null && call.CallerId == secondCallerId,
                        call.DurationSeconds,
                        TooltipLines(call, nameOf(call.CallerId), tellsKinds, tellsDurations));
                }),
            ],
            dayBoundary.StartHour,
            tellsKinds);

    public IReadOnlyList<CallMapKind> Kinds => [.. Enum.GetValues<CallMapKind>().Where(kind => Points.Any(point => point.Kind == kind))];

    public IEnumerable<CallMapPoint> OfKind(CallMapKind kind) => Points.Where(point => point.Kind == kind);

    /// <summary>Null for a call this map does not hold, such as one clicked on a chart drawn from another map.</summary>
    public CallMapPoint? OfMessage(string? messageId) =>
        messageId is null ? null : Points.FirstOrDefault(point => point.MessageId == messageId);

    private static CallMapKind KindOf(CallRecord call) => call.Outcome switch
    {
        CallOutcome.Missed => CallMapKind.Missed,
        CallOutcome.Declined => CallMapKind.Declined,
        _ => call.Type == CallType.VideoCall ? CallMapKind.Video : CallMapKind.Audio,
    };

    private static string[] TooltipLines(CallRecord call, string caller, bool tellsKinds, bool tellsDurations)
    {
        string type = !tellsKinds ? "call" : call.Type == CallType.VideoCall ? "video call" : "audio call";
        string what = call.Outcome switch
        {
            CallOutcome.Missed => $"Missed {type}",
            CallOutcome.Declined => $"Declined {type}",
            _ => string.Concat(type[..1].ToUpperInvariant(), type[1..]),
        };

        string[] lines = [DateFormat.DayAndTime(call.Date), $"{what} from {caller}"];
        return call is { Outcome: CallOutcome.Completed, DurationSeconds: > 0 } && tellsDurations
            ? [.. lines, DurationFormat.FromSeconds(call.DurationSeconds)]
            : lines;
    }
}
