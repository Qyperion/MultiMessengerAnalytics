using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.ConversationProvider.WhatsApp.Mapping.Languages;

using System.Globalization;
using System.Text.RegularExpressions;

namespace MultiMessengerAnalytics.ConversationProvider.WhatsApp.Mapping;

/// <summary>
/// A call of the file as the corpus holds a call. iPhone writes after a call's kind what it came to: its length, to the
/// second under a minute and to the minute above (<c>43 sec</c>, <c>2 min</c>), a word (<c>No answer</c>,
/// <c>Answered on other device</c>), or, for a group's call, how many joined or were asked after its length
/// (<c>12 min • 3 joined</c>, <c>4 invited</c>). A call its line calls missed is missed whatever follows; any other
/// without a length or a word of an answer keeps no end, which the analysis reads as missed.
/// </summary>
internal static partial class WhatsAppCalls
{
    // Only a group's call counts who joined it, after its length.
    private const string GroupCountSeparator = " • ";

    public static DtoCall Of(WhatsAppCall call)
    {
        var type = TypeOf(call);
        var seconds = call.Outcome is { } outcome ? SecondsOf(outcome) : null;
        return new DtoCall
        {
            Type = type,
            Duration = seconds ?? 0,
            DiscardReason = call.IsMissed ? DtoCallDiscardReason.Missed
                : seconds > 0 ? DtoCallDiscardReason.Hangup
                : type != DtoCallType.GroupCall && (seconds is not null || IsAnsweredElsewhere(call)) ? DtoCallDiscardReason.Answered
                : DtoCallDiscardReason.None,
        };
    }

    private static bool IsAnsweredElsewhere(WhatsAppCall call) =>
        call.Outcome is { } outcome && WhatsAppLanguages.IsCallAnsweredElsewhere(outcome);

    private static DtoCallType TypeOf(WhatsAppCall call) =>
        call.Kind == WhatsAppCallKind.Group || call.Outcome?.Contains(GroupCountSeparator, StringComparison.Ordinal) == true
            ? DtoCallType.GroupCall
            : call.Kind == WhatsAppCallKind.Video ? DtoCallType.VideoCall
            : DtoCallType.AudioCall;

    /// <returns>Null when the outcome is no length; 0 for a length in a unit no list knows: the call was taken, its
    /// length is not known.</returns>
    private static int? SecondsOf(string outcome)
    {
        var separator = outcome.IndexOf(GroupCountSeparator, StringComparison.Ordinal);
        var length = Length().Match(separator < 0 ? outcome : outcome[..separator]);
        if (!length.Success)
            return null;

        var count = int.Parse(length.Groups["count"].ValueSpan, NumberStyles.None, CultureInfo.InvariantCulture);
        return WhatsAppLanguages.SecondsInCallUnit(length.Groups["unit"].Value) is { } unit ? count * unit : 0;
    }

    [GeneratedRegex(@"^(?<count>[0-9]{1,6}) (?<unit>\S+)$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Length();
}
