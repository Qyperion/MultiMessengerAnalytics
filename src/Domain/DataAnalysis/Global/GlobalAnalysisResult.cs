using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;
using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Global;

/// <summary>Summaries are sorted by (kind, ordinal id) first, so any input order gives the same result.</summary>
public sealed class GlobalAnalysisResult
{
    public GlobalStatisticsOptions Options { get; }

    /// <summary>Most messages first; floored chats are flagged: rankings skip them, totals never do.</summary>
    public IReadOnlyList<ChatComparisonRow> ChatRows { get; } = [];

    public GlobalScope Me { get; }

    public GlobalScope Partners { get; }

    /// <summary>Me and Partners together.</summary>
    public GlobalScope All { get; }

    public CommonWords CommonWords { get; }

    /// <summary>The ranking floor does not apply: concentration describes the population, not a ranking.</summary>
    public double AttentionGini { get; }

    public GlobalRecords Records { get; }

    /// <summary>Ends at the corpus' last active day, not today.</summary>
    public GlobalStreakRecord? CurrentMergedStreak { get; }

    /// <summary>Ascending.</summary>
    public IReadOnlyList<GlobalYearActivity> YearlyActivity { get; } = [];

    public IReadOnlyList<ChatOfTheYearEntry> ChatsOfTheYear { get; } = [];

    /// <summary>Of the private chats only, so a group scope has none: where the owner writes one short message a day
    /// in a group, the day's first and last message are the same and the "night" lasts the whole day.</summary>
    public OwnerQuietWindow QuietWindow { get; }

    public DateTime? CorpusStart { get; }

    public DateTime? CorpusEnd { get; }

    /// <summary>Its last day stands for today: every recency judgement is made against it, never the clock.</summary>
    public CoveredDays? Coverage { get; }

    /// <summary>What every chat of the scope told (<see cref="KnownDataOf"/>): a kind one chat lacks would read as
    /// a zero across the scope.</summary>
    public SourceData KnownData { get; }

    /// <param name="atMost">What the session tells at most.</param>
    /// <param name="ofUnlisted">What a summary that keeps no list of its own was built under.</param>
    public static SourceData KnownDataOf(IEnumerable<ChatSummary> summaries, SourceData atMost, SourceData ofUnlisted) =>
        summaries.Aggregate(atMost, (known, summary) => known & (summary.KnownData ?? ofUnlisted));

    /// <inheritdoc cref="StatisticsConfiguration.Tells"/>
    public bool Tells(SourceData data) => KnownData.HasFlag(data);

    /// <summary>The media types the session's source has at all.</summary>
    public MediaTypeSet MediaTypes { get; }

    /// <param name="knownData">What every chat of the scope told.</param>
    /// <param name="mediaTypes">The same for its media types; every messenger attachment when not given.</param>
    public GlobalAnalysisResult(
        IReadOnlyList<ChatSummary> summaries,
        GlobalStatisticsOptions? options = null,
        SourceData knownData = SourceData.All,
        MediaTypeSet? mediaTypes = null)
    {
        ArgumentNullException.ThrowIfNull(summaries);
        Options = options ?? new GlobalStatisticsOptions();
        KnownData = knownData;
        MediaTypes = mediaTypes ?? MediaTypeSet.Attachments;

        var ordered = summaries
            .OrderBy(summary => summary.DialogKind)
            .ThenBy(summary => summary.DialogId, StringComparer.Ordinal)
            .ToList();

        Me = GlobalScope.FromSides(ordered.Select(summary => summary.Owner).ToList());
        Partners = GlobalScope.FromSides(ordered.Select(summary => summary.Others).ToList());
        All = GlobalScope.FromSides(ordered.Select(summary => summary.All).ToList());
        CommonWords = CommonWords.ForWords(
            All.WordCounts.Select(entry => new WordElement(entry.Key, entry.Value)), All.WordsCount);

        var populated = ordered.Where(summary => summary.All.MessagesCount > 0).ToList();
        CorpusStart = populated.Count > 0 ? populated.Min(summary => summary.FirstMessageDate) : null;
        CorpusEnd = populated.Count > 0 ? populated.Max(summary => summary.LastMessageDate) : null;

        Coverage = BuildCoverage(ordered);
        ChatRows = BuildRows(ordered);
        AttentionGini = GiniCoefficient.OfAscendingCounts(ordered
            .OrderBy(summary => summary.All.MessagesCount)
            .Select(summary => (long)summary.All.MessagesCount)
            .ToList());
        Records = GlobalRecordsBuilder.Build(populated, All);
        CurrentMergedStreak = BuildCurrentMergedStreak(All);
        YearlyActivity = BuildYearlyActivity(All);
        ChatsOfTheYear = BuildChatsOfTheYear(ordered);
        QuietWindow = new OwnerQuietWindow(ordered.Where(summary => summary.DialogKind == DialogKind.Private));
    }

    private List<ChatComparisonRow> BuildRows(IReadOnlyList<ChatSummary> ordered)
    {
        var rows = ordered
            .Select(summary => new ChatComparisonRow
            {
                Summary = summary,
                IsBelowRankingFloor = IsBelowFloor(summary),
                GlobalMessagesSharePercentage = PercentageShares.Of(summary.All.MessagesCount, All.MessagesCount),
                GlobalCharsSharePercentage = PercentageShares.Of(summary.All.CharsCount, All.CharsCount),
                MessagesPerActiveDay = summary.ActiveDaysCount > 0
                    ? (double)summary.All.MessagesCount / summary.ActiveDaysCount
                    : 0,
                DaysQuiet = DaysQuietOf(summary),
            })
            .ToList();

        // Stable sort: equal-volume rows keep the canonical (kind, ordinal id) order.
        return rows.OrderByDescending(row => row.Summary.All.MessagesCount).ToList();
    }

    // Days are already on the day boundary, unlike the corpus' moments.
    private static CoveredDays? BuildCoverage(IReadOnlyList<ChatSummary> summaries)
    {
        DateTime? first = null;
        DateTime? last = null;
        foreach (var summary in summaries)
        {
            var days = summary.All.MessagesPerDay;
            if (days.Count == 0)
                continue;

            if (first is null || days[0].Date < first)
                first = days[0].Date;
            if (last is null || days[^1].Date > last)
                last = days[^1].Date;
        }

        return first is { } firstDay && last is { } lastDay ? new CoveredDays(firstDay, lastDay) : null;
    }

    private bool IsBelowFloor(ChatSummary summary) => summary.All.MessagesCount < Options.MinMessagesPerChat;

    private int? DaysQuietOf(ChatSummary summary) =>
        Coverage is { End: var lastActiveDay } && summary.All.MessagesPerDay is [.., var lastDay]
            ? (lastActiveDay - lastDay.Date).Days
            : null;

    // MessagesPerDay is ascending, so the current streak is its last run.
    private static GlobalStreakRecord? BuildCurrentMergedStreak(GlobalScope all) =>
        DayRuns.Of([.. all.MessagesPerDay.Select(day => day.Date)]) is [.., var current]
            ? new GlobalStreakRecord { Days = current.PeriodDuration, Start = current.StartOfPeriod, End = current.EndOfPeriod }
            : null;

    // A silent year in between is a zero row, so each delta compares neighbouring years, as the chart's axis does.
    private static List<GlobalYearActivity> BuildYearlyActivity(GlobalScope all)
    {
        if (all.MonthlyActivity.Count == 0)
            return [];

        var byYear = all.MonthlyActivity
            .GroupBy(month => month.Year)
            .ToDictionary(year => year.Key, year => (Messages: year.Sum(month => month.MessagesCount), Chars: year.Sum(month => month.CharsCount)));
        int firstYear = byYear.Keys.Min();
        int lastYear = byYear.Keys.Max();

        var result = new List<GlobalYearActivity>(lastYear - firstYear + 1);
        for (int year = firstYear; year <= lastYear; year++)
        {
            var (messages, chars) = byYear.GetValueOrDefault(year);
            int? previous = year > firstYear ? result[^1].MessagesCount : null;
            int? delta = messages - previous;
            result.Add(new GlobalYearActivity
            {
                Year = year,
                MessagesCount = messages,
                CharsCount = chars,
                MessagesDelta = delta,
                MessagesDeltaPercentage = previous > 0 ? 100.0 * delta / previous : null,
            });
        }
        return result;
    }

    private List<ChatOfTheYearEntry> BuildChatsOfTheYear(IReadOnlyList<ChatSummary> ordered)
    {
        var bestByYear = new Dictionary<int, ChatOfTheYearEntry>();
        foreach (var summary in ordered)
        {
            if (IsBelowFloor(summary))
                continue;

            foreach (var (year, messages) in summary.All.MessagesByYear())
            {
                if (messages <= 0)
                    continue;
                if (!bestByYear.TryGetValue(year, out var best) || messages > best.MessagesCount)
                    bestByYear[year] = new ChatOfTheYearEntry { Year = year, Chat = GlobalChatRef.Of(summary), MessagesCount = messages };
            }
        }

        return bestByYear.Values.OrderBy(entry => entry.Year).ToList();
    }
}
