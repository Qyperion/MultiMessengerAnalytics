using ApexCharts;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Messages;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Engagement;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;
using MultiMessengerAnalytics.Domain.Models;

using System.Globalization;

using static MultiMessengerAnalytics.Application.Charting.ApexChartOptionsFactory;

namespace MultiMessengerAnalytics.Application.Pages.StatisticTabs;

/// <summary>Not offered when the source has no reactions.</summary>
public class ReactionStatisticsTabComponent : StatisticsTabBase
{
    protected string NoReactionsText => $"No reactions {InChatOrPeriod}.";

    private static ReactionStatistics ReactionsOf(UserMessagesStatistics stats) =>
        stats.ReactionStatistics ?? throw new InvalidOperationException("The source has no reactions.");

    protected ReactionStatistics AllReactions => ReactionsOf(AllUsersStatistics);

    protected GroupBreakdown ReactionsBreakdown => BuildBreakdown(
        nameof(ReactionsBreakdown),
        rankMetric: user => ReactionsOf(user).TotalReactions,
        columns:
        [
            BreakdownColumn.Sum("Reactions received", u => ReactionsOf(u).TotalReactions),
            BreakdownColumn.Sum("Messages with reactions", u => ReactionsOf(u).MessagesWithReactions),
            BreakdownColumn.PerMember("With reactions %", u => ReactionsOf(u).MessagesWithReactionsPercentage, NumberFormat.PercentValue),
            .. ShownIf(StacksReactions,
                BreakdownColumn.PerMember("Avg per reacted message", u => ReactionsOf(u).AverageReactionsPerMessage, NumberFormat.Average)),
        ]);

    /// <summary>With one reaction at most on a message, every mean per reacted message is 1 and the maximum 1: those
    /// rows and columns are left out.</summary>
    protected bool StacksReactions => AllReactions.HasMessagesWithSeveralReactions;

    protected IReadOnlyList<ReactionsByTypeRow> ReactionsByType => GetOrCompute(nameof(ReactionsByType),
        () => ReactionsByTypeRows.Build(AllReactions.ReactionsByType));

    protected static string FormatAverageReactions(ReactionsByTypeRow row) =>
        row.AverageReactionsPerMessage is { } average ? NumberFormat.Average(average) : Placeholder.Missing;

    protected static string FormatTopReaction(ReactionsByTypeRow row) => row.TopReaction switch
    {
        null => Placeholder.Missing,
        { } top => ReactionLabel.Glyph(top.Emoji, top.IsCustomEmoji),
    };

    /// <param name="MemberId">Null on the whole chat's row.</param>
    public sealed record ReactionKindRow(string Key, string Name, string? MemberId, string Direction, ReactionKindCounts Counts);

    // A direction every row shares tells nothing.
    protected bool ShowsKindDirections => GetOrCompute(nameof(ShowsKindDirections), () =>
        KindRows.Select(row => row.Direction).Distinct().Count() > 1);

    protected string KindLabel(ReactionKindRow row) => ShowsKindDirections ? $"{row.Name} · {row.Direction}" : row.Name;

    private IEnumerable<UserMessagesStatistics> KindScopes => IsGroup
        ? [AllUsersStatistics, .. TopMembersByMessages()]
        : HasOneParticipant ? UsersStatistics : [.. UsersStatistics, AllUsersStatistics];

    protected IReadOnlyList<ReactionKindRow> KindRows => GetOrCompute(nameof(KindRows), () =>
    {
        var rows = new List<ReactionKindRow>();
        foreach (var scope in KindScopes)
        {
            string name = MemberDisplayName.OfScope(scope);
            string? memberId = scope.User is null ? null : ResolveMemberId(scope);
            string key = memberId ?? ChartStatistics.AllSeriesName;

            var received = ReactionsOf(scope).ReceivedByKind;
            if (received.Total > 0)
                rows.Add(new ReactionKindRow($"{key}:received", name, memberId, "received", received));

            // The whole chat gives what it receives, and in a pair one side gives what the other receives: only a group
            // member's own reactions are worth a second bar.
            var given = !IsGroup || scope.User is null ? ReactionKindCounts.Empty : GivenBy(scope).Kinds;
            if (given.Total > 0)
                rows.Add(new ReactionKindRow($"{key}:given", name, memberId, "given", given));
        }
        return (IReadOnlyList<ReactionKindRow>)rows;
    });

    protected IReadOnlyList<ReactionKind> ShownKinds => GetOrCompute(nameof(ShownKinds), () =>
        (IReadOnlyList<ReactionKind>)ReactionKinds.All.Where(kind => KindRows.Any(row => row.Counts[kind] > 0)).ToList());

    /// <summary>The rows with enough reactions for their kinds' shares; the table counts every row.</summary>
    protected IReadOnlyList<ReactionKindRow> KindBarRows => GetOrCompute(nameof(KindBarRows), () => (IReadOnlyList<ReactionKindRow>)
        [.. KindRows.Where(row => row.Counts.Total >= StatisticsConstants.Reactions.MinReactionsForKindShares)]);

    protected IReadOnlyList<ReactionKind> BarKinds => GetOrCompute(nameof(BarKinds), () =>
        (IReadOnlyList<ReactionKind>)ReactionKinds.All.Where(kind => KindBarRows.Any(row => row.Counts[kind] > 0)).ToList());

    protected static string KindsHint => MetricHelp.Hint(MetricKey.ReactionKinds);

    protected string KindsNote => (IsGroup
        ? "Each bar splits the reactions a member received on their messages, or gave where the source names who reacted, " +
          $"into kinds {InChatOrPeriod}."
        : $"Each bar splits the reactions a person received on their messages into kinds {InChatOrPeriod}.") +
        (KindBarRows.Count < KindRows.Count ? " " + FewReactionsNote : "");

    private string FewReactionsNote => KindBarRows.Count == 0
        ? $"No one has {NumberFormat.Integer(StatisticsConstants.Reactions.MinReactionsForKindShares)} reactions to split, so the table only counts them."
        : $"Fewer than {NumberFormat.Integer(StatisticsConstants.Reactions.MinReactionsForKindShares)} reactions get no bar, only their counts below.";

    protected static decimal KindShare(ReactionKindRow row, ReactionKind kind) =>
        RoundChartValue(row.Counts.ShareOf(kind) * 100, 1);

    private const int MinLabeledSharePercent = 7;

    private static readonly string KindShareLabel = $$"""
        function(val) {
            return typeof val === 'number' && val >= {{MinLabeledSharePercent}} ? regionalFormat.number(val, 0) + '%' : '';
        }
        """;

    protected ApexChartOptions<ReactionKindRow> KindChartOptions => GetOrCompute(nameof(KindChartOptions), () =>
    {
        var options = CreateChartOptions<ReactionKindRow>(
            [.. BarKinds.Select(ReactionKindColors.Of)], xAxisTitle: "Share of reactions", stacked: true, horizontalBar: true);
        options.Xaxis.Max = 100;
        options.Xaxis.Labels.Formatter = ApexFormatterJs.PercentAxis;
        options.Tooltip.Y = new TooltipY { Formatter = ApexFormatterJs.PercentUpToDecimals(1) };
        options.DataLabels = new DataLabels { Enabled = true, Formatter = KindShareLabel };
        options.PlotOptions.Bar.BarHeight = KindBarThickness;
        options.Yaxis = [new YAxis { Labels = new YAxisLabels { MaxWidth = KindLabelMaxWidthPx } }];
        return options;
    });

    private const string KindBarThickness = "70%";
    private const int KindLabelMaxWidthPx = 320;
    private const int KindChartChromePx = 110;
    private const int KindChartRowPitchPx = 30;

    protected int KindChartHeight => RowChartHeight(KindBarRows.Count, KindChartChromePx, KindChartRowPitchPx);

    protected IReadOnlyList<YearReactionKinds> KindYears => GetOrCompute(nameof(KindYears), () => (IReadOnlyList<YearReactionKinds>)
        AllReactions.ReceivedByYear
            .Where(year => ShownPeriod.HoldsADayOf(year.Year) && year.Counts.Total >= StatisticsConstants.Reactions.MinReactionsForKindShares)
            .ToList());

    protected static string YearLabel(YearReactionKinds year) => year.Year.ToString(CultureInfo.InvariantCulture);

    protected PartialPeriodMarks KindYearPartialPeriods =>
        GetOrCompute(nameof(KindYearPartialPeriods), () => YearlyPartialPeriods(KindYears.Select(year => year.Year)));

    protected bool HasKindYears => KindYears.Count > 1;

    protected IReadOnlyList<ReactionKind> YearKinds => GetOrCompute(nameof(YearKinds), () =>
        (IReadOnlyList<ReactionKind>)ReactionKinds.All.Where(kind => KindYears.Any(year => year.Counts[kind] > 0)).ToList());

    protected string KindYearsNote =>
        $"The whole chat's reactions by kind, in the years with at least {StatisticsConstants.Reactions.MinReactionsForKindShares} reactions.";

    protected static decimal KindYearShare(YearReactionKinds year, ReactionKind kind) =>
        RoundChartValue(year.Counts.ShareOf(kind) * 100, 1);

    protected ApexChartOptions<YearReactionKinds> KindYearChartOptions => GetOrCompute(nameof(KindYearChartOptions), () =>
    {
        var options = CreateChartOptions<YearReactionKinds>([.. YearKinds.Select(ReactionKindColors.Of)], stacked: true);
        options.Yaxis = [new YAxis { Max = 100, Labels = new YAxisLabels { Formatter = ApexFormatterJs.PercentAxis } }];
        options.Tooltip.Y = new TooltipY { Formatter = ApexFormatterJs.PercentUpToDecimals(1) };
        options.DataLabels = new DataLabels { Enabled = true, Formatter = KindShareLabel };
        return MarkPartialPeriods(options, KindYearPartialPeriods);
    });

    private ReactionsGiven GivenBy(UserMessagesStatistics scope) => Statistics.GivenReactions switch
    {
        null => ReactionsGiven.None,
        { } given when scope.User is null => given.All,
        { } given => given.Of(ResolveMemberId(scope)),
    };

    protected GivenReactionStatistics? GivenReactions => Statistics.GivenReactions;

    private const double PartialCoverageBelow = 0.5;

    protected bool IsPartialCoverage => GivenReactions is { } given && given.Coverage < 1;

    protected bool IsLowCoverage => GivenReactions is { } given && given.Coverage < PartialCoverageBelow;

    protected string CoverageText => GivenReactions is { } given
        ? $"{NumberFormat.Integer(given.ReactionsWithKnownReactor)} of {NumberFormat.Quantity(given.TotalReactions, "reaction")} have a known " +
          $"reactor ({NumberFormat.Percent(given.Coverage)}); reactions given count only those, and none on the giver's own message."
        : string.Empty;

    /// <param name="Share">0..1 of the reactions both gave.</param>
    public sealed record GivenSide(string Name, string Color, int Given, double Share, string MostGiven)
    {
        public string Label => $"{Name} · {NumberFormat.Integer(Given)} · {NumberFormat.Percent(Share)}";

        public string PartStyle => $"width:{CssPercent.Of(Share * 100)};background:{Color};";
    }

    public sealed record GivenPair(GivenSide First, GivenSide Second);

    /// <summary>Only for two people, and only once a reaction with a known reactor exists: in a group the member table of
    /// Interactions → Reactions tells who gives.</summary>
    protected GivenPair? Givers => GetOrCompute(nameof(Givers), BuildGivers);

    private GivenPair? BuildGivers()
    {
        if (IsGroup || UsersStatistics.Count != 2 || GivenReactions is not { All.Total: > 0 })
            return null;

        int total = GivenBy(UsersStatistics[0]).Total + GivenBy(UsersStatistics[1]).Total;
        if (total == 0)
            return null;

        GivenSide Side(UserMessagesStatistics person)
        {
            string memberId = ResolveMemberId(person);
            var given = GivenBy(person);
            return new GivenSide(ResolveMemberName(person), ColorOfMember(memberId), given.Total,
                (double)given.Total / total, ReactionLabel.Ranked(given.MostGiven(StatisticsDisplayConstants.Reactions.MostGivenShown)));
        }

        return new GivenPair(Side(UsersStatistics[0]), Side(UsersStatistics[1]));
    }

    protected string GivenNote => $"The reactions each person gave {InChatOrPeriod}.";

    protected string GenerositySentence(GivenPair pair)
    {
        var (more, less) = pair.First.Given >= pair.Second.Given ? (pair.First, pair.Second) : (pair.Second, pair.First);
        if (less.Given == 0)
            return $"Only {more.Name} gives reactions.";
        return more.Given == less.Given
            ? $"{more.Name} and {less.Name} give as many reactions."
            : $"{more.Name} gives {NumberFormat.Times(more.Given, less.Given)} as many reactions as {less.Name}.";
    }

    /// <param name="Picture">Null for a voice message, which has none.</param>
    public sealed record ReactedMediaRow(
        int Rank, string Type, string Day, string UserId, string Name, string Caption, string Reactions,
        ConversationTarget? Target, MessagePlace? Picture);

    private MostReactedMediaStatistics? ReactedMedia => Statistics.MostReactedMedia;

    // default!: set by the framework before the first render.
    [Inject] protected MediaPreviews Previews { get; set; } = default!;

    protected bool ShowsPreviews => Previews.IsOffered;

    protected const string MediaPreviewColumnWidth = "104px";

    private static readonly HashSet<MediaType> PicturedMedia = [MediaType.Photo, MediaType.Video, MediaType.Gif, MediaType.VideoMsg];

    private MessagePlace? PictureOf(Message message) => PicturedMedia.Contains(message.Media.Type)
        ? new MessagePlace(Statistics.DialogKind.ToConversationKind(), Statistics.TargetDialogId, message.MessageId)
        : null;

    protected IReadOnlyList<ReactedMediaRow> ReactedMediaRows => GetOrCompute(nameof(ReactedMediaRows), () =>
        (IReadOnlyList<ReactedMediaRow>)(ReactedMedia?.Top ?? [])
            .Select((reacted, index) =>
            {
                string type = MediaTypeLabels.Singular(reacted.Message.Media.Type);
                return new ReactedMediaRow(
                    index + 1,
                    type,
                    DayLabel(reacted.Message.Date),
                    reacted.Message.FromId,
                    ResolveUserName(reacted.Message.FromId),
                    TextPreview.Of(reacted.Message.Text) is { Length: > 0 } caption ? caption : Placeholder.Missing,
                    ReactionLabel.Ranked(reacted.Message.Reactions.RankByEmoji()),
                    ContextAt(reacted.Message.MessageId, $"{type} with {NumberFormat.Quantity(reacted.Reactions, "reaction")}"),
                    PictureOf(reacted.Message));
            })
            .ToList());

    protected string ReactedMediaNote => ReactedMedia is { } media
        ? $"{NumberFormat.Quantity(media.Reacted, "media file")} {(media.Reacted == 1 ? "has" : "have")} a reaction {InChatOrPeriod}; " +
          $"{NumberFormat.Integer(media.Eligible)} {(media.Eligible == 1 ? "has" : "have")} at least " +
          $"{StatisticsConstants.Reactions.MinReactionsForMostReactedMedia}" +
          (media.Eligible > media.Top.Count ? $", and these are the {NumberFormat.Integer(media.Top.Count)} most reacted." : ".")
        : string.Empty;

    protected IReadOnlyList<TableStatItem> TableStats => GetOrCompute(nameof(TableStats), BuildTableStats);

    private IReadOnlyList<TableStatItem> BuildTableStats()
    {
        var customEmoji = AppState.Services.CustomReactionEmoji;
        IEnumerable<TableStatItem> common = StacksReactions ? CommonStats : CommonStats.Except(PerReactedMessageStats);
        return customEmoji is null ? [.. common] : [.. common, .. CustomEmojiStats(customEmoji)];
    }

    private static readonly TableStatItem AveragePerReactedMessage =
        TableStatItem.Measure("Average reactions per reacted message", stats => ReactionsOf(stats).AverageReactionsPerMessage, NumberFormat.Average);

    private static readonly TableStatItem MaxOnAMessage =
        CountStat("Max reactions on a message", stats => ReactionsOf(stats).MaxReactionsOnMessage);

    private static readonly TableStatItem[] PerReactedMessageStats = [AveragePerReactedMessage, MaxOnAMessage];

    private static readonly TableStatItem[] CommonStats =
    [
        CountStat("Total messages", stats => ReactionsOf(stats).TotalMessages),
        PairStatRows.ReactionsReceived,
        CountStat("Messages with reactions", stats => ReactionsOf(stats).MessagesWithReactions),
        Stat("Messages with reactions %", stats => NumberFormat.PercentValue(ReactionsOf(stats).MessagesWithReactionsPercentage),
            magnitude: stats => ReactionsOf(stats).MessagesWithReactionsPercentage),
        AveragePerReactedMessage,
        MaxOnAMessage,
        CountStat("Unique reaction types", stats => ReactionsOf(stats).UniqueReactionTypes),
    ];

    private static TableStatItem[] CustomEmojiStats(string customEmoji) =>
    [
        CountStat("Standard emoji reactions", stats => ReactionsOf(stats).StandardEmojiReactions),
        CountStat("Custom emoji reactions", stats => ReactionsOf(stats).CustomEmojiReactions,
            tooltip: $"Reactions using {customEmoji}. They have no standard Unicode glyph, so they appear as {ReactionLabel.CustomEmojiGlyph} on this tab; everything else is a standard emoji."),
        TableStatItem.Measure("Custom emoji %", stats => ReactionsOf(stats).CustomEmojiPercentage, NumberFormat.PercentValue,
            $"Share of all reactions that use {customEmoji} rather than standard ones."),
    ];
}
