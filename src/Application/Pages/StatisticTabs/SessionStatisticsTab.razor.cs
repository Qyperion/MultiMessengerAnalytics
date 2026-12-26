using ApexCharts;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Conversations;

using static MultiMessengerAnalytics.Application.Charting.ApexChartOptionsFactory;

namespace MultiMessengerAnalytics.Application.Pages.StatisticTabs;

public class SessionStatisticsTabComponent : SessionTabBase
{
    protected string SessionHint => $"{MetricHelp.Of(MetricKey.Session).Meaning} {HintOf(MetricKey.Session)}";

    protected static string? SessionSettingsHref => MetricHelp.SettingsHref(MetricKey.Session);

    protected IReadOnlyList<SessionDistributionViewModel> LengthDistributionViewModels =>
        GetOrCompute(nameof(LengthDistributionViewModels), GetLengthDistributionViewModels);
    protected IReadOnlyList<SessionDistributionViewModel> DurationDistributionViewModels =>
        GetOrCompute(nameof(DurationDistributionViewModels), GetDurationDistributionViewModels);
    protected IReadOnlyList<SessionRowViewModel> LongestSessionsViewModels =>
        GetOrCompute(nameof(LongestSessionsViewModels), GetLongestSessionsViewModels);

    protected readonly ApexChartOptions<SessionDistributionViewModel> LengthChartOptions = UseLabelsAboveColumns(
        CreateChartOptions<SessionDistributionViewModel>([SeriesColorsPalette.WholeConversation], yAxisTitle: "Sessions", xAxisTitle: "Messages per session"));

    protected readonly ApexChartOptions<SessionDistributionViewModel> DurationChartOptions = UseLabelsAboveColumns(
        CreateChartOptions<SessionDistributionViewModel>([SeriesColorsPalette.WholeConversation], yAxisTitle: "Sessions", xAxisTitle: "Session duration"));

    protected DistributionScaleMode LengthScaleMode
    {
        get => CardView(DistributionScaleMode.Absolute);
        set => KeepCardView(value);
    }

    protected DistributionScaleMode DurationScaleMode
    {
        get => CardView(DistributionScaleMode.Absolute);
        set => KeepCardView(value);
    }

    protected override void OnInitialized()
    {
        base.OnInitialized();
        if (LengthScaleMode != DistributionScaleMode.Absolute)
            ApplyLengthScale();
        if (DurationScaleMode != DistributionScaleMode.Absolute)
            ApplyDurationScale();
    }

    private const string DaysWithMessagesHint =
        "Days with at least one message, out of the days from the first message to the last. Days are counted from the " +
        "day start set in Settings.";

    protected RhythmStatistics ChatRhythm => AllUsersStatistics.Rhythm;

    protected IReadOnlyList<TableStatItem> RhythmRows =>
    [
        Stat("Burstiness within a day", s => RhythmText.Burstiness(s.Rhythm.BurstinessWithinDay), tooltip: HintOf(MetricKey.Burstiness)),
        Stat("Days with messages", s => RhythmText.DaysWithMessages(s.Rhythm), tooltip: DaysWithMessagesHint),
        Stat("Breaks of a month or more", s => RhythmText.LongBreaks(s.Rhythm), tooltip: RhythmText.LongBreaksHint),
    ];

    protected GroupBreakdown RhythmBreakdown => BuildBreakdown(
        nameof(RhythmBreakdown),
        rankMetric: user => user.CountStatistics.MessagesCount,
        columns:
        [
            BreakdownColumn.PerMember("Burstiness within a day", u => u.Rhythm.BurstinessWithinDay, NumberFormat.Decimal2,
                HintOf(MetricKey.Burstiness)),
            BreakdownColumn.PerMember("Days with messages", u => u.Rhythm.DaysWithMessagesShare, NumberFormat.Percent,
                DaysWithMessagesHint),
            new BreakdownColumn("Breaks of a month or more",
                members => members.Count == 1 ? RhythmText.LongBreaks(members[0].Rhythm) : BreakdownColumn.BlankCell,
                Hint: RhythmText.LongBreaksHint,
                SortValue: u => u.Rhythm.LongBreaksShare),
        ]);

    protected string? ChatRhythmReading => ChatRhythm.BurstinessWithinDay is { } burstiness
        ? $"Within a day, the chat {RhythmText.Reading(RhythmStatistics.BandOf(burstiness))}: burstiness {NumberFormat.Decimal2(burstiness)}. " +
          $"{RhythmText.AcrossDays(ChatRhythm)} People with fewer than {NumberFormat.Integer(StatisticsConstants.Rhythm.MinGaps)} pauses " +
          "within a day have no burstiness."
        : null;

    protected int LengthTotal => LengthDistributionViewModels.Sum(v => v.Count);
    protected int DurationTotal => DurationDistributionViewModels.Sum(v => v.Count);

    protected override void OnParametersSet()
    {
        base.OnParametersSet();
        bool hasSessions = SessionStatistics.SessionsCount > 0;
        MarkMedianColumn(
            LengthChartOptions,
            [.. StatisticsConstants.Sessions.LengthBuckets.Select(bucket => bucket.Label)],
            hasSessions ? BucketIndex.OfSessionLength(SessionStatistics.MedianMessagesPerSession) : null,
            $"{NumberFormat.Median(SessionStatistics.MedianMessagesPerSession)} {(SessionStatistics.MedianMessagesPerSession == 1 ? "message" : "messages")}");
        MarkMedianColumn(
            DurationChartOptions,
            MinuteBucketLabels.Of(SessionStatistics.SessionDurationDistribution),
            hasSessions
                ? BucketIndex.OfMinutes(SessionStatistics.MedianSessionDuration.TotalMinutes, StatisticsConstants.Sessions.DurationBuckets)
                : null,
            FormatGap(SessionStatistics.MedianSessionDuration));
    }

    protected void ApplyLengthScale() => ApplyScaleMode(LengthChartOptions, LengthScaleMode, "Sessions", HighestOf(LengthDistributionViewModels));

    protected void ApplyDurationScale() => ApplyScaleMode(DurationChartOptions, DurationScaleMode, "Sessions", HighestOf(DurationDistributionViewModels));

    private static int HighestOf(IEnumerable<SessionDistributionViewModel> bars) => bars.Select(bar => bar.Count).DefaultIfEmpty().Max();

    private List<SessionDistributionViewModel> GetLengthDistributionViewModels() =>
        ToViewModels(SessionStatistics.SessionLengthDistribution);

    private List<SessionDistributionViewModel> GetDurationDistributionViewModels()
    {
        var bars = SessionStatistics.SessionDurationDistribution;
        return [.. MinuteBucketLabels.Of(bars).Zip(bars, (label, bar) => new SessionDistributionViewModel { Bucket = label, Count = bar.Count })];
    }

    private static List<SessionDistributionViewModel> ToViewModels(IReadOnlyDictionary<string, int> distribution) =>
        distribution
            .Select(kvp => new SessionDistributionViewModel { Bucket = kvp.Key, Count = kvp.Value })
            .ToList();

    protected string TopSessionsTitle => SessionStatistics.Sessions.Count > StatisticsDisplayConstants.Sessions.LongestSessionsCount
        ? $"Top {NumberFormat.Integer(StatisticsDisplayConstants.Sessions.LongestSessionsCount)} sessions by messages"
        : "Top sessions by messages";

    private List<SessionRowViewModel> GetLongestSessionsViewModels()
    {
        var users = MemberNamesById;

        return SessionStatistics.Sessions
            .OrderByDescending(s => s.Messages.Count)
            .ThenByDescending(s => s.Duration)
            .Take(StatisticsDisplayConstants.Sessions.LongestSessionsCount)
            .Select(s => new SessionRowViewModel
            {
                Index = s.Index,
                Start = s.Start,
                Duration = s.Duration,
                TimeRangeText = FormatTimeRange(s.Start, s.End),
                DurationText = FormatGap(s.Duration),
                MessagesCount = s.Messages.Count,
                MessagesPerHour = MessagesPerHour(s.Messages.Count, s.Duration),
                StarterUserId = s.StarterUserId,
                Starter = ResolveUser(users, s.StarterUserId),
                CloserUserId = s.CloserUserId,
                Closer = ResolveUser(users, s.CloserUserId)
            })
            .ToList();
    }

    private static double? MessagesPerHour(int messageCount, TimeSpan duration) =>
        duration < StatisticsDisplayConstants.Sessions.MinDurationForPace ? null : messageCount / duration.TotalHours;

    private static string ResolveUser(IReadOnlyDictionary<string, string> users, string userId) =>
        users.TryGetValue(userId, out var name) && !string.IsNullOrWhiteSpace(name) ? name : userId;

    private static string FormatTimeRange(DateTime start, DateTime end)
    {
        if (start.Date == end.Date)
            return $"{DateFormat.DayAndTime(start)} – {DateFormat.Time(end)}";
        return $"{DateFormat.DayAndTime(start)} – {DateFormat.DayAndTime(end)}";
    }
}

public class SessionDistributionViewModel
{
    public required string Bucket { get; set; }
    public int Count { get; set; }
}

public class SessionRowViewModel
{
    public int Index { get; set; }

    public DateTime Start { get; set; }

    public TimeSpan Duration { get; set; }

    public required string TimeRangeText { get; set; }
    public required string DurationText { get; set; }
    public int MessagesCount { get; set; }

    public double? MessagesPerHour { get; set; }

    public string MessagesPerHourText => MessagesPerHour is { } pace ? NumberFormat.Average(pace) : Placeholder.Missing;

    public required string StarterUserId { get; set; }
    public required string Starter { get; set; }
    public required string CloserUserId { get; set; }
    public required string Closer { get; set; }
}
