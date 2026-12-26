using MultiMessengerAnalytics.Application.Components.Visual;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Membership;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;
using MultiMessengerAnalytics.Domain.Utilities.Extensions;

namespace MultiMessengerAnalytics.Application.Models.Global;

/// <summary>Raw values: <see cref="ChatTableOrder"/> sorts on them and the markup formats them.</summary>
public sealed record ChatRowVm
{
    public required string ChatKey { get; init; }
    public required string DialogId { get; init; }
    public required string Name { get; init; }
    public bool IsBelowFloor { get; init; }
    public RecencyClass Recency { get; init; }

    public int MessagesCount { get; init; }
    public double MessagesSharePercentage { get; init; }
    public double CharsSharePercentage { get; init; }

    /// <summary>0..100 of the whole-dialog messages, so it reconciles with the per-dialog page.</summary>
    public double MyMessagesSharePercentage { get; init; }

    /// <summary>Characters per text message; null for a side that wrote no text.</summary>
    public double? MyAverageMessageLength { get; init; }

    public double? TheirAverageMessageLength { get; init; }

    /// <summary>MATTR, 0..1; null below its window of words.</summary>
    public double? MyVocabularyRichness { get; init; }

    public double? TheirVocabularyRichness { get; init; }
    public double MessagesPerActiveDay { get; init; }

    /// <summary>−1..1; null below the pauses it needs.</summary>
    public double? BurstinessWithinDay { get; init; }
    public int MediaCount { get; init; }
    public int CallsCount { get; init; }

    /// <summary>Null where calls were answered but none kept its length.</summary>
    public long? CallSeconds { get; init; }
    public int VoiceNotesCount { get; init; }
    public long VoiceTalkSeconds { get; init; }
    public int ReactionsCount { get; init; }

    /// <summary>In [0..1].</summary>
    public double BalanceScore { get; init; }

    public double? InitiativeSharePercentage { get; init; }
    public TimeSpan? MyTurnGapMedian { get; init; }
    public TimeSpan? TheirTurnGapMedian { get; init; }
    public double? QuestionRatePercentage { get; init; }
    public int LongestStreakDays { get; init; }
    public DateTime FirstMessageDate { get; init; }
    public DateTime LastMessageDate { get; init; }

    /// <summary>Everyone who ever wrote, not the current roster.</summary>
    public int? ParticipantsCount { get; init; }

    /// <summary>1-based.</summary>
    public int? OwnerMessagesRank { get; init; }

    public double? GroupGini { get; init; }

    /// <summary>Null for a group, my own chat or a person in none of my summarized groups.</summary>
    public int? SharedGroupsCount { get; init; }

    /// <summary>Where the person wrote most first.</summary>
    public IReadOnlyList<string> SharedGroupNames { get; init; } = [];
}

public sealed record ChatLifespanPoint(
    string Name, DateTime FirstMessageDate, DateTime LastMessageDate, int MessagesCount, RecencyClass Recency);

/// <param name="ShowsTable">Off when the "All chats" table already lists the metric's columns per chat.</param>
public sealed record ChatRankMetric(
    string Key,
    string Label,
    string BarValueAxisTitle,
    Func<ChatComparisonRow, double> Metric,
    IReadOnlyList<ChatBreakdownColumn> Columns,
    bool ShowsTable = true)
{
    /// <summary>The kinds of data it stands on, which not every source gives.</summary>
    public SourceData Needs { get; init; }

    public BarValueUnit BarValueUnit { get; init; }

    /// <summary>For a share, which two messages can make perfect: chats under the ranking floor stay out of its ranking,
    /// where a count puts them last by itself and keeps "Others" whole.</summary>
    public bool SkipsFlooredChats { get; init; }
}

public sealed class GlobalChatsView(GlobalAnalysisResult result, GlobalChatNames chatNames)
{
    public GlobalAnalysisResult Result { get; } = result;

    public IReadOnlyList<ChatRowVm> Rows { get; } = result.ChatRows.Select(row => BuildRow(row, chatNames.Of(row))).ToList();

    /// <summary>Floored chats leave the rankings, but their volume still counts toward every total.</summary>
    public int BelowFloorCount => Result.ChatRows.Count(row => row.IsBelowRankingFloor);

    public IReadOnlyList<ChatRowVm> VisibleRows(bool includeBelowFloor) =>
        includeBelowFloor ? Rows : Rows.Where(row => !row.IsBelowFloor).ToList();

    public IReadOnlyList<ChatLifespanPoint> LifespanPoints { get; } = result.ChatRows
        .Where(row => row.Summary.All.MessagesCount > 0)
        .Select(row => new ChatLifespanPoint(
            chatNames.Of(row),
            row.Summary.FirstMessageDate,
            row.Summary.LastMessageDate,
            row.Summary.All.MessagesCount,
            row.Recency))
        .ToList();

    /// <summary>The chats of the lifelines, a cell per month — or quarter, over a history too long for months — read
    /// from the summaries' monthly counts: a chat with new messages not summarized yet ends at its last summarized
    /// month.</summary>
    /// <param name="mostChats">Null for every chat with messages; otherwise that many of the busiest.</param>
    public ActivityStrips ActivityStrips(DayBoundary dayBoundary, int? mostChats)
    {
        var chats = Result.ChatRows.Where(row => row.Summary.All.MessagesCount > 0).ToList();
        var shown = chats.Take(mostChats ?? chats.Count).ToList();
        var active = shown
            .SelectMany(row => row.Summary.All.MonthlyActivity)
            .Where(month => month.MessagesCount > 0)
            .Select(month => month.MonthStart)
            .ToList();
        if (active.Count == 0)
            return Models.ActivityStrips.Of(ActivityChartGrouping.Month, [], []);

        var (first, last) = (active.Min(), active.Max());
        var grouping = Models.ActivityStrips.GroupingFor(first.MonthsUntil(last) + 1);
        var axis = MonthlyActivityAxis.Between(first, last, grouping);
        return Models.ActivityStrips.Of(
            grouping,
            axis.PeriodStarts,
            shown.Select(row => new ActivityStripSource(
                chatNames.Of(row),
                dayBoundary.DayOf(row.Summary.FirstMessageDate),
                axis.Totals(row.Summary.All.MonthlyActivity, month => month.MessagesCount))));
    }

    public const string DefaultRankMetricKey = "messages";
    private const string BalanceMetricKey = "balance";

    private static string ScopeShareHint(string counted) =>
        $"Out of the {counted} of every summarized chat in the shown scope — private chats or groups.";

    /// <summary>In menu order. Balance averages over the "Others" tail: a summed balance is meaningless.</summary>
    public static IReadOnlyList<ChatRankMetric> RankMetrics { get; } =
    [
        new("messages", "Messages", "Messages",
            row => row.Summary.All.MessagesCount,
            [
                new ChatBreakdownColumn("Messages", rows => NumberFormat.Integer(rows.Sum(row => (long)row.Summary.All.MessagesCount)),
                    SortValue: row => row.Summary.All.MessagesCount),
                new ChatBreakdownColumn("Share of all messages", rows => NumberFormat.PercentValue(rows.Sum(row => row.GlobalMessagesSharePercentage)),
                    ScopeShareHint("messages"), row => row.GlobalMessagesSharePercentage),
            ],
            ShowsTable: false),
        new("chars", "Characters", "Characters",
            row => row.Summary.All.CharsCount,
            [
                new ChatBreakdownColumn("Characters", rows => NumberFormat.Integer(rows.Sum(row => row.Summary.All.CharsCount)),
                    SortValue: row => row.Summary.All.CharsCount),
                new ChatBreakdownColumn("Share of all characters", rows => NumberFormat.PercentValue(rows.Sum(row => row.GlobalCharsSharePercentage)),
                    ScopeShareHint("characters"), row => row.GlobalCharsSharePercentage),
            ]),
        new("media", "Media files", "Media files",
            row => row.Summary.All.TotalMediaCount,
            [new ChatBreakdownColumn("Media files", rows => NumberFormat.Integer(rows.Sum(row => (long)row.Summary.All.TotalMediaCount)),
                SortValue: row => row.Summary.All.TotalMediaCount)]),
        new("calls", "Call time", "Call time",
            row => row.Summary.All.CallsDurationSeconds,
            [
                new ChatBreakdownColumn("Calls", rows => NumberFormat.Integer(rows.Sum(row => (long)row.Summary.All.CallsCount)),
                    SortValue: row => row.Summary.All.CallsCount),
                new ChatBreakdownColumn("Call time", rows => DurationFormat.FromSeconds(rows.Sum(row => row.Summary.All.CallsDurationSeconds)),
                    SortValue: row => row.Summary.All.CallsDurationSeconds),
            ]) { Needs = SourceData.Calls | SourceData.CallDurations, BarValueUnit = BarValueUnit.Seconds },
        new("reactions", "Reactions", "Reactions",
            row => row.Summary.All.ReactionsReceivedCount,
            [new ChatBreakdownColumn("Reactions", rows => NumberFormat.Integer(rows.Sum(row => (long)row.Summary.All.ReactionsReceivedCount)),
                SortValue: row => row.Summary.All.ReactionsReceivedCount)]) { Needs = SourceData.Reactions },
        new(BalanceMetricKey, "Balance", "Balance %",
            row => row.Summary.BalanceScore * 100.0,
            [new ChatBreakdownColumn("Balance", rows => NumberFormat.Percent(rows.Average(row => row.Summary.BalanceScore)),
                SortValue: row => row.Summary.BalanceScore)]) { SkipsFlooredChats = true },
    ];

    /// <param name="known">What the session's source tells.</param>
    public static ChatRankMetric RankMetricFor(string key, bool isGroup, SourceData known = SourceData.All)
    {
        var offered = RankMetricsFor(isGroup, known);
        return offered.FirstOrDefault(metric => metric.Key == key) ?? offered[0];
    }

    // Balance is an N=2 reciprocity, meaningless in a group, and a group has no calls: the same rules hide the table's
    // columns. A metric built on a kind of data is offered only where the source tells it.
    public static IReadOnlyList<ChatRankMetric> RankMetricsFor(bool isGroup, SourceData known = SourceData.All)
    {
        if (isGroup)
            return [.. RankMetrics.Where(metric => metric.Key != BalanceMetricKey && (known & ~SourceData.Calls).HasFlag(metric.Needs))];

        return known == SourceData.All ? RankMetrics : [.. RankMetrics.Where(metric => known.HasFlag(metric.Needs))];
    }

    private static ChatRowVm BuildRow(ChatComparisonRow row, string name)
    {
        var summary = row.Summary;
        var all = summary.All;
        return new ChatRowVm
        {
            ChatKey = GlobalPresentationContext.ChatKey(row),
            DialogId = summary.DialogId,
            Name = name,
            IsBelowFloor = row.IsBelowRankingFloor,
            Recency = row.Recency,

            MessagesCount = all.MessagesCount,
            MessagesSharePercentage = row.GlobalMessagesSharePercentage,
            CharsSharePercentage = row.GlobalCharsSharePercentage,
            MyMessagesSharePercentage = summary.OwnerShareOfMessages ?? 0,
            MyAverageMessageLength = summary.Owner.MeanMessageLength,
            TheirAverageMessageLength = summary.Others.MeanMessageLength,
            MyVocabularyRichness = summary.OwnerVocabularyRichness,
            TheirVocabularyRichness = summary.OthersVocabularyRichness,
            MessagesPerActiveDay = row.MessagesPerActiveDay,
            BurstinessWithinDay = summary.BurstinessWithinDay,
            MediaCount = all.TotalMediaCount,
            CallsCount = all.CallsCount,
            CallSeconds = all.CallsDurationUnknown ? null : all.CallsDurationSeconds,
            VoiceNotesCount = all.VoiceMessagesCount + all.VideoMessagesCount,
            VoiceTalkSeconds = (long)all.VoiceAndVideoMessagesDuration.TotalSeconds,
            ReactionsCount = all.ReactionsReceivedCount,
            BalanceScore = summary.BalanceScore,
            InitiativeSharePercentage = summary.OwnerInitiativeSharePercentage,
            MyTurnGapMedian = summary.OwnerTurnGapMedian,
            TheirTurnGapMedian = summary.OthersTurnGapMedian,
            QuestionRatePercentage = summary.QuestionRatePercentage,
            LongestStreakDays = summary.LongestStreakDays,
            FirstMessageDate = summary.FirstMessageDate,
            LastMessageDate = summary.LastMessageDate,
            ParticipantsCount = summary.ParticipantsCount,
            OwnerMessagesRank = summary.OwnerMessagesRank,
            GroupGini = summary.GroupGini,
        };
    }
}
