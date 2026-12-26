using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Domain.DataAnalysis;

using System.Reflection;
using System.Text.RegularExpressions;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.Application.Guards.SourceScan;

namespace MultiMessengerAnalytics.UnitTests.Application.Guards;

/// <summary>The compiler guards the modules that are null when their data is unknown. These members stay plain values
/// that read as zero or empty, so a component showing one must ask whether its source tells that data at all.</summary>
public class SourceDataGuardTests
{
    internal sealed record Rule(SourceData Kind, string[] Members, string[] Askers)
    {
        private readonly Regex _read = new($@"(?<![\w""])(?:{string.Join('|', Members)})\b", RegexOptions.Compiled);

        private readonly Regex _asked = new(
            $@"\b(?:{string.Join('|', Askers.Prepend($@"(?:SourceData|ProviderData)\.{Kind}"))})\b", RegexOptions.Compiled);

        public string? FirstRead(IEnumerable<string> lines) => lines.FirstOrDefault(_read.IsMatch);

        public bool IsAskedIn(IEnumerable<string> lines) => lines.Any(_asked.IsMatch);
    }

    internal static readonly Rule[] Rules =
    [
        new(SourceData.ReplyLinks,
            ["ReplyEdges", "RepliesSentBy", "RepliesReceivedBy", "RepliesSentByUserId", "RepliesReceivedByUserId",
             "ReceivedReplies", "TotalReceivedReplies", "MostRepliedToMessage", "FastestReplier", "LongestThread",
             "ReplyAnsweredPercentage", "ReplyAnswersGiven", "ReplyTrends", "FirstMessageGotReply", "BetweennessByUserId"],
            ["TellsReplies", "ReplyLinksNote"]),
        new(SourceData.Edits, ["EditedMessagesCount"], []),
        new(SourceData.ExactEdits, ["EditedShare"], []),
        new(SourceData.EditDates,
            ["AverageTimeToEditMinutes", "MedianTimeToEditMinutes", "FastestEditMinutes", "SlowestEditMinutes", "QuickEditsCount",
             "LateEditsCount", "EditTimeBuckets"],
            ["TellsEditDates", "EditTimesNote"]),
        new(SourceData.Forwards, ["ForwardedMessagesCount", @"CountStatistics\.ForwardedShare"], []),
        new(SourceData.ForwardDates, [@"(?:Shown|Forwards)\??\.Age", "MedianDays", "ClockSkewCount"], ["ForwardsNote"]),
        new(SourceData.ForwardSources, ["TopSources", "WithSourceInfoCount", "DistinctSourceCount"], ["TellsForwardSources", "ForwardsNote"]),
        new(SourceData.MemberEvents, [@"Statistics\.Membership", "NetChangePoints"], ["TellsMemberEvents"]),
        new(SourceData.Roster, [@"Statistics\.Roster"], ["TellsRoster"]),
        new(SourceData.RosterJoins, ["JoinedDate", "InviterUserId", "TopInviters"], []),
        new(SourceData.TextEntities,
            [@"(?:ChatBots|BotUsage)\.Commands", "CommandsCount", "UsesOf"],
            []),
        new(SourceData.Formatting, ["MessagesWithAnyCount", @"Formatting\.MessagesWith", "ShareWith", "AnyShare"], []),
        new(SourceData.Calls, ["CallStatistics", "TotalCallsCount", "CallsCount", "LongestCall"], ["HasCalls", "HasCallViews"]),
        new(SourceData.CallKinds,
            ["AudioCallsCount", "VideoCallsCount", "AudioCallsDurationSeconds", "VideoCallsDurationSeconds",
             "CompletedAudioCount", "CompletedVideoCount"],
            ["TellsCallKinds", "CallsNote"]),
        new(SourceData.DeclinedCalls, ["DeclinedCallsCount"], ["TellsDeclinedCalls", "CallsNote"]),
        new(SourceData.CallDurations,
            ["TotalDurationSeconds", "AverageCallDurationSeconds", "LongestCallDurationSeconds", "ShortestCallDurationSeconds",
             @"CallStatistics\.DurationBuckets", "GroupCallsDurationSeconds", "AverageGroupCallDurationSeconds",
             "CallsDurationSeconds", "CallSeconds", "LongestCall", "LongestCallSeconds", @"Call\.Duration"],
            ["TellsCallDurations", "CallsNote"]),
        new(SourceData.Albums, ["AlbumsCount"], ["TellsAlbums"]),
        new(SourceData.MediaDetails,
            ["TotalMediaSize", "VoiceMessagesTotalSize", "VideoMessagesTotalSize", "AverageVoiceMessageSize",
             "AverageVideoMessageSize", "VoiceMessagesTotalDuration", "VideoMessagesTotalDuration",
             "AverageVoiceMessageDuration", "AverageVideoMessageDuration", "VoiceAndVideoMessagesDuration",
             "VoiceTalkSeconds", "AudioTotalDuration", "DurationCoveragePercentage", "MediaSizeBytes", @"Media\.Size"],
            ["TellsMediaDetails", "MediaDetailsNote"]),
        new(SourceData.Reactions,
            ["ReactionStatistics", "TotalReceivedReactions", "ReceivedReactions", "TopReceivedReactions", "TopReactions",
             "ReactionsReceivedCount", "MostReactedMessage", "ReactionCoveragePercent", "MeanReactionsPerMessage",
             "ReactionCounts", "ReactionsReceived", "ReactionEdges", "ReactionPairs", "AttributedReactions",
             "ReactionsGivenBy", "ReactionsReceivedBy", "ReactionsGivenByUserId", "ReactionsReceivedAttributedByUserId",
             "TotalReactions", "ReactionsByEmoji", "CustomEmojiReactions", "PaidStarReactions", "ReactedShare", "TopByReactions",
             "MostReactedPost"],
            ["TellsReactions", "ReactionsNote", "EngagementNote"]),
        new(SourceData.Seconds, ["RapidFireMessaging", "MessagesPerHour", "RapidFireMaxGapSeconds"],
            ["TellsSeconds", "SecondsNote", "ShowsRapidFireSettings"]),
        new(SourceData.PeopleContacts, [@"context\.UserName", @"context\.Phone"], ["ShowsContacts"]),
        new(SourceData.StickerPacks, [@"Stickers\.", "TopPacks", "TopStickers", "OwnerStickerPacks"], ["TellsStickerPacks"]),
        new(SourceData.InlineBots, ["ViaBotCount", "ViaBotShare", "MessagesThrough", @"(?:ChatBots|BotUsage)\.Bots"], ["TellsInlineBots"]),
        new(SourceData.Polls, [@"Statistics\.Polls", @"Media\.Poll"], ["TellsPolls"]),
        new(SourceData.PostCounters,
            ["SubscribersCount", "TotalViews", "TotalForwards", "TotalComments", "MedianViews", "MeanViews",
             "TopByViews", "TopByForwards", "TopByComments", "ViewsDistribution", "PostsWithViews", "MostViewedPost"],
            ["HasPostCounters", "PostCountersNote", "ShowsSubscribers"]),
    ];

    private sealed record Allowed(string Component, SourceData Kind, string Reason) : IAllowed<UnaskedRead>
    {
        public bool Excuses(UnaskedRead read) => read.Component == Component && read.Kind == Kind;
    }

    private const string StatisticTabs = "src/Application/Pages/StatisticTabs/";
    private const string ChannelTabs = "src/Application/Pages/ChannelTabs/";

    private static readonly Allowlist<Allowed, UnaskedRead> Allowlist = new(
    [
        new(StatisticTabs + "ForwardsTab.razor", SourceData.Forwards,
            "The page offers this tab only when the source tells forwards."),
        new(StatisticTabs + "InteractionNetworkTab.razor", SourceData.ReplyLinks,
            "The page offers this tab only when the source tells reply links."),
        new(StatisticTabs + "GroupCommunitiesTab.razor", SourceData.ReplyLinks,
            "The page offers this tab only when the source tells reply links."),
        new(StatisticTabs + "GroupInvitesTab.razor", SourceData.RosterJoins,
            "The page offers this tab only when the source tells join dates and inviters and the member list holds an inviter."),
        new(StatisticTabs + "InfluenceTrendsTab.razor", SourceData.ReplyLinks,
            "The received replies only join the reactions to tell whether there is any engagement; a source without reply links counts none."),
        new(StatisticTabs + "ReactionStatisticsTab.razor", SourceData.Reactions,
            "The page offers this tab only when the source has reactions."),
        new(StatisticTabs + "ReactionInsightsTab.razor", SourceData.Reactions,
            "The page offers this tab only when the source has reactions and enough of them name who left them."),
        new("src/Application/Components/Visual/WrappedSlides/ReactionsSlide.razor", SourceData.Reactions,
            "The deck plans this slide only from reactions the year holds, which a source without reactions never has."),
        new("src/Application/Pages/Global/Tabs/GlobalChatsComparisonTab.razor", SourceData.MediaDetails,
            "The table offers this column only where the source tells it: ChatTableColumn.Needs."),
        new(StatisticTabs + "CallStatisticsTab.razor", SourceData.Calls, "The page offers this tab only when the source has calls."),
        new("src/Application/Pages/Global/Tabs/GlobalChatsComparisonTab.razor", SourceData.Calls,
            "The table offers this column only where the source tells it: ChatTableColumn.Needs."),
        new(StatisticTabs + "DebugTab.razor", SourceData.MediaDetails,
            "The debug tab shows the raw values as they arrived, zero or not."),
        new(StatisticTabs + "DebugTab.razor", SourceData.Reactions,
            "The debug tab shows the raw values as they arrived, zero or not."),
        new(ChannelTabs + "ChannelDebugTab.razor", SourceData.PostCounters,
            "The debug tab shows the raw counters as they arrived, zero or not."),
        new(ChannelTabs + "ChannelEngagementTab.razor", SourceData.Reactions, ChannelsTellReactions),
        new(ChannelTabs + "ChannelPostsTab.razor", SourceData.Reactions, ChannelsTellReactions),
        new(ChannelTabs + "ChannelHighlightsTab.razor", SourceData.Reactions, ChannelsTellReactions),
    ]);

    private const string ChannelsTellReactions =
        "Every source with channels tells their reactions, which ProviderDescriptionTests holds.";

    private sealed record UnaskedRead(string Component, SourceData Kind, string Line)
    {
        public override string ToString() => $"{Component} reads {Kind} data without asking: {Line}";
    }

    // A component is its markup and code-behind together: either half may ask.
    private static IEnumerable<IGrouping<string, SourceFile>> Components => Repository
        .Where(file => file.IsApplication && (file.IsRazor || file.IsCodeBehind))
        .GroupBy(file => file.ComponentPath);

    private static IEnumerable<UnaskedRead> UnaskedReads(IEnumerable<SourceFile> component)
    {
        var files = component.ToList();
        var lines = files
            .SelectMany(file => file.Code)
            .Where(line => !line.TrimStart().StartsWith("using ", StringComparison.Ordinal)
                           && !line.TrimStart().StartsWith("@using ", StringComparison.Ordinal))
            .ToList();
        foreach (var rule in Rules)
        {
            if (rule.FirstRead(lines) is { } line && !rule.IsAskedIn(lines))
                yield return new UnaskedRead(files[0].ComponentPath, rule.Kind, Fragment(line));
        }
    }

    private static List<UnaskedRead> Violations() => [.. Components.SelectMany(UnaskedReads)];

    [Fact]
    public void AComponentReadingDataASourceMayNotTell_AsksWhetherItDoes() =>
        Allowlist.Unexcused(Violations()).Should().BeEmpty();

    [Fact]
    public void EveryAllowlistEntry_StillExcusesARead() =>
        Allowlist.Stale(Violations())
            .Should().BeEmpty("an entry for a component that no longer reads the data, or now asks, is stale");

    [Fact]
    public void EveryKindOfData_HasARule() =>
        Rules.Select(rule => rule.Kind).Should().BeEquivalentTo(
            Enum.GetValues<SourceData>().Where(kind => kind is not (SourceData.None or SourceData.All)));

    public static TheoryData<SourceData, string> Reads => new()
    {
        { SourceData.ReplyLinks, "    protected bool HasReplyEdges => Network.ReplyEdges.Count > 0;" },
        { SourceData.Edits, "<KpiCard Title=\"Edited messages\" Value=\"@NumberFormat.Integer(edits.EditedMessagesCount)\" />" },
        { SourceData.ExactEdits, "    private static double Shown(UserMessagesStatistics user) => user.CountStatistics.EditedShare;" },
        { SourceData.EditDates, "<KpiCard Title=\"@QuickEditsTitle\" Value=\"@NumberFormat.Integer(edits.QuickEditsCount)\" />" },
        { SourceData.Forwards, "        rankMetric: user => user.CountStatistics.ForwardedMessagesCount," },
        { SourceData.ForwardDates, "    protected bool HasAgeData => Shown.Age is not null;" },
        { SourceData.ForwardDates, "    protected bool HasAgeData => Statistics.Forwards?.Age is not null;" },
        { SourceData.ForwardDates, "<KpiCard Title=\"Median age\" Value=\"@FormatAgeDays(age.MedianDays)\" />" },
        { SourceData.ForwardSources, "<KpiCard Title=\"Sources\" Value=\"@Integer(DistinctSourceCount)\" />" },
        { SourceData.MemberEvents, "    protected int JoinedCount => Statistics.Membership?.JoinedCount ?? 0;" },
        { SourceData.Roster, "    protected int Listed => Statistics.Roster.Count;" },
        { SourceData.RosterJoins, "        Joined: MetadataOf(member)?.JoinedDate," },
        { SourceData.TextEntities, "        CountStat(\"Bot commands\", stats => stats.BotUsage.CommandsCount)," },
        { SourceData.TextEntities, "    protected bool HasCommands => ChatBots.Commands.Count > 0;" },
        { SourceData.Formatting, "    protected bool HasFormatting => ChatFormatting.MessagesWithAnyCount > 0;" },
        { SourceData.Formatting, "        BreakdownColumn.Sum(entry.Label, u => u.Formatting.MessagesWith(entry.Kind))," },
        { SourceData.Formatting, "        magnitude: s => s.Formatting.ShareWith(entry.Kind))," },
        { SourceData.Calls, "    Max=\"@AllUsersStatistics.CallStatistics.TotalCallsCount\"" },
        { SourceData.CallKinds, "        ScopeStatRow.Count(\"Audio calls\", scope => scope.AudioCallsCount)," },
        { SourceData.DeclinedCalls, "        ScopeStatRow.Count(\"Declined\", scope => scope.DeclinedCallsCount)," },
        { SourceData.CallDurations, "<div>@DurationFormat.FromSeconds(all.CallsDurationSeconds)</div>" },
        { SourceData.Albums, "<KpiCard Title=\"Albums\" Value=\"@NumberFormat.Integer(media.AlbumsCount)\" />" },
        { SourceData.MediaDetails, "<PropertyColumn Title=\"Media size\" Property=\"@(c => c.Media.Size.Bytes)\" />" },
        { SourceData.Reactions, "<EmojiRow Title=\"Most used\" Reactions=\"@Slide.Data.TopReactions\" />" },
        { SourceData.Reactions, "    protected string TotalReactionsValue => NumberFormat.Compact(Engagement.TotalReactions);" },
        { SourceData.Seconds, "    protected RapidFireMessagingAnalysis RapidFire => Statistics.RapidFireMessaging;" },
        { SourceData.PeopleContacts, "<Column Title=\"Username\" TData=\"string\">@UsernameLabel.Of(context.UserName)</Column>" },
        { SourceData.StickerPacks, "        CountStat(\"Stickers sent\", s => s.Stickers.StickersCount)," },
        { SourceData.InlineBots, "        CountStat(\"Sent through a bot\", stats => stats.BotUsage.ViaBotCount)," },
        { SourceData.InlineBots, "        MostBy(user => user.BotUsage.MessagesThrough(bot.BotId))," },
        { SourceData.InlineBots, "    protected IReadOnlyList<BotUse> Bots => ChatBots.Bots;" },
        { SourceData.Polls, "    protected PollStatistics ChatPolls => Statistics.Polls;" },
        { SourceData.PostCounters, "<Column Title=\"Average views\" TData=\"string\">@Compact(context.MeanViews)</Column>" },
    };

    [Theory]
    [MemberData(nameof(Reads))]
    public void AReadWithoutAsking_IsFlagged(SourceData kind, string line) =>
        UnaskedReads([Sample("Pages/StatisticTabs/ProbeTab.razor", line)]).Select(read => read.Kind).Should().Contain(kind);

    [Theory]
    [MemberData(nameof(Reads))]
    public void AReadInAComponentWhoseOtherHalfAsks_IsNot(SourceData kind, string line) =>
        UnaskedReads(
            [
                Sample("Pages/StatisticTabs/ProbeTab.razor", line),
                Sample("Pages/StatisticTabs/ProbeTab.razor.cs", $"    protected bool IsShown => Tells(SourceData.{kind});"),
            ])
            .Select(read => read.Kind).Should().NotContain(kind);

    [Fact]
    public void EveryKindOfData_HasASampleRead() =>
        Reads.Select(row => row.Data.Item1).Distinct().Should().BeEquivalentTo(Rules.Select(rule => rule.Kind));

    // A member renamed or removed leaves its name here reading nothing, and the guard silent about what took its place.
    [Fact]
    public void EveryNameOfARule_IsOfALivingMember()
    {
        // Arrange
        const BindingFlags anyMember =
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
        var living = new[] { typeof(SourceData).Assembly, typeof(MissingDataNotes).Assembly }
            .SelectMany(assembly => assembly.GetTypes())
            .SelectMany(type => type.GetMembers(anyMember))
            .Where(member => member.MemberType is MemberTypes.Property or MemberTypes.Method or MemberTypes.Field)
            .Select(member => member.Name)
            .ToHashSet(StringComparer.Ordinal);

        // Act
        var dead = Rules
            .SelectMany(rule => rule.Members.Concat(rule.Askers).Select(pattern => (rule.Kind, Name: MemberNamedBy(pattern))))
            .Where(named => !living.Contains(named.Name));

        // Assert
        dead.Should().BeEmpty();
    }

    // The last name of a pattern: "Size" of "Media\.Size", "Stickers" of "Stickers\.".
    private static string MemberNamedBy(string pattern) => Regex.Match(pattern, @"\w+(?=(?:\\\.)?$)").Value;
}
