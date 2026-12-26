using ApexCharts;

using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;

using static MultiMessengerAnalytics.Application.Charting.ApexChartOptionsFactory;

namespace MultiMessengerAnalytics.Application.Pages.Global.Tabs;

public class GlobalOverTimeTabComponent : GlobalTabBase
{
    protected static IReadOnlyList<ActivityChartGrouping> OfferedGroupings => GlobalOverTimeView.OfferedGroupings;

    protected GlobalOverTimeView View => GetOrCompute(nameof(View), () =>
        new GlobalOverTimeView(Result, Scope, AppState.CalendarToday, AppState.HistoryGoesOn));

    protected ActivityChartGrouping SelectedGrouping { get; set; } = ActivityChartGrouping.Month;
    protected OverTimeMetric ActivityMetric { get; set; } = OverTimeMetric.Messages;
    protected ChatMixView ChatMix { get; set; } = ChatMixView.Bars;

    protected bool HasActivity => View.HasActivity;
    protected bool HasYearOverYear => View.HasYearOverYear;
    protected IReadOnlyList<GlobalYearActivity> YearlyRows => View.YearlyActivity;
    protected const string YearDeltaHint =
        "Change in messages versus the year before. A lighter change involves a year held only in part — hover the " +
        "underlined percentage for what was compared.";

    protected IReadOnlyList<GlobalYearRow> YearTableRows => GetOrCompute(nameof(YearTableRows), () => View.YearRows);

    protected IReadOnlyList<OverTimeSeries> ScopeSeries =>
        GetOrCompute($"scope:{SelectedGrouping}", () => View.ScopeActivity(SelectedGrouping));

    protected decimal ActivityY(OverTimePoint point) =>
        ActivityMetric == OverTimeMetric.Characters ? point.Chars : point.Messages;

    protected ApexChartOptions<OverTimePoint> ActivityOptions => GetOrCompute($"activityOpt:{ActivityMetric}:{SelectedGrouping}", () =>
        WithPeriodLabels(StartValueAxisAtZero(CreateChartOptions<OverTimePoint>(
            colors: ScopeColors,
            yAxisTitle: ActivityMetric == OverTimeMetric.Characters ? "Characters" : "Messages",
            xAxisTitle: "Period"))));

    private bool FoldsIntoOthers => StackedSeries.Any(series => series.IsOthers);

    protected string StackedReading => FoldsIntoOthers
        ? $"The {TopChats} busiest chats stacked per period; the rest fold into “Others”."
        : "Every chat stacked per period.";

    /// <summary>The stack always counts messages, so there is nothing to compare while the chart above shows characters.</summary>
    protected string? StackedTotalReading => ActivityMetric != OverTimeMetric.Messages ? null
        : StartsHidden(GlobalScopeNames.All)
            ? "The stacked total is the “All” line above, off by default — turn it on in the legend."
            : "The stacked total equals the “All” line above.";

    protected string StreamReading => FoldsIntoOthers
        ? $"Monthly message volume per chat — the {TopChats} busiest chats plus “Others”."
        : "Monthly message volume per chat.";

    protected IReadOnlyList<OverTimeSeries> StackedSeries =>
        GetOrCompute($"stacked:{SelectedGrouping}", () => View.StackedByChat(SelectedGrouping, TopChats));

    protected ApexChartOptions<OverTimePoint> StackedOptions => GetOrCompute($"{nameof(StackedOptions)}:{SelectedGrouping}", () =>
        WithPeriodLabels(CreateChartOptions<OverTimePoint>(
            colors: StackedColors,
            yAxisTitle: "Messages",
            xAxisTitle: "Period",
            stacked: true)));

    // Every series is dense over the corpus-wide axis, so its length is the period count.
    private ApexChartOptions<OverTimePoint> WithPeriodLabels(ApexChartOptions<OverTimePoint> options)
    {
        UseSparsePeriodLabels(options, ScopeSeries[0].Points.Count, SelectedGrouping);
        return MarkPartialPeriods(options, PeriodMarks);
    }

    protected PartialPeriodMarks PeriodMarks =>
        GetOrCompute($"{nameof(PeriodMarks)}:{SelectedGrouping}", () => View.PartialPeriods(SelectedGrouping));

    protected PartialPeriodMarks YearlyMarks => GetOrCompute(nameof(YearlyMarks), () => View.YearlyPartialPeriods);

    protected PeriodRanks ChatRanks => GetOrCompute($"{nameof(ChatRanks)}:{SelectedGrouping}", () =>
        GlobalOverTimeView.RanksByChat(StackedSeries, StackedColors, LowVolumeThreshold));

    private const int LowVolumeThreshold = StatisticsDisplayConstants.Trends.LowVolumeMessagesThreshold;
    private const string AllChats = "all chats together";

    protected string? RanksUnavailableText => PeriodRanksReading.Unavailable(ChatRanks, AllChats);

    protected string RanksReading => PeriodRanksReading.Of(ChatRanks,
        $"Each line is one of the {NumberFormat.Integer(ChatRanks.Depth)} busiest chats and its place among the chats "
        + "shown — not among all of them — by messages in the period: #1 had the most. A line breaks where the chat had no "
        + "messages.",
        AllChats, "the chats");

    // Independent of the granularity, but must stay aligned to the stacked series' [top-K…, Others] order.
    private IReadOnlyList<string> StackedColors => GetOrCompute(nameof(StackedColors), () =>
    {
        var (top, tail) = SplitPopulatedChats();
        var colors = top.Select(Presentation.ColorFor).ToList();
        if (tail.Count > 0)
            colors.Add(UserColorsPalette.Others);
        return colors;
    });

    private (IReadOnlyList<ChatComparisonRow> Top, IReadOnlyList<ChatComparisonRow> Tail) SplitPopulatedChats() =>
        GroupPresentationContext.SplitTopK([.. Presentation.RankedChats.Where(row => row.Summary.All.MessagesCount > 0)], TopChats);

    protected IReadOnlyList<ThemeRiverSeries> RiverSeries =>
        GetOrCompute(nameof(RiverSeries), () => View.ThemeRiverBands(TopChats));

    protected IReadOnlyDictionary<string, string> RiverNames => GetOrCompute(nameof(RiverNames), () => BuildRiverMap(
        Presentation.ChatNames.Of,
        GroupPresentationContext.OthersLabel));

    protected IReadOnlyDictionary<string, string> RiverColors => GetOrCompute(nameof(RiverColors), () => BuildRiverMap(
        Presentation.ColorFor,
        _ => UserColorsPalette.Others));

    private IReadOnlyDictionary<string, string> BuildRiverMap(
        Func<ChatComparisonRow, string> topValue,
        Func<int, string> othersValue)
    {
        var (top, tail) = SplitPopulatedChats();
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var row in top)
            map[GlobalPresentationContext.ChatKey(row)] = topValue(row);
        if (tail.Count > 0)
            map[GlobalOverTimeView.OthersKey] = othersValue(tail.Count);
        return map;
    }

    protected ApexChartOptions<GlobalYearActivity> YearlyOptions => GetOrCompute(nameof(YearlyOptions), () => MarkPartialPeriods(
        CreateChartOptions<GlobalYearActivity>(colors: [SeriesColorsPalette.WholeConversation], yAxisTitle: "Messages", xAxisTitle: "Year"),
        YearlyMarks));
}

public enum ChatMixView
{
    Bars,
    Stream,
    Ranks,
}
