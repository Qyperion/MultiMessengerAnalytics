using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;

namespace MultiMessengerAnalytics.Application.Models.Global;

public enum OverTimeMetric
{
    Messages,
    Characters,
}

public sealed record OverTimePoint(string Label, long Messages, long Chars);

/// <param name="IsOthers">The chats past the top, folded into one series.</param>
public sealed record OverTimeSeries(string Name, IReadOnlyList<OverTimePoint> Points, bool IsOthers = false);

/// <param name="ChangeNote">Set when the change does not compare two whole years; the change then reads muted.</param>
public sealed record GlobalYearRow(GlobalYearActivity Activity, string? PartialNote, string? ChangeNote);

/// <summary>Every series shares one dense, zero-filled axis, so stacked chat series sum to the "All" line.</summary>
/// <param name="today">The calendar's: a year or a month before it is over, whenever the chats of the scope fell silent.</param>
/// <param name="historyGoesOn">False for an imported export, which gets no newer messages.</param>
public sealed class GlobalOverTimeView(GlobalAnalysisResult result, DialogKind scope, DateOnly today, bool historyGoesOn = true)
{
    public const string OthersKey = "__others__";

    private readonly GlobalChatNames _chatNames = new(result);

    /// <summary>Day/Week are excluded by design: a decade of days blows the chart point budget.</summary>
    public static IReadOnlyList<ActivityChartGrouping> OfferedGroupings { get; } =
        [ActivityChartGrouping.Month, ActivityChartGrouping.Quarter, ActivityChartGrouping.Year];

    public GlobalAnalysisResult Result { get; } = result;

    public bool HasActivity => Result.All.MonthlyActivity.Count > 0;

    public bool HasYearOverYear => Result.YearlyActivity.Count >= 2;

    public IReadOnlyList<GlobalYearActivity> YearlyActivity => Result.YearlyActivity;

    /// <summary>What is partial is judged against the scope's last active day; today only words the note.</summary>
    public PartialPeriodMarks PartialPeriods(ActivityChartGrouping grouping) =>
        Result.Coverage is { } covered
            ? PartialPeriodMarks.Of(Axis(grouping).PeriodStarts, grouping, covered, today)
            : PartialPeriodMarks.None;

    public PartialPeriodMarks YearlyPartialPeriods =>
        Result.Coverage is { } covered
            ? PartialPeriodMarks.Of(Result.YearlyActivity.Select(year => new DateTime(year.Year, 1, 1)), ActivityChartGrouping.Year, covered, today)
            : PartialPeriodMarks.None;

    public IReadOnlyList<GlobalYearRow> YearRows
    {
        get
        {
            var years = Result.YearlyActivity;
            var partials = years.Select(year => PartialYear(year.Year)).ToList();
            var rows = new List<GlobalYearRow>(years.Count);
            for (int i = 0; i < years.Count; i++)
            {
                string? changeNote = i > 0
                    ? PeriodLabel.YearChangeNote(
                        years[i - 1].Year, partials[i - 1]?.CoveredFrom,
                        partials[i] is { LacksItsEnd: true } && Result.Coverage is { } covered
                            ? UnfinishedYearNote(years[i].Year, covered.End)
                            : null,
                        "when the first chat began", "; ")
                    : null;
                rows.Add(new GlobalYearRow(years[i], partials[i] is { } partial ? PeriodLabel.PartialNote(partial) : null, changeNote));
            }
            return rows;
        }
    }

    private string? UnfinishedYearNote(int year, DateTime lastDay) => historyGoesOn && year < today.Year
        ? PeriodLabel.LastMessageNote(lastDay)
        : PeriodLabel.UnfinishedYearNote(year, lastDay, historyGoesOn);

    private PartialPeriod? PartialYear(int year) =>
        Result.Coverage is { } covered ? Domain.DataAnalysis.Core.PartialPeriods.Of(new DateTime(year, 1, 1), ActivityChartGrouping.Year, covered, today) : null;

    public IReadOnlyList<OverTimeSeries> ScopeActivity(ActivityChartGrouping grouping)
    {
        var axis = Axis(grouping);
        return
        [
            new(GlobalScopeNames.Me, DensePoints(Result.Me.MonthlyActivity, grouping, axis)),
            new(GlobalScopeNames.Others(scope), DensePoints(Result.Partners.MonthlyActivity, grouping, axis)),
            new(GlobalScopeNames.All, DensePoints(Result.All.MonthlyActivity, grouping, axis)),
        ];
    }

    /// <summary>Messages only — a stacked character chart would double-count the mirror.</summary>
    public IReadOnlyList<OverTimeSeries> StackedByChat(ActivityChartGrouping grouping, int topK)
    {
        var axis = Axis(grouping);
        var (top, tail) = GroupPresentationContext.SplitTopK(PopulatedRanked(), topK);

        var series = top
            .Select(row => new OverTimeSeries(_chatNames.Of(row), DensePoints(row.Summary.All.MonthlyActivity, grouping, axis)))
            .ToList();

        if (tail.Count > 0)
        {
            var tailMonthly = tail.SelectMany(row => row.Summary.All.MonthlyActivity).ToList();
            series.Add(new OverTimeSeries(GroupPresentationContext.OthersLabel(tail.Count), DensePoints(tailMonthly, grouping, axis), IsOthers: true));
        }

        return series;
    }

    /// <summary>The stacked chats' places by messages in each period. The tail folded into "Others" takes no place,
    /// but its messages count toward a period's total, which decides whether the period has places at all.</summary>
    /// <param name="stacked">What <see cref="StackedByChat"/> returned.</param>
    /// <param name="colors">One per series of <paramref name="stacked"/>, so a chat keeps its color between the views.</param>
    public static PeriodRanks RanksByChat(IReadOnlyList<OverTimeSeries> stacked, IReadOnlyList<string> colors, int minMessages)
    {
        if (stacked.Count == 0)
            return PeriodRanks.Empty;

        var periods = stacked[0].Points.Select(point => point.Label).ToList();
        var total = periods.Select((_, period) => (decimal)stacked.Sum(series => series.Points[period].Messages)).ToList();
        var chats = stacked
            .Select((series, index) => (Series: series, Color: colors[index]))
            .Where(chat => !chat.Series.IsOthers)
            .Select(chat => new PeriodMessages(
                chat.Series.Name, chat.Color, [.. chat.Series.Points.Select(point => (decimal)point.Messages)]))
            .ToList();

        return PeriodRanks.Of(periods, total, chats, minMessages);
    }

    /// <summary>Always monthly, independent of the granularity selector.</summary>
    public IReadOnlyList<ThemeRiverSeries> ThemeRiverBands(int topK)
    {
        var (top, tail) = GroupPresentationContext.SplitTopK(PopulatedRanked(), topK);

        var bands = top
            .Select(row => new ThemeRiverSeries(
                GlobalPresentationContext.ChatKey(row),
                MonthlyMap(row.Summary.All.MonthlyActivity)))
            .ToList();

        if (tail.Count > 0)
            bands.Add(new ThemeRiverSeries(OthersKey, MonthlyMap(tail.SelectMany(row => row.Summary.All.MonthlyActivity))));

        return bands;
    }

    // Floored chats stay in: their volume is part of the merged totals the stacked chart must reconcile with.
    private IReadOnlyList<ChatComparisonRow> PopulatedRanked() =>
        Result.ChatRows.Where(row => row.Summary.All.MessagesCount > 0).ToList();

    private static IReadOnlyDictionary<DateOnly, int> MonthlyMap(IEnumerable<ChatSummaryMonthlyActivity> monthly)
    {
        var map = new Dictionary<DateOnly, int>();
        foreach (var month in monthly)
        {
            var key = new DateOnly(month.Year, month.Month, 1);
            map.TryGetValue(key, out int seen);
            map[key] = seen + month.MessagesCount;
        }
        return map;
    }

    private static IReadOnlyList<OverTimePoint> DensePoints(
        IReadOnlyList<ChatSummaryMonthlyActivity> monthly, ActivityChartGrouping grouping, MonthlyActivityAxis axis)
    {
        var messages = axis.Totals(monthly, month => (long)month.MessagesCount);
        var chars = axis.Totals(monthly, month => month.CharsCount);
        return [.. axis.PeriodStarts.Select((start, index) => new OverTimePoint(PeriodLabel.Format(start, grouping), messages[index], chars[index]))];
    }

    private MonthlyActivityAxis Axis(ActivityChartGrouping grouping) =>
        Result is { CorpusStart: { } start, CorpusEnd: { } end } ? MonthlyActivityAxis.Between(start, end, grouping) : MonthlyActivityAxis.Empty;
}
