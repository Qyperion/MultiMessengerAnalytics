using MultiMessengerAnalytics.Domain.Models;

using System.Globalization;

namespace MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

internal sealed class ConversationScript
{
    public const string AliceId = "1";
    public const string BobId = "2";

    private static readonly string[] FillerPhrases =
    [
        "yes", "yep", "agreed", "no problem", "interesting", "imagine that",
        "cool", "ok", "alright then", "accepted", "we'll figure it out", "exactly",
        "of course", "tell me more", "oh wow", "hmm", "worth thinking about",
        "depends on context", "there are nuances", "we'll see",
    ];

    private readonly List<Message> _messages = [];
    private DateTime _now;
    private int _nextId = 1;

    public ConversationScript(DateTime startUtc) => _now = startUtc;

    public IReadOnlyList<Message> Messages => _messages;

    public ConversationScript SetTime(DateTime when)
    {
        _now = when;
        return this;
    }

    public string A(
        string text = "",
        int gapSec = 30,
        bool forwarded = false,
        string? replyTo = null,
        MediaType media = MediaType.None,
        long mediaSize = 0,
        double? editAfterMinutes = null,
        IEnumerable<Reaction>? reactions = null)
        => Send(AliceId, text, gapSec, forwarded, replyTo, media, mediaSize, editAfterMinutes, reactions);

    public string B(
        string text = "",
        int gapSec = 30,
        bool forwarded = false,
        string? replyTo = null,
        MediaType media = MediaType.None,
        long mediaSize = 0,
        double? editAfterMinutes = null,
        IEnumerable<Reaction>? reactions = null)
        => Send(BobId, text, gapSec, forwarded, replyTo, media, mediaSize, editAfterMinutes, reactions);

    public string AudioCall(string fromId, int durationSeconds, int gapSec = 30)
        => SendCall(fromId, CallType.AudioCall, durationSeconds, gapSec);

    public string VideoCall(string fromId, int durationSeconds, int gapSec = 30)
        => SendCall(fromId, CallType.VideoCall, durationSeconds, gapSec);

    public ConversationScript Alternate(string firstUserId, int count, int gapSec = 30)
    {
        for (int i = 0; i < count; i++)
        {
            string who = i % 2 == 0 ? firstUserId : Other(firstUserId);
            string phrase = FillerPhrases[(_nextId + i) % FillerPhrases.Length];
            Send(who, phrase, gapSec, forwarded: false, replyTo: null,
                MediaType.None, mediaSize: 0, editAfterMinutes: null, reactions: null);
        }
        return this;
    }

    public ConversationScript AliceMonologue(int count, int gapSec = 25)
    {
        for (int i = 0; i < count; i++)
        {
            string phrase = FillerPhrases[(_nextId + i) % FillerPhrases.Length];
            Send(AliceId, $"{phrase} — thought {i + 1}", gapSec, forwarded: false, replyTo: null,
                MediaType.None, mediaSize: 0, editAfterMinutes: null, reactions: null);
        }
        return this;
    }

    private string Send(
        string fromId, string text, int gapSec, bool forwarded, string? replyTo,
        MediaType media, long mediaSize, double? editAfterMinutes,
        IEnumerable<Reaction>? reactions)
    {
        _now = _now.AddSeconds(gapSec);
        var message = new Message
        {
            MessageId = string.Create(CultureInfo.InvariantCulture, $"m{_nextId++}"),
            FromId = fromId,
            Date = _now,
            Text = text ?? string.Empty,
            IsForwarded = forwarded,
            Media = new Media { Type = media, Size = mediaSize },
            ReplyToMessageId = replyTo,
            EditDate = editAfterMinutes is { } mins ? _now.AddMinutes(mins) : null,
            Reactions = reactions?.ToList() ?? [],
        };
        _messages.Add(message);
        return message.MessageId;
    }

    private string SendCall(string fromId, CallType type, int durationSeconds, int gapSec)
    {
        _now = _now.AddSeconds(gapSec);
        var message = new Message
        {
            MessageId = string.Create(CultureInfo.InvariantCulture, $"m{_nextId++}"),
            FromId = fromId,
            Date = _now,
            Text = string.Empty,
            Call = new Call { Type = type, Duration = durationSeconds },
        };
        _messages.Add(message);
        return message.MessageId;
    }

    private static string Other(string userId) => userId == AliceId ? BobId : AliceId;
}
