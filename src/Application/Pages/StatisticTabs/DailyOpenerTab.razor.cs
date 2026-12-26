using ApexCharts;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Time;

using static MultiMessengerAnalytics.Application.Charting.ApexChartOptionsFactory;

namespace MultiMessengerAnalytics.Application.Pages.StatisticTabs;

public class DailyOpenerTabComponent : StatisticsTabBase
{
    protected DailyOpenerStatistics DailyOpener => Statistics.DailyOpenerStatistics;

    protected int TotalDays => DailyOpener.TotalDays;

    private DayBoundary DayBoundary => Statistics.Configuration.DayBoundary;

    protected bool IsCalendarDay => DayBoundary == DayBoundary.Midnight;

    protected string DayStartText => ThresholdFormat.DayStart(DayBoundary);

    protected string DayEndText => $"{ClockFormat.HourOfDay((DayBoundary.StartHour + 23) % 24)}:59";

    // A day that starts in the afternoon ends in the next day's afternoon, not its morning.
    protected string DayEndsWhen => DayBoundary.StartHour <= 12 ? "the next morning" : "the next day";

    protected IReadOnlyList<OpenCloseViewModel> OpenCloseViewModels =>
        GetOrCompute(nameof(OpenCloseViewModels), () => InMemberOrder(RankedOpeners, opener => opener.UserId));

    private IReadOnlyList<OpenCloseViewModel> RankedOpeners => GetOrCompute(nameof(RankedOpeners), BuildRankedOpeners);

    protected IReadOnlyList<HourBucketViewModel> FirstHourViewModels =>
        GetOrCompute(nameof(FirstHourViewModels), () => BuildHourBuckets(DailyOpener.FirstMessageHourDistribution, DayBoundary));
    protected IReadOnlyList<HourBucketViewModel> LastHourViewModels =>
        GetOrCompute(nameof(LastHourViewModels), () => BuildHourBuckets(DailyOpener.LastMessageHourDistribution, DayBoundary));

    protected string TopOpenerName => RankedOpeners
        .OrderByDescending(r => r.DaysOpened)
        .FirstOrDefault(r => r.DaysOpened > 0)?.Username ?? Placeholder.Missing;

    protected string TopCloserName => RankedOpeners
        .OrderByDescending(r => r.DaysClosed)
        .FirstOrDefault(r => r.DaysClosed > 0)?.Username ?? Placeholder.Missing;

    protected GroupBreakdown OpenerBreakdown => GetOrCompute(nameof(OpenerBreakdown), BuildOpenerBreakdown);

    private GroupBreakdown BuildOpenerBreakdown()
    {
        var ranked = RankedOpeners
            .Where(model => model.DaysOpened > 0 || model.DaysClosed > 0)
            .OrderByDescending(model => model.DaysOpened)
            .ThenByDescending(model => model.DaysClosed)
            .ToList();

        var breakdown = GroupPresentationContext.FoldTopK(
            ranked,
            ["Days opened", "Open %", "Days closed", "Close %"],
            TopK,
            rowFactory: (model, rank) => new GroupBreakdownRow(
                Rank: rank,
                Name: model.Username,
                BarValue: model.DaysOpened,
                Cells: [NumberFormat.Integer(model.DaysOpened), model.OpenerPercentageText, NumberFormat.Integer(model.DaysClosed), model.CloserPercentageText],
                IsOthers: false,
                UserId: model.UserId)
            {
                // Open % and Close % are shares of the same timeline's days, so they order as the day counts do.
                SortValues = [model.DaysOpened, model.DaysOpened, model.DaysClosed, model.DaysClosed],
            },
            // The tail's percentages come from its summed day counts, not from summing the members' percentages.
            othersCells: tail =>
            {
                int openedSum = tail.Sum(model => model.DaysOpened);
                int closedSum = tail.Sum(model => model.DaysClosed);
                return [NumberFormat.Integer(openedSum), FormatPercentOfDays(openedSum), NumberFormat.Integer(closedSum), FormatPercentOfDays(closedSum)];
            });

        return breakdown with { ColumnHints = [DaysOpenedClosedHint, null, DaysOpenedClosedHint] };
    }

    protected string DaysOpenedClosedHint => HintOf(MetricKey.DaysOpenedClosed);

    protected static string? DaysOpenedClosedSettingsHref => SettingsHrefOf(MetricKey.DaysOpenedClosed);

    private string FormatPercentOfDays(int days) => NumberFormat.Percent(TotalDays > 0 ? (double)days / TotalDays : 0);

    protected ApexChartOptions<OpenCloseViewModel> OpenCloseChartOptions =>
        GetOrCompute(nameof(OpenCloseChartOptions), () => CreateOpenCloseChartOptions(ParticipantNoun));

    private static ApexChartOptions<OpenCloseViewModel> CreateOpenCloseChartOptions(string participantNoun)
    {
        var options = CreateChartOptions<OpenCloseViewModel>(SeriesColorsPalette.CategoryPair, "Days", participantNoun);
        return UseLabelsAboveColumns(options);
    }

    protected readonly ApexChartOptions<HourBucketViewModel> FirstHourChartOptions =
        CreateChartOptions<HourBucketViewModel>([SeriesColorsPalette.FirstCategory], yAxisTitle: "Days", xAxisTitle: "Hour of day");

    protected readonly ApexChartOptions<HourBucketViewModel> LastHourChartOptions =
        CreateChartOptions<HourBucketViewModel>([SeriesColorsPalette.SecondCategory], yAxisTitle: "Days", xAxisTitle: "Hour of day");

    private List<OpenCloseViewModel> BuildRankedOpeners()
    {
        return DailyOpener.UsersResults
            .Select(r => new OpenCloseViewModel
            {
                UserId = r.UserId,
                Username = MemberDisplayName.OfResult(r.Username, r.UserId),
                DaysOpened = r.DaysOpened,
                DaysClosed = r.DaysClosed,
                OpenerPercentageText = NumberFormat.PercentValue(r.OpenerPercentage),
                CloserPercentageText = NumberFormat.PercentValue(r.CloserPercentage),
                AverageFirstMessageTimeText = FormatTimeOfDay(r.AverageFirstMessageTime, r.DaysOpened),
                AverageLastMessageTimeText = FormatTimeOfDay(r.AverageLastMessageTime, r.DaysClosed)
            })
            .ToList();
    }

    // The axis runs through the day as the statistics count it: from the boundary hour round to the hour before it.
    private static List<HourBucketViewModel> BuildHourBuckets(IReadOnlyList<int> distribution, DayBoundary dayBoundary)
    {
        return Enumerable.Range(0, 24)
            .Select(offset => (offset + dayBoundary.StartHour) % 24)
            .Select(hour => new HourBucketViewModel
            {
                HourLabel = ClockFormat.HourOfDay(hour),
                Count = hour < distribution.Count ? distribution[hour] : 0
            })
            .ToList();
    }

    private static string FormatTimeOfDay(TimeSpan time, int sampleCount)
    {
        if (sampleCount == 0)
            return Placeholder.Missing;
        return DateFormat.Time(time);
    }
}

public class OpenCloseViewModel
{
    public required string UserId { get; set; }
    public required string Username { get; set; }
    public int DaysOpened { get; set; }
    public int DaysClosed { get; set; }
    public required string OpenerPercentageText { get; set; }
    public required string CloserPercentageText { get; set; }
    public required string AverageFirstMessageTimeText { get; set; }
    public required string AverageLastMessageTimeText { get; set; }
}

public class HourBucketViewModel
{
    public required string HourLabel { get; set; }
    public int Count { get; set; }
}
