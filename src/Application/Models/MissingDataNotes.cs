using MultiMessengerAnalytics.ConversationProvider;

namespace MultiMessengerAnalytics.Application.Models;

/// <summary>A tab whose provider does not tell something leaves out what is built on it and says so once, at its top:
/// one sentence, however many kinds of data the tab lacks.</summary>
public static class MissingDataNotes
{
    private const string UnnamedSource = "This source";

    private const string Has = "has";
    private const string DoesNotTell = "does not tell";

    /// <param name="Verb">Kinds sharing a verb share it in a sentence about several.</param>
    /// <param name="WhichMessagesWere">Set on what reads "which messages were …", so two of them fold into one clause.</param>
    /// <param name="Within">The kind this one refines: where that is missing too, its sentence already says this.</param>
    private sealed record Gap(
        ProviderData Kind, string Verb, string Object, string Consequence, string? WhichMessagesWere = null,
        ProviderData Within = ProviderData.None)
    {
        public string Sentence(string source) => $"{source} {Verb} {Object}, {Consequence}.";
    }

    private static readonly IReadOnlyList<Gap> Gaps =
    [
        new(ProviderData.PostCounters, Has, "no views, forwards, comments or subscriber count",
            "so what is built on them is left out"),
        new(ProviderData.Roster, Has, "no member list",
            "so only those who wrote or acted in the chat are counted, without join dates, inviters or ranks"),
        new(ProviderData.RosterJoins, Has, "no join dates or inviters of the members", "so those are left out",
            Within: ProviderData.Roster),
        new(ProviderData.Calls, Has, "no calls", "so what is built on them is left out"),
        new(ProviderData.CallKinds, DoesNotTell, "audio and video calls apart", "so the split between them is left out",
            Within: ProviderData.Calls),
        new(ProviderData.DeclinedCalls, DoesNotTell, "a declined call from a missed one", "so a declined call counts as missed",
            Within: ProviderData.Calls),
        new(ProviderData.CallDurations, Has, "no call durations", "so how long the calls lasted is left out",
            Within: ProviderData.Calls),
        new(ProviderData.Edits, DoesNotTell, "which messages were edited", "so what is built on edits is left out", "edited"),
        new(ProviderData.EditDates, Has, "no edit times", "so how long after sending a message was edited is left out",
            Within: ProviderData.Edits),
        new(ProviderData.ExactEdits, "does not date", "every edit exactly", "so the numbers of edits are a lower bound",
            Within: ProviderData.EditDates),
        new(ProviderData.Albums, Has, "no album ids", "so albums are left out and every photo of one counts on its own"),
        new(ProviderData.Forwards, DoesNotTell, "which messages were forwarded", "so what is built on forwards is left out", "forwarded"),
        new(ProviderData.ForwardSources, DoesNotTell, "where a forwarded message came from", "so the sources of forwards are left out",
            Within: ProviderData.Forwards),
        new(ProviderData.ForwardDates, Has, "no original date of a forwarded message", "so how old the forwards were is left out",
            Within: ProviderData.Forwards),
        new(ProviderData.ReplyLinks, DoesNotTell, "which message a reply answers", "so what is built on replies is left out"),
        new(ProviderData.TextEntities, "does not mark", "links, hashtags or bot commands in the text",
            "so links and hashtags are read from the text itself and the commands are left out"),
        new(ProviderData.Formatting, DoesNotTell, "how a text is formatted", "so formatting is left out"),
        new(ProviderData.MemberEvents, DoesNotTell, "who joined and who left a group", "so what is built on those events is left out"),
        new(ProviderData.MediaDetails, Has, "no file sizes or lengths of voice messages", "so they are left out"),
        new(ProviderData.StickerPacks, DoesNotTell, "which sticker a message holds or its pack",
            "so the favorite stickers and packs are left out"),
        new(ProviderData.InlineBots, DoesNotTell, "which messages were written through a bot", "so the bots are left out"),
        new(ProviderData.Polls, DoesNotTell, "what a poll asked or how it was voted", "so the polls are left out"),
        new(ProviderData.PeopleContacts, Has, "no usernames or phone numbers of other people", "so those columns are left out"),
        new(ProviderData.Reactions, Has, "no reactions", "so what is built on them is left out"),
        new(ProviderData.Seconds, Has, "no seconds in message times",
            "so a gap under a minute reads as under a minute and what is counted in seconds is left out"),
    ];

    /// <summary>Names the source of a chat whose provider tells more in some other chats: what is said of it is not
    /// said of every chat of the provider.</summary>
    public const string ThisChatsSource = "This chat's export";

    /// <summary>The same for a scope of chats where some chat tells less than the others.</summary>
    public const string SomeChatsSource = "At least one chat export in this scope";

    /// <summary>For an imported export that counts no author as the user's own, whatever its provider can tell.</summary>
    public const string NoOwner =
        "This export counts no author as you, so there is nothing to sum up across your chats.";

    /// <param name="data">The kinds a tab lacks, one or several.</param>
    /// <param name="profile">Null before the provider is set.</param>
    /// <param name="sourceName">Names the source in place of the profile's own words.</param>
    public static string For(ProviderData data, ProviderProfile? profile, string? sourceName = null)
    {
        var source = sourceName ?? profile?.SourceName ?? UnnamedSource;
        return Note(data, ProviderData.None, profile, source, source);
    }

    /// <summary>For a scope of chats where some lack only what other chats of the provider tell: what the provider
    /// never tells is said in its own words, what only some chats lack in <paramref name="narrowerSourceName"/>.</summary>
    /// <param name="unknownToProvider">The kinds no chat of the provider tells.</param>
    /// <param name="narrowed">The kinds only some chats of the scope lack.</param>
    public static string For(ProviderData unknownToProvider, ProviderData narrowed, ProviderProfile? profile, string narrowerSourceName) =>
        Note(unknownToProvider, narrowed, profile, profile?.SourceName ?? UnnamedSource, narrowerSourceName);

    private static string Note(ProviderData data, ProviderData narrowed, ProviderProfile? profile, string source, string narrowerSource)
    {
        var all = data | narrowed;
        var missing = Gaps.Where(gap => all.HasFlag(gap.Kind) && !(gap.Within != ProviderData.None && all.HasFlag(gap.Within))).ToList();
        if (missing.Count == 0)
            throw new ArgumentException("A note is about at least one kind of data.", nameof(data));

        var ownNotes = profile?.OwnNotes ?? new Dictionary<ProviderData, string>();
        var general = missing.Where(gap => !ownNotes.ContainsKey(gap.Kind)).ToList();
        var ofProvider = general.Where(gap => !narrowed.HasFlag(gap.Kind)).ToList();
        var ofSomeChats = general.Where(gap => narrowed.HasFlag(gap.Kind)).ToList();

        IEnumerable<string> sentences = (ofProvider, ofSomeChats) switch
        {
            ([], []) => [],
            (_, []) => [OneSentence(source, ofProvider)],
            ([], _) => [OneSentence(narrowerSource, ofSomeChats)],
            _ => [$"{source} {Clauses(ofProvider)}.", $"{narrowerSource} {Clauses(ofSomeChats)}, so what is built on them is left out."],
        };

        return string.Join(' ', sentences.Concat(missing.Where(gap => ownNotes.ContainsKey(gap.Kind)).Select(gap => ownNotes[gap.Kind])));
    }

    private static string OneSentence(string source, IReadOnlyList<Gap> gaps) => gaps is [var only]
        ? only.Sentence(source)
        : $"{source} {Clauses(gaps)}, so what is built on them is left out.";

    // A comma before the last "and" between verbs keeps the next verb from reading as part of the previous object.
    private static string Clauses(IReadOnlyList<Gap> gaps)
    {
        var clauses = gaps.GroupBy(gap => gap.Verb)
            .Select(group => $"{group.Key} {Listed(ObjectsOf(group), group.Key == Has ? "and" : "or")}")
            .ToList();

        return clauses.Count == 1 ? clauses[0] : $"{string.Join(", ", clauses.SkipLast(1))}, and {clauses[^1]}";
    }

    private static List<string> ObjectsOf(IEnumerable<Gap> gaps)
    {
        var all = gaps.ToList();
        var participles = all.Select(gap => gap.WhichMessagesWere).OfType<string>().ToList();
        var objects = new List<string>();
        bool folded = false;

        foreach (var gap in all)
        {
            if (gap.WhichMessagesWere is null)
                objects.Add(gap.Object);
            else if (!folded)
            {
                objects.Add($"which messages were {Listed(participles, "or")}");
                folded = true;
            }
        }

        return objects;
    }

    private static string Listed(IEnumerable<string> items, string conjunction)
    {
        var list = items.ToList();
        if (list.Count == 1)
            return list[0];

        var head = string.Join(", ", list.SkipLast(1));
        return head.Contains($" {conjunction} ", StringComparison.Ordinal)
            ? $"{head}, {conjunction} {list[^1]}"
            : $"{head} {conjunction} {list[^1]}";
    }
}
