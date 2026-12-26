using ApexCharts;

using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Engagement;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;

using static MultiMessengerAnalytics.Application.Charting.ApexChartOptionsFactory;

namespace MultiMessengerAnalytics.Application.Pages.StatisticTabs;

/// <summary>Not offered when the source does not tell which messages were edited.</summary>
public class EditStatisticsTabComponent : StatisticsTabBase
{
    protected EditStatistics? EditStats => AllUsersStatistics.EditStatistics;

    protected bool TellsEditDates => Tells(SourceData.EditDates);

    protected string? EditTimesNote => Tells(SourceData.Edits) ? MissingNote(SourceData.EditDates | SourceData.ExactEdits) : null;

    protected string AverageTimeToEditHint => Tells(SourceData.ExactEdits)
        ? "Time from sending to the last edit: a message edited twice counts once, at its last edit."
        : $"Time from sending to the last edit. {AppState.Services.DataProvider?.Profile.SourceName ?? "The source"} keeps only " +
          "the latest edit time, so a message edited twice counts once, at its last edit.";

    protected static string QuickEditsTitle => $"Quick edits (<{(int)StatisticsConstants.Edits.QuickEditUnderMinutes} min)";
    protected static string LateEditsTitle => $"Late edits (≥{(int)StatisticsConstants.Edits.LateEditMinMinutes} min)";

    protected GroupBreakdown EditsBreakdown => BuildBreakdown(
        nameof(EditsBreakdown),
        rankMetric: user => user.EditStatistics?.EditedMessagesCount ?? 0,
        columns:
        [
            BreakdownColumn.Sum("Edited", u => u.EditStatistics?.EditedMessagesCount ?? 0),
            BreakdownColumn.PerMember("Edit %", u => u.EditStatistics?.EditPercentage ?? 0, NumberFormat.PercentValue),
            .. ShownIf(
                TellsEditDates,
                BreakdownColumn.Sum("Quick", u => u.EditStatistics?.QuickEditsCount ?? 0),
                BreakdownColumn.Sum("Late", u => u.EditStatistics?.LateEditsCount ?? 0),
                BreakdownColumn.PerMember("Avg time", u => u.EditStatistics?.AverageTimeToEditMinutes, DurationFormat.FromMinutes)),
        ]);

    protected static bool HasEditTimeBuckets(EditStatistics edits) => edits.EditTimeBuckets.Any(bucket => bucket.Count > 0);

    protected IReadOnlyList<ChartPoint> HistogramPoints(EditStatistics edits) =>
        GetOrCompute(nameof(HistogramPoints), () => MinuteBucketLabels.Points(edits.EditTimeBuckets));

    protected ApexChartOptions<ChartPoint> HistogramOptions(EditStatistics edits) => GetOrCompute(nameof(HistogramOptions), () =>
        MarkMedianColumn(
            CreateTimeBucketHistogramOptions("Edits", "Time-to-edit bucket", edits.EditTimeBuckets),
            [.. HistogramPoints(edits).Select(point => point.X)],
            edits.MedianTimeToEditMinutes is { } median ? BucketIndex.OfMinutes(median, StatisticsConstants.Edits.TimeBuckets) : null,
            edits.MedianTimeToEditMinutes.FormatMinutesAsDuration()));

    protected TableStatItem[] TableStats => TellsEditDates ? [.. EditCountRows, .. EditTimeRows] : EditCountRows;

    private static readonly TableStatItem[] EditCountRows =
    [
        CountStat("Total messages", stats => stats.EditStatistics?.TotalMessages ?? 0),
        CountStat("Edited messages", stats => stats.EditStatistics?.EditedMessagesCount ?? 0),
        PairStatRows.EditShare,
    ];

    private static readonly TableStatItem[] EditTimeRows =
    [
        CountStat(QuickEditsTitle, stats => stats.EditStatistics?.QuickEditsCount ?? 0),
        CountStat(LateEditsTitle, stats => stats.EditStatistics?.LateEditsCount ?? 0),
        MinutesStat("Average time to edit", stats => stats.EditStatistics?.AverageTimeToEditMinutes),
        MinutesStat("Median time to edit", stats => stats.EditStatistics?.MedianTimeToEditMinutes),
        MinutesStat("Fastest edit", stats => stats.EditStatistics?.FastestEditMinutes),
        MinutesStat("Slowest edit", stats => stats.EditStatistics?.SlowestEditMinutes),
    ];
}
