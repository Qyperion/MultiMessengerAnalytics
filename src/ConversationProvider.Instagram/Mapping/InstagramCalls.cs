using MultiMessengerAnalytics.ConversationProvider.MetaExport.Mapping;
using MultiMessengerAnalytics.ConversationProvider.MetaExport.Reading;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;

using System.Text.RegularExpressions;

namespace MultiMessengerAnalytics.ConversationProvider.Instagram.Mapping;

/// <summary>
/// Instagram writes a call as two lines of its caller, in English whatever the account's language: one as it starts,
/// with no length ("You started a video chat", "pat.p started an audio call"), and one with the call's length as it
/// ends or is missed ("Audio call ended", "You missed a video chat"), a missed one now and then without a length. The
/// second is the call and the first no message; a line of the first shape with no call after it is someone's words. A
/// call that ended at no length right after it started was not answered.
/// </summary>
internal sealed partial class InstagramCalls
{
    private const string MissedCallStart = "You missed";
    private const string EndedCallWord = "ended";

    // A video call is a "video chat", an audio one an "audio call".
    private const string VideoCallWords = "video chat";

    // A call rings for about a minute; between a call's start and its end lie its length and at most this.
    private const long RingLimitMs = 5 * 60 * 1000;

    private readonly bool _isGroup;
    private readonly HashSet<ThreadMessage> _starts = new(ReferenceEqualityComparer.Instance);
    private readonly HashSet<ThreadMessage> _unanswered = new(ReferenceEqualityComparer.Instance);

    public InstagramCalls(IEnumerable<ThreadMessage> oldestFirst, bool isGroup)
    {
        _isGroup = isGroup;
        ThreadMessage? start = null;
        foreach (var message in oldestFirst)
        {
            if (message.Raw is { HasAttachment: false, Content: { } content } && StartLine().IsMatch(content))
            {
                start = message;
                continue;
            }

            if (LengthOf(message.Raw) is not { } seconds)
                continue;

            if (start is not null && message.TimestampMs - start.TimestampMs <= (seconds * 1000) + RingLimitMs)
            {
                _starts.Add(start);
                if (seconds == 0 && IsEnd(message.Raw.Content))
                    _unanswered.Add(message);
            }

            start = null;
        }
    }

    public bool IsStartOfACall(ThreadMessage message) => _starts.Contains(message);

    /// <returns><see langword="null"/> for a message that is no call.</returns>
    public DtoCall? CallOf(ThreadMessage message)
    {
        if (LengthOf(message.Raw) is not { } seconds)
            return null;

        // A group's call has no outcome: that one of them missed it or left it says nothing of the rest.
        var duration = (int)Math.Clamp(seconds, 0, int.MaxValue);
        if (_isGroup)
            return new DtoCall { Type = DtoCallType.GroupCall, Duration = duration };

        var line = message.Raw.Content;
        return new DtoCall
        {
            Type = line?.Contains(VideoCallWords, StringComparison.OrdinalIgnoreCase) == true ? DtoCallType.VideoCall : DtoCallType.AudioCall,
            Duration = duration,
            DiscardReason = _unanswered.Contains(message) || IsMissed(line, seconds) ? DtoCallDiscardReason.Missed : DtoCallDiscardReason.Hangup,
        };
    }

    private static long? LengthOf(RawMessage raw) =>
        raw.CallDurationSeconds
        ?? (raw is { HasAttachment: false, Content: { } content } && MissedLineWithoutLength().IsMatch(content) ? 0 : null);

    private static bool IsEnd(string? line) => line?.EndsWith(EndedCallWord, StringComparison.OrdinalIgnoreCase) == true;

    private static bool IsMissed(string? line, long seconds) =>
        line?.StartsWith(MissedCallStart, StringComparison.Ordinal) == true
        || (seconds == 0 && line?.Contains(EndedCallWord, StringComparison.OrdinalIgnoreCase) != true);

    // The one who starts it by a display name, a username or "You".
    [GeneratedRegex(@"^.{1,64} started (?:a video chat|an audio call)$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex StartLine();

    [GeneratedRegex(@"^You missed (?:a video chat|an audio call)$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex MissedLineWithoutLength();
}
