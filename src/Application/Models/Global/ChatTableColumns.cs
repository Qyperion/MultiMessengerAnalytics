using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis;

namespace MultiMessengerAnalytics.Application.Models.Global;

[Flags]
public enum ChatTableScopes
{
    None = 0,
    Private = 1,
    Groups = 2,
    Both = Private | Groups,
}

/// <param name="Key">Stable: it is written into the page URL.</param>
/// <param name="WidthPx">The narrowest readable width; the table stretches columns to fill its card.</param>
public sealed record ChatTableColumn(
    string Key, string Title, int WidthPx, ChatTableScopes OfferedIn, ChatTableScopes ShownByDefaultIn)
{
    public string Width => CssPx.Of(WidthPx);

    /// <summary>The kinds of data its values stand on, which not every source gives.</summary>
    public SourceData Needs { get; init; }
}

/// <summary>Each scope's default set must fit a FullHD viewport without scrolling; the Chat column is pinned.</summary>
public static class ChatTableColumns
{
    public const int ChatColumnWidthPx = 220;

    // A narrow header breaks before the side order, never inside it, so no title runs to a third line.
    private const string MeThem = "(me\u00A0/\u00A0them)";

    public const string Messages = "messages";
    public const string CharsShare = "chars";
    public const string MyShare = "myShare";
    public const string Participants = "participants";
    public const string MyRank = "myRank";
    public const string GroupGini = "groupGini";
    public const string AverageLength = "avgLen";
    public const string VocabularyRichness = "richness";
    public const string MessagesPerActiveDay = "perDay";
    public const string Burstiness = "burstiness";
    public const string Media = "media";
    public const string Calls = "calls";
    public const string VoiceAndVideo = "voice";
    public const string Reactions = "reactions";
    public const string SharedGroups = "sharedGroups";

    /// <summary>The shared groups named under their number.</summary>
    public const int NamedSharedGroups = 2;
    public const string Balance = "balance";
    public const string Initiative = "initiative";
    public const string Response = "response";
    public const string Questions = "questions";
    public const string Streak = "streak";
    public const string First = "first";
    public const string Last = "last";
    public const string Recency = "recency";

    /// <summary>In table order.</summary>
    public static IReadOnlyList<ChatTableColumn> All { get; } =
    [
        new(Messages, "Messages", 95, ChatTableScopes.Both, ChatTableScopes.Both),
        new(CharsShare, "Chars %", 100, ChatTableScopes.Both, ChatTableScopes.Private),
        new(MyShare, "My share", 110, ChatTableScopes.Both, ChatTableScopes.Both),
        new(Participants, "Participants", 125, ChatTableScopes.Groups, ChatTableScopes.Groups),
        new(MyRank, "My rank", 85, ChatTableScopes.Groups, ChatTableScopes.Groups),
        new(GroupGini, "Concentration (Gini)", 125, ChatTableScopes.Groups, ChatTableScopes.Groups),
        new(AverageLength, $"Avg length {MeThem}", 115, ChatTableScopes.Both, ChatTableScopes.Both),
        new(VocabularyRichness, $"Vocabulary richness {MeThem}", 135, ChatTableScopes.Private, ChatTableScopes.None),
        new(MessagesPerActiveDay, "Messages per active day", 120, ChatTableScopes.Both, ChatTableScopes.Both),
        new(Burstiness, "Burstiness within a day", 140, ChatTableScopes.Both, ChatTableScopes.None),
        new(Media, "Media", 85, ChatTableScopes.Both, ChatTableScopes.Both),
        new(Calls, "Calls", 115, ChatTableScopes.Private, ChatTableScopes.Private) { Needs = SourceData.Calls },
        new(VoiceAndVideo, "Voice/video", 110, ChatTableScopes.Both, ChatTableScopes.None) { Needs = SourceData.MediaDetails },
        new(Reactions, "Reactions", 100, ChatTableScopes.Both, ChatTableScopes.None) { Needs = SourceData.Reactions },
        new(SharedGroups, "Shared groups", 125, ChatTableScopes.Private, ChatTableScopes.Private),
        // Balance is an N=2 reciprocity, meaningless in a group, where the Gini measures evenness.
        new(Balance, "Balance", 95, ChatTableScopes.Private, ChatTableScopes.None),
        new(Initiative, "My initiative", 130, ChatTableScopes.Both, ChatTableScopes.Both),
        new(Response, $"Response {MeThem}", 140, ChatTableScopes.Both, ChatTableScopes.Both),
        new(Questions, "Questions", 110, ChatTableScopes.Both, ChatTableScopes.None),
        new(Streak, "Longest streak", 145, ChatTableScopes.Both, ChatTableScopes.None),
        new(First, "First", 95, ChatTableScopes.Both, ChatTableScopes.None),
        new(Last, "Last", 95, ChatTableScopes.Both, ChatTableScopes.Both),
        new(Recency, "Recency", 105, ChatTableScopes.Both, ChatTableScopes.Both),
    ];

    private static readonly Dictionary<string, ChatTableColumn> ByKey =
        All.ToDictionary(column => column.Key, StringComparer.Ordinal);

    public static ChatTableColumn Get(string key) => ByKey[key];

    public const string ParticipantsHint =
        "All-time message authors — the population “My rank” ranks over, departed members included.";

    public static string? HintOf(string key, bool isGroup, MetricHelpContext context) => key switch
    {
        CharsShare =>
            "This chat's share of all characters, out of every summarized chat in the shown scope — private chats or groups.",
        MyShare => "My share of this chat's messages.",
        Participants => ParticipantsHint,
        GroupGini => MetricHelp.Hint(MetricKey.ContributionConcentration, context),
        AverageLength => isGroup
            ? "Characters per text message: mine / everyone else's together."
            : "Characters per text message: mine / theirs.",
        VocabularyRichness => "Mine / theirs. " + MetricHelp.Hint(MetricKey.VocabularyRichness, context),
        MessagesPerActiveDay => MetricHelp.Hint(MetricKey.MessagesPerActiveDay, context),
        Burstiness => MetricHelp.Hint(MetricKey.Burstiness, context),
        Balance => MetricHelp.Hint(MetricKey.BalanceScore, context),
        Initiative => MetricHelp.Hint(MetricKey.MyInitiative, context),
        Response => ResponseHint(isGroup, context.Configuration.SessionPauseThreshold),
        Questions => MetricHelp.Hint(MetricKey.QuestionRate, context),
        Streak => MetricHelp.Hint(MetricKey.LongestStreak, context),
        Recency => MetricHelp.Hint(MetricKey.ChatRecency, context),
        SharedGroups => "In how many of my groups this person wrote, matched by their account among the authors kept in the " +
            $"Global summaries of my groups; under the number, the {NumberFormat.InWords(NamedSharedGroups)} where they wrote most.",
        _ => null,
    };

    private static string ResponseHint(bool isGroup, TimeSpan sessionPause)
    {
        string sides = isGroup ? "mine / the typical member's" : "mine / theirs";
        return $"Median time to answer within a conversation: {sides}. After a pause of " +
            $"{ThresholdFormat.Duration(sessionPause)} or more a new conversation starts, so that message is not an answer.";
    }

    /// <param name="known">What the session's source tells.</param>
    /// <param name="hasGroupsInCommon">Whether anyone of the private chats also wrote in a summarized group.</param>
    public static IReadOnlyList<ChatTableColumn> OfferedIn(
        bool isGroup, SourceData known = SourceData.All, bool hasGroupsInCommon = true) =>
        [.. All.Where(column => column.OfferedIn.HasFlag(ScopeOf(isGroup))
            && known.HasFlag(column.Needs)
            && (hasGroupsInCommon || column.Key != SharedGroups))];

    public static IReadOnlyList<string> DefaultKeys(
        bool isGroup, SourceData known = SourceData.All, bool hasGroupsInCommon = true) =>
        [.. OfferedIn(isGroup, known, hasGroupsInCommon)
            .Where(column => column.ShownByDefaultIn.HasFlag(ScopeOf(isGroup)))
            .Select(column => column.Key)];

    /// <summary>Null for the default set of what is offered, so a default view never carries a selection.</summary>
    public static IReadOnlyList<string>? Normalize(
        bool isGroup, IEnumerable<string>? selectedKeys, SourceData known = SourceData.All, bool hasGroupsInCommon = true)
    {
        if (selectedKeys is null)
            return null;

        var selected = selectedKeys.ToHashSet(StringComparer.Ordinal);
        IReadOnlyList<string> shown =
            [.. OfferedIn(isGroup, known, hasGroupsInCommon).Select(column => column.Key).Where(selected.Contains)];
        return shown.SequenceEqual(DefaultKeys(isGroup, known, hasGroupsInCommon)) ? null : shown;
    }

    public static IReadOnlySet<string> VisibleKeys(
        bool isGroup, IEnumerable<string>? selectedKeys, SourceData known = SourceData.All, bool hasGroupsInCommon = true) =>
        (Normalize(isGroup, selectedKeys, known, hasGroupsInCommon) ?? DefaultKeys(isGroup, known, hasGroupsInCommon))
            .ToHashSet(StringComparer.Ordinal);

    public static int TotalWidthPx(IReadOnlySet<string> visibleKeys) =>
        ChatColumnWidthPx + All.Where(column => visibleKeys.Contains(column.Key)).Sum(column => column.WidthPx);

    private const char QuerySeparator = ',';

    /// <summary>An empty value is a real selection: the Chat column alone.</summary>
    public static IReadOnlyList<string>? ParseQueryValue(string? value) =>
        value?.Split(QuerySeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    public static string ToQueryValue(IEnumerable<string> selectedKeys) => string.Join(QuerySeparator, selectedKeys);

    private static ChatTableScopes ScopeOf(bool isGroup) => isGroup ? ChatTableScopes.Groups : ChatTableScopes.Private;
}
