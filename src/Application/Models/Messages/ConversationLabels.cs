using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.Models;

using System.Globalization;

namespace MultiMessengerAnalytics.Application.Models.Messages;

public static class ConversationLabels
{
    public const int ExcerptLength = 90;

    private const string UnnamedServiceLine = "Service message";

    /// <param name="knownData">What the source tells: a call is just a call where audio and video are not told apart, and
    /// names no length where none is kept.</param>
    public static string? Attachment(Message message, SourceData knownData) => message.Call.Type switch
    {
        CallType.AudioCall or CallType.VideoCall =>
            $"{CallName(message.Call.Type, knownData.HasFlag(SourceData.CallKinds))} · {CallResult(message.Call, knownData.HasFlag(SourceData.CallDurations))}",
        CallType.GroupCall => message.Call.Duration > 0 && knownData.HasFlag(SourceData.CallDurations)
            ? $"{CallName(CallType.GroupCall)} · {DurationFormat.FromSeconds(message.Call.Duration)}"
            : CallName(CallType.GroupCall),
        CallType.GroupCallStart => CallName(CallType.GroupCallStart),
        _ => Media(message.Media),
    };

    public static string? Media(Media media) => media.Type switch
    {
        MediaType.None => null,
        _ when media.Size > 0 => $"{MediaTypeLabels.Singular(media.Type)} · {media.Size}",
        _ => MediaTypeLabels.Singular(media.Type),
    };

    /// <summary>Unknown media maps to <see cref="MediaType.Other"/>, so a user's message never matches.</summary>
    public static bool IsUndescribedService(Message message) =>
        message.ServiceAction is null && !message.IsForwarded && string.IsNullOrWhiteSpace(message.Text)
        && message.Call.Type == CallType.None && message.Media.Type == MediaType.None;

    /// <summary>Drawn as a line across the panel, not a bubble, even where the source names who acted.</summary>
    public static bool IsServiceLine(Message message) => message.ServiceAction is not null || IsUndescribedService(message);

    /// <summary>What a service line says, without its time.</summary>
    /// <param name="names">By member id.</param>
    public static string ServiceLine(Message message, IReadOnlyDictionary<string, string> names)
    {
        if (message.ServiceAction is { } action)
            return MembershipEventText.Describe(action, names);

        if (message.ServiceEvent is { Kind: ServiceEventKind.MessageUnsent } unsent)
        {
            var who = unsent.ActorUserId is { Length: > 0 } actorId ? names.GetValueOrDefault(actorId, actorId) : "Someone";
            return $"{who} deleted a message for everyone";
        }

        return message.ServiceEvent is { } serviceEvent
            ? ServiceEventText.NameOf(serviceEvent.Kind, serviceEvent.Value) ?? UnnamedServiceLine
            : UnnamedServiceLine;
    }

    public static string Excerpt(Message message, SourceData knownData)
    {
        if (string.IsNullOrWhiteSpace(message.Text))
            return Attachment(message, knownData) ?? "Message";

        return TextPreview.Shorten(message.Text.ReplaceLineEndings(" ").Trim(), ExcerptLength);
    }

    /// <summary>Month names stay English as everywhere in the UI; only the time follows the regional format.</summary>
    public static string Moment(DateTime date) =>
        $"{date.ToString("d MMMM yyyy", CultureInfo.InvariantCulture)} {DateFormat.Time(date)}";

    public static string Day(DateOnly date) => date.ToString("dddd, d MMMM yyyy", CultureInfo.InvariantCulture);

    /// <param name="tellsCallKinds">False where audio and video calls are not told apart: a call is just a call.</param>
    public static string CallName(CallType type, bool tellsCallKinds = true) => type switch
    {
        CallType.GroupCall => "Group call",
        CallType.GroupCallStart => "Group call started",
        _ when !tellsCallKinds => "Call",
        CallType.VideoCall => "Video call",
        _ => "Audio call",
    };

    /// <summary>A group call keeps no outcome, only its duration.</summary>
    public static string CallOutcomeName(Call call) => call.Outcome switch
    {
        CallOutcome.Completed => "Completed",
        CallOutcome.Declined => "Declined",
        CallOutcome.Missed => "Missed",
        _ => Placeholder.Missing,
    };

    /// <summary>A link, a poll or a place has no size at all, not a zero one.</summary>
    public static string MediaSize(Media media) => media.Size > 0 ? media.Size.ToString() : Placeholder.Missing;

    /// <summary>A call that never connected has no length at all, not a zero one.</summary>
    public static string CallDuration(Call call) =>
        call.TalkSeconds > 0 ? DurationFormat.FromSeconds(call.TalkSeconds) : Placeholder.Missing;

    private static string CallResult(Call call, bool tellsDuration) => call.Outcome switch
    {
        CallOutcome.Completed => tellsDuration && call.Duration > 0 ? DurationFormat.FromSeconds(call.Duration) : "completed",
        CallOutcome.Declined => "declined",
        _ => "missed",
    };
}
