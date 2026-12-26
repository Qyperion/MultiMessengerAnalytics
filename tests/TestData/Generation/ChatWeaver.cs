using MultiMessengerAnalytics.TestData.Scenario;

using System.Globalization;

namespace MultiMessengerAnalytics.TestData.Generation;

/// <summary>Writes one chat's history from its own random stream: talks of a few messages on the days its rate and
/// pace give, each person writing in their own voice, each message with the features its habits give, and whatever a
/// chat plan adds by hand.</summary>
/// <param name="cast">Everyone the world has, so a message can name or forward someone outside the chat.</param>
/// <param name="language">The language everyone writes in here; null where each writes their own.</param>
/// <param name="scale">How many more talks than a small world has.</param>
internal sealed class ChatWeaver(Random random, Cast cast, IReadOnlyList<Person> members, Language? language, Habits habits, double scale)
{
    // The local hour a talk starts at: evenings most, nights least, but none never.
    private static readonly double[] HourWeights = [3, 1.5, 0.6, 0.4, 0.4, 0.4, 1, 3, 5, 5, 4, 4, 6, 6, 4, 4, 5, 7, 8, 9, 10, 10, 8, 5];

    private readonly (string Name, Person? From)[] _forwardSources =
    [
        ("City Notes", null), ("Morning Digest", null), (cast.Played("Gwen").FullName, cast.Played("Gwen")),
        (cast.Played("Owen").FullName, cast.Played("Owen")), ("Hidden Sender", null),
    ];

    private readonly Pace _pace = new(random);
    private readonly List<Entry> _history = [];
    private readonly List<Message> _messages = [];
    private readonly Dictionary<long, (DateTime From, DateTime Until)> _presence = [];
    private int _albums;

    public Random Random => random;

    /// <summary>Set on a channel: its posts carry counters and reactions no one is named for.</summary>
    public bool IsChannel { get; init; }

    public IReadOnlyList<Message> Messages => _messages;

    /// <summary>A member who joins later or leaves writes only while in the chat.</summary>
    public void Present(Person member, DateTime fromUtc, DateTime untilUtc) => _presence[member.Id] = (fromUtc, untilUtc);

    /// <summary>Talks of <paramref name="minLength"/> to <paramref name="maxLength"/> messages, on average
    /// <paramref name="perDay"/> a day as the chat's pace moves it, more at weekends where <paramref name="weekendLift"/>
    /// says so.</summary>
    public void Talks(DateOnly from, DateOnly to, Func<DateOnly, double> perDay, int minLength, int maxLength, double weekendLift = 1.2) =>
        Days(from, to, day => perDay(day) * _pace.On(day), start => Talk(start, random.Next(minLength, maxLength + 1)), weekendLift);

    /// <summary>Does <paramref name="happen"/> at a local time of day, on average <paramref name="perDay"/> times a day.</summary>
    public void Days(DateOnly from, DateOnly to, Func<DateOnly, double> perDay, Action<DateTime> happen, double weekendLift = 1)
    {
        for (var day = from; day <= to; day = day.AddDays(1))
        {
            var weekend = day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
            var count = Poisson(perDay(day) * scale * (weekend ? weekendLift : 1));
            for (var index = 0; index < count; index++)
                happen(StartOn(day));
        }
    }

    /// <summary>A channel's post: longer than a message, often with a link, a hashtag or a photo, and counted.</summary>
    public void Post(Person author, DateTime localAt, DateTime channelStartUtc)
    {
        var at = KyivTime.ToUtc(localAt);
        var text = Sentences(LanguageOf(author), random.Next(2, 5), lineBreaks: 0.4);
        var post = WithMarks(new Message(author, at, text));
        if (random.NextDouble() < habits.Attachments)
            post = post with { Attachment = AttachmentOf(PickWeighted(habits.AttachmentKinds)) };

        var age = (at - channelStartUtc).TotalDays;
        Add(Decorate(post) with
        {
            Counters = new PostCounters(150 + (int)(age * 2) + random.Next(400), random.Next(0, 30), random.Next(0, 20)),
        });
    }

    /// <summary>A call between two people, answered or not.</summary>
    public Call CallBy(Person author, DateTime at, CallKind kind)
    {
        var roll = random.NextDouble();
        var outcome = roll < 0.7 ? CallOutcome.Answered : roll < 0.85 ? CallOutcome.Missed : roll < 0.95 ? CallOutcome.Declined : CallOutcome.Dropped;
        var length = outcome switch
        {
            CallOutcome.Answered => TimeSpan.FromSeconds(random.Next(30, 2700)),
            CallOutcome.Dropped => TimeSpan.FromSeconds(random.Next(10, 600)),
            _ => TimeSpan.Zero,
        };
        return new Call(author, at, kind, outcome, length);
    }

    public Message PollBy(Person author, DateTime at) => new(author, at, string.Empty) { Attachment = AttachmentOf(AttachmentKind.Poll) };

    /// <param name="step">Fixed, for a talk that has to run across a given hour.</param>
    public void Talk(DateTime localStart, int length, TimeSpan? step = null)
    {
        var at = KyivTime.ToUtc(localStart);
        var author = PickAuthor(at, previous: null);
        for (var index = 0; index < length && at <= WorldGenerator.EndUtc && author is not null; index++)
        {
            at = Say(author, at);
            at += step ?? Gap();
            author = PickAuthor(at, author);
        }
    }

    /// <returns>When the last of the messages went out: an album is several.</returns>
    public DateTime Say(Person author, DateTime at)
    {
        if (random.NextDouble() < habits.Attachments)
            return SendAttachment(author, at, PickWeighted(habits.AttachmentKinds));

        var message = WithMarks(new Message(author, at, Compose(author)));
        if (message.Marks.Any(mark => mark.Kind == MarkKind.Link) && random.NextDouble() < 0.5)
            message = message with { Attachment = new Attachment(AttachmentKind.LinkPreview) };

        Add(Decorate(message));
        return at;
    }

    public void Add(Entry entry)
    {
        if (entry.AtUtc > WorldGenerator.EndUtc)
            return;

        _history.Add(entry);
        if (entry is Message message)
            _messages.Add(message);
    }

    /// <summary>Someone who has not written yet says hello soon after they arrive, so everyone in the chat is known by a
    /// message.</summary>
    public void EveryoneWrites(DateTime chatStartUtc)
    {
        var written = _messages.Select(message => message.Author.Id).ToHashSet();
        foreach (var member in members.Where(member => !written.Contains(member.Id)))
        {
            var arrived = _presence.TryGetValue(member.Id, out var stay) ? stay.From : chatStartUtc;
            var hello = Pick(Phrases.Hellos(LanguageOf(member)));
            Add(new Message(member, arrived.AddMinutes(random.Next(5, 600)).AddSeconds(random.Next(1, 60)), hello));
        }
    }

    public Chat Build(long id, ChatKind kind, string name) =>
        new(id, kind, name, members, [.. _history.OrderBy(entry => entry.AtUtc)]);

    public Message? EarlierMessage(DateTime before) =>
        _messages.Where(message => message.AtUtc < before && message.Text.Length > 0).ToList() is { Count: > 0 } earlier
            ? earlier[random.Next(earlier.Count)]
            : null;

    public string Compose(Person author)
    {
        var voice = cast.VoiceOf(author);
        var spoken = LanguageOf(author);
        var text = random.NextDouble() < voice.ShortReplies
            ? Pick(Phrases.Replies(spoken))
            : Sentences(spoken, random.Next(voice.MinSentences, voice.MaxSentences + 1), voice.LineBreaks);

        if (voice.Lowercase)
            text = text.ToLowerInvariant();
        if (random.NextDouble() < voice.Emoji)
            text = $"{text} {Pick(Phrases.Emoji)}";

        return text;
    }

    public T Pick<T>(IReadOnlyList<T> items) => items[random.Next(items.Count)];

    /// <summary>Different sentences, as no one says the same thing twice in one breath; each on a line of its own
    /// as often as <paramref name="lineBreaks"/> says.</summary>
    private string Sentences(Language spoken, int count, double lineBreaks)
    {
        var bank = Phrases.Sentences(spoken);
        var chosen = new List<string>(count);
        while (chosen.Count < count)
        {
            var sentence = Pick(bank);
            if (!chosen.Contains(sentence))
                chosen.Add(sentence);
        }

        return string.Join(count > 1 && random.NextDouble() < lineBreaks ? '\n' : ' ', chosen);
    }

    public DateTime StartOn(DateOnly day)
    {
        var total = HourWeights.Sum();
        var roll = random.NextDouble() * total;
        var hour = 0;
        while (roll > HourWeights[hour])
            roll -= HourWeights[hour++];

        return day.ToDateTime(new TimeOnly(hour, random.Next(60), random.Next(60)));
    }

    private Language LanguageOf(Person author) => language is { } common ? cast.Spoken(common) : cast.VoiceOf(author).Language;

    private TimeSpan Gap()
    {
        var roll = random.NextDouble();
        return roll < 0.7 ? TimeSpan.FromSeconds(random.Next(5, 90))
            : roll < 0.95 ? TimeSpan.FromSeconds(random.Next(60, 480))
            : TimeSpan.FromSeconds(random.Next(600, 2400));
    }

    private Person? PickAuthor(DateTime at, Person? previous)
    {
        var present = members.Where(member => IsPresent(member, at) && !member.IsBot).ToList();
        if (present.Count == 0)
            return null;
        if (previous is not null && present.Count > 1 && present.Contains(previous) && random.NextDouble() < cast.VoiceOf(previous).Streak)
            return previous;

        var others = present.Where(member => member != previous).ToList();
        var candidates = others.Count > 0 ? others : present;
        return PickWeighted(candidates.Select(member => (member, cast.VoiceOf(member).Talk)).ToList());
    }

    private bool IsPresent(Person member, DateTime at) =>
        !_presence.TryGetValue(member.Id, out var stay) || (at >= stay.From && at < stay.Until);

    private T PickWeighted<T>(IReadOnlyList<(T Item, double Weight)> weighted)
    {
        var roll = random.NextDouble() * weighted.Sum(item => item.Weight);
        foreach (var (item, weight) in weighted)
        {
            if (roll < weight)
                return item;
            roll -= weight;
        }

        return weighted[^1].Item;
    }

    private int Poisson(double expected)
    {
        var limit = Math.Exp(-expected);
        var count = 0;
        for (var product = random.NextDouble(); product > limit; product *= random.NextDouble())
            count++;

        return count;
    }

    private Message WithMarks(Message message)
    {
        var text = message.Text;
        List<TextMark> marks = [];
        if (random.NextDouble() < habits.Mentions && MentionFor(message.Author) is { } mentioned)
        {
            var mention = mentioned.Username is { } username ? "@" + username : mentioned.FirstName;
            marks.Add(new TextMark(mentioned.Username is null ? MarkKind.NameMention : MarkKind.Mention, 0, mention.Length) { Person = mentioned });
            text = $"{mention} {text}";
        }

        if (random.NextDouble() < habits.Links)
            text = Append(text, Pick(Phrases.Links), MarkKind.Link, marks);
        if (random.NextDouble() < habits.Hashtags)
            text = Append(text, Pick(Phrases.Hashtags(cast.Languages)), MarkKind.Hashtag, marks);

        return message with { Text = text, Marks = marks };
    }

    private static string Append(string text, string addition, MarkKind kind, List<TextMark> marks)
    {
        marks.Add(new TextMark(kind, text.Length + 1, addition.Length));
        return $"{text} {addition}";
    }

    private Person? MentionFor(Person author)
    {
        var others = members.Where(member => member != author && !member.IsBot).ToList();
        return others.Count > 0 ? Pick(others) : null;
    }

    private Message Decorate(Message message)
    {
        if (random.NextDouble() < habits.Replies && Answerable(message) is { } answered)
            message = message with { Answers = answered };
        if (random.NextDouble() < habits.Forwards)
            message = message with { Forwarded = ForwardOf(message.AtUtc) };
        else if (random.NextDouble() < habits.Edits && message.Text.Length > 0)
            message = message with { EditedAtUtc = message.AtUtc.AddSeconds(random.Next(20, 900)) };
        if (random.NextDouble() < habits.Reactions)
            message = message with { Reactions = ReactionsTo(message) };

        return message;
    }

    private Message? Answerable(Message message)
    {
        var recent = _messages.TakeLast(12).Where(earlier => earlier.Author != message.Author && earlier.AtUtc < message.AtUtc).ToList();
        return recent.Count > 0 ? Pick(recent) : null;
    }

    private Forward ForwardOf(DateTime at)
    {
        var (name, from) = Pick(_forwardSources);
        return new Forward(name, from, at.AddMinutes(-random.Next(30, 60 * 24 * 30)).AddSeconds(-random.Next(60)));
    }

    private List<Reaction> ReactionsTo(Message message)
    {
        if (IsChannel)
            return [new Reaction(Pick(Phrases.ReactionEmoji), [], message.AtUtc.AddMinutes(random.Next(5, 600))) { Unnamed = random.Next(1, 40) }];

        var others = members.Where(member => member != message.Author && !member.IsBot).ToList();
        if (others.Count == 0)
            return [];

        var reactors = others.OrderBy(_ => random.Next()).Take(random.Next(1, Math.Min(4, others.Count) + 1)).ToList();
        var at = message.AtUtc.AddSeconds(random.Next(30, 7200));
        var reaction = random.NextDouble() < 0.04
            ? new Reaction("⭐", reactors, at) { CustomEmojiId = 5_000_000_000 + random.Next(1, 50) }
            : new Reaction(Pick(Phrases.ReactionEmoji), reactors, at);
        return [reaction];
    }

    private DateTime SendAttachment(Person author, DateTime at, AttachmentKind kind)
    {
        var caption = random.NextDouble() < habits.Captions ? Compose(author) : string.Empty;
        if (kind == AttachmentKind.Photo && random.NextDouble() < habits.Albums)
            return SendAlbum(author, at, caption);

        var viaBot = kind == AttachmentKind.Animation && random.NextDouble() < habits.InlineBot ? Cast.GifBot : null;
        Add(Decorate(new Message(author, at, viaBot is null ? caption : string.Empty) { Attachment = AttachmentOf(kind), ViaBot = viaBot }));
        return at;
    }

    private DateTime SendAlbum(Person author, DateTime at, string caption)
    {
        var album = string.Create(CultureInfo.InvariantCulture, $"album-{++_albums}");
        var photos = random.Next(2, 5);
        for (var index = 0; index < photos; index++, at = at.AddSeconds(random.Next(0, 2)))
            Add(new Message(author, at, index == 0 ? caption : string.Empty) { Attachment = AttachmentOf(AttachmentKind.Photo), Album = album });

        return at;
    }

    public Attachment AttachmentOf(AttachmentKind kind) => kind switch
    {
        AttachmentKind.Photo => new(kind) { SizeBytes = random.Next(40_000, 3_000_000) },
        AttachmentKind.Video => Recording(kind, "video.mp4", "video/mp4", 1_000_000, 60_000_000, 5, 240),
        AttachmentKind.VideoMessage => Recording(kind, null, "video/mp4", 300_000, 5_000_000, 3, 60),
        AttachmentKind.VoiceMessage => Recording(kind, null, "audio/ogg", 10_000, 800_000, 2, 180),
        AttachmentKind.Audio => Recording(kind, "song.mp3", "audio/mpeg", 2_000_000, 10_000_000, 120, 360),
        AttachmentKind.Animation => Recording(kind, "animation.mp4", "video/mp4", 100_000, 3_000_000, 1, 8),
        AttachmentKind.File => Document(),
        AttachmentKind.Sticker => new(kind)
        {
            SizeBytes = random.Next(10_000, 60_000),
            MimeType = "image/webp",
            Sticker = new Sticker(Pick(Phrases.Emoji), Pick(Cast.StickerPacks)),
        },
        AttachmentKind.Location => new(kind) { Place = (50.40 + (random.NextDouble() / 10), 30.50 + (random.NextDouble() / 10)) },
        AttachmentKind.Contact => new(kind) { Contact = Pick(cast.People) },
        AttachmentKind.Die => new(kind) { Die = ("🎲", random.Next(1, 7)) },
        AttachmentKind.Poll => new(kind) { Poll = PollOf() },
        _ => new(kind),
    };

    private Attachment Document()
    {
        var (name, mimeType) = Pick(Phrases.Files);
        return new Attachment(AttachmentKind.File) { SizeBytes = random.Next(20_000, 8_000_000), FileName = name, MimeType = mimeType };
    }

    private Attachment Recording(AttachmentKind kind, string? fileName, string mimeType, int minBytes, int maxBytes, int minSeconds, int maxSeconds) =>
        new(kind)
        {
            SizeBytes = random.Next(minBytes, maxBytes),
            Length = TimeSpan.FromSeconds(random.Next(minSeconds, maxSeconds + 1)),
            FileName = fileName,
            MimeType = mimeType,
        };

    private Poll PollOf()
    {
        var (question, options) = Pick(Phrases.Polls(cast.Spoken(language ?? Language.English)));
        var chosen = random.Next(options.Length);
        return new Poll(
            question,
            [.. options.Select((option, index) => new PollOption(option, random.Next(index == chosen ? 1 : 0, Math.Max(2, members.Count / 2)), index == chosen))],
            IsClosed: random.NextDouble() < 0.5);
    }
}
