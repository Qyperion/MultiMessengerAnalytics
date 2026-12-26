using ApexCharts;

using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Time;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;

using System.Globalization;

using static MultiMessengerAnalytics.Application.Charting.ApexChartOptionsFactory;

namespace MultiMessengerAnalytics.Application.Pages.StatisticTabs;

public class YearOverYearTabComponent : StatisticsTabBase
{
    protected string? SelectedWordsUserId { get; set; }

    protected ActivityCalendarView CalendarView
    {
        get => CardView(ActivityCalendarView.YearMonth);
        set => KeepCardView(value);
    }

    protected bool HasEnoughData => ShownYears.Count >= 2;

    protected string NotEnoughYearsText => ShownPeriod.Period switch
    {
        AllTimePeriod => "Not enough history to compare years: every message falls in one year.",
        YearPeriod year => $"Pick a longer period to compare years: {year.Label} is a single year.",
        var period => $"Pick a longer period to compare years: {period.Label} covers a single year.",
    };

    // Drops the period from the address, as the page's own period switch does.
    protected void ShowAllTime() => Navigation.NavigateTo(
        AppRoutes.DialogStatistics(Statistics.TargetDialogId)
        + StatTabUrlState.ToQuery(DialogStatTabKeys.TrendsTabKey, DialogStatTabKeys.YearOverYearTabKey),
        replace: true);
    protected IReadOnlyList<string> YearSeriesNames => GetOrCompute(nameof(YearSeriesNames), BuildYearSeriesNames);
    protected IReadOnlyDictionary<string, List<MonthCountViewModel>> LineSeriesByYear =>
        GetOrCompute(nameof(LineSeriesByYear), BuildLineSeriesByYear);
    protected IReadOnlyList<DeltaRow> DeltaRows => GetOrCompute(nameof(DeltaRows), BuildDeltaRows);

    protected bool ShowsAnnualDeltas => ShownPeriod.IsAllTime || DeltaRows.Count > 0;

    protected AnnualWaterfall Waterfall => GetOrCompute(nameof(Waterfall), BuildWaterfall);

    protected const string AnnualDeltasHint =
        "Each row compares a year's messages with the year before; a year marked in progress or from a later day holds " +
        "only part of its messages, so its change is lighter — hover it for what was compared.";
    protected IReadOnlyList<YearlyWordsRow> YearlyWords => GetOrCompute($"{nameof(YearlyWords)}:{SelectedWordsUserId}", BuildYearlyWords);

    protected WordFlow YearlyWordFlow => GetOrCompute($"{nameof(YearlyWordFlow)}:{SelectedWordsUserId}", BuildWordFlow);

    protected YearlyWordsView WordsView
    {
        get => CardView(YearlyWordsView.Flow);
        set => KeepCardView(value);
    }

    private List<(YearlyWords Year, IReadOnlyList<WordElement> Words)> ShownYearlyWords =>
        GetOrCompute($"{nameof(ShownYearlyWords)}:{SelectedWordsUserId}", BuildShownYearlyWords);

    protected bool HasWordsByYear => ShownYearlyWords.Any(shown => shown.Words.Count > 0);

    protected string NoYearlyWordsText => SelectedWordsUserId is null
        ? $"No word used {TopWordUsesText} in a year {InChatOrPeriod}."
        : $"{ResolveMemberName(GetUserStatistics(SelectedWordsUserId))} used no word {TopWordUsesText} in a year {InChatOrPeriod}.";

    private static string TopWordUsesText =>
        $"{NumberFormat.Integer(StatisticsDisplayConstants.Highlights.MinUsesForTopWord)} times";

    /// <summary>Reads the aggregate, so the section and its user switcher never vanish mid-switch.</summary>
    protected bool HasAnyWordsByYear => AllUsersStatistics.WordsByYear.ByYear.Any(year => ShownPeriod.HoldsADayOf(year.Year));
    protected YearMonthActivity MonthsByYear => GetOrCompute(nameof(MonthsByYear), BuildMonthsByYear);

    /// <summary>Shared by lines and heatmap rows; ApexCharts' five defaults would repeat from the sixth year.</summary>
    private static IReadOnlyList<string> YearColors => UserColorsPalette.Series;

    protected ApexChartOptions<MonthCountViewModel> LineChartOptions => GetOrCompute(nameof(LineChartOptions), () =>
        MarkPartialPeriods(StartValueAxisAtZero(CreateMarkedLineChartOptions<MonthCountViewModel>("Messages", "Month", YearColors)), PartialMonths));

    // Each year is its own line over the same twelve months, so a partial month belongs to its year's line alone.
    protected PartialPeriodMarks PartialMonths => GetOrCompute(nameof(PartialMonths), BuildPartialMonths);

    private PartialPeriodMarks BuildPartialMonths()
    {
        var covered = CoveredDays;
        var notesByYear = new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.Ordinal);
        foreach (var (year, months) in LineSeriesByYear)
        {
            int yearNumber = int.Parse(year, CultureInfo.InvariantCulture);
            var shownMonths = months
                .Select((month, index) => (month.Value, Start: new DateTime(yearNumber, index + 1, 1)))
                .Where(month => month.Value is not null)
                .Select(month => month.Start);
            notesByYear[year] = PartialPeriodMarks.Notes(
                shownMonths,
                start => PartialPeriods.Of(start, TrendPeriodGrouping.Month, covered),
                start => CalendarNames.ShortMonth(start.Month));
        }
        return PartialPeriodMarks.PerSeries(notesByYear);
    }

    // The rows read the months of the line chart above, so the two never tell different stories. A year the period
    // cuts is as partial as one the history does.
    private YearMonthActivity BuildMonthsByYear()
    {
        var bounds = ShownBounds;
        var covered = CoveredDays;
        return new YearMonthActivity(
        [
            .. ShownYears.Select((year, index) => new YearMonthRow(
                year.Year,
                YearColors[index % YearColors.Count],
                [.. LineSeriesByYear[year.Year.ToString(CultureInfo.InvariantCulture)].Select(month => month.Value)],
                PartialYear(year.Year, covered) is { } partial
                    ? PeriodLabel.PartialNote(partial)
                    : IsYearWhollyShown(bounds, year.Year) ? null : PartOfYearNote)),
        ]);
    }

    private const string PartOfYearNote = "part of the year";

    private PeriodBounds? ShownBounds => ShownPeriod.Period.Bounds(ShownPeriod.Today);

    private List<YearOverYearMonthlyData> ShownYears => GetOrCompute(nameof(ShownYears), () => Statistics.YearOverYear.ByYear
        .Where(year => ShownPeriod.HoldsADayOf(year.Year))
        .ToList());

    private List<string> BuildYearSeriesNames()
    {
        return ShownYears
            .Select(y => y.Year.ToString(CultureInfo.InvariantCulture))
            .ToList();
    }

    private Dictionary<string, List<MonthCountViewModel>> BuildLineSeriesByYear()
    {
        var bounds = ShownBounds;
        var covered = CoveredDays;
        var result = new Dictionary<string, List<MonthCountViewModel>>();
        foreach (var yearData in ShownYears)
        {
            var label = yearData.Year.ToString(CultureInfo.InvariantCulture);
            var points = Enumerable.Range(0, 12)
                .Select(monthIdx =>
                {
                    int count = monthIdx < yearData.MessagesByMonth.Count ? yearData.MessagesByMonth[monthIdx] : 0;
                    return new MonthCountViewModel
                    {
                        Name = CalendarNames.ShortMonths[monthIdx],
                        Value = IsMonthShown(bounds, yearData.Year, monthIdx + 1) && IsMonthCovered(covered, yearData.Year, monthIdx + 1)
                            ? count
                            : null,
                    };
                })
                .ToList();
            result[label] = points;
        }
        return result;
    }

    private static bool IsMonthShown(PeriodBounds? bounds, int year, int month)
    {
        var monthStart = new DateTime(year, month, 1);
        return bounds is not { } period || period.Overlaps(monthStart, monthStart.AddMonths(1));
    }

    // A month before the history began or after the current one holds no messages yet, which is no silence.
    private static bool IsMonthCovered(CoveredDays covered, int year, int month)
    {
        var monthStart = new DateTime(year, month, 1);
        return monthStart.AddMonths(1) > covered.First && monthStart <= covered.End;
    }

    private static bool IsYearWhollyShown(PeriodBounds? bounds, int year) =>
        bounds is not { } period || period.Covers(new DateTime(year, 1, 1), new DateTime(year + 1, 1, 1));

    // Both views of the card read these, so the member picker and the common-words switch act on both alike.
    private List<(YearlyWords Year, IReadOnlyList<WordElement> Words)> BuildShownYearlyWords()
    {
        var stats = SelectedWordsUserId is null ? AllUsersStatistics : GetUserStatistics(SelectedWordsUserId);
        return stats.WordsByYear.ByYear
            .Where(year => ShownPeriod.HoldsADayOf(year.Year))
            .Select(year => (year, (IReadOnlyList<WordElement>)
            [
                .. year.TopWords.WhereShown(ShowCommonWords, CommonWords)
                    .Where(word => word.Count >= StatisticsDisplayConstants.Highlights.MinUsesForTopWord)
                    .Take(StatisticsDisplayConstants.YearOverYear.TopWordsCount),
            ]))
            .ToList();
    }

    private List<YearlyWordsRow> BuildYearlyWords() => ShownYearlyWords
        .Select(shown => new YearlyWordsRow
        {
            Year = shown.Year.Year,
            YearText = shown.Year.Year.ToString(CultureInfo.InvariantCulture),
            WordOfTheYear = shown.Words.Count > 0 ? shown.Words[0].Word : Placeholder.Missing,
            TopWordsText = shown.Words.Count > 0
                ? string.Join(", ", shown.Words.Select(word => $"{word.Word} ({NumberFormat.Integer(word.Count)})"))
                : Placeholder.Missing,
            TopEmojisText = TopEmojisTextOf(shown.Year),
        })
        .ToList();

    private static string TopEmojisTextOf(YearlyWords year)
    {
        var emojis = string.Join(' ', year.TopEmojis
            .Where(emoji => emoji.Count >= StatisticsDisplayConstants.Highlights.MinUsesForTopEmoji)
            .Take(StatisticsDisplayConstants.YearOverYear.TopEmojisCount)
            .Select(emoji => emoji.Emoji));
        return emojis.Length > 0 ? emojis : Placeholder.Missing;
    }

    private WordFlow BuildWordFlow() =>
        WordFlow.Of([.. ShownYearlyWords.Select(shown => (shown.Year.Year, shown.Words))], UserColorsPalette.Series);

    private List<DeltaRow> BuildDeltaRows()
    {
        var bounds = ShownBounds;
        var covered = CoveredDays;
        return Statistics.YearOverYear.AnnualDeltas
            .Where(d => IsYearWhollyShown(bounds, d.FromYear) && IsYearWhollyShown(bounds, d.ToYear))
            .Select(d =>
            {
                var from = PartialYear(d.FromYear, covered);
                var to = PartialYear(d.ToYear, covered);
                return new DeltaRow
                {
                    FromYear = d.FromYear,
                    ToYear = d.ToYear,
                    Difference = d.Difference,
                    PercentageText = d.PercentageChange is { } percent ? NumberFormat.SignedPercentValue(percent) : Placeholder.Missing,
                    FromNote = from is { } fromPartial ? PeriodLabel.PartialNote(fromPartial) : null,
                    ToNote = to is { } toPartial ? PeriodLabel.PartialNote(toPartial) : null,
                    ChangeNote = PeriodLabel.YearChangeNote(
                        d.FromYear, from?.CoveredFrom,
                        to is { LacksItsEnd: true } ? PeriodLabel.UnfinishedYearNote(d.ToYear, covered.End, ShownPeriod.HistoryGoesOn) : null,
                        "when the chat began", "; "),
                };
            })
            .ToList();
    }

    // The years of the deltas table, with its own numbers and notes, so the chart above it never tells another story.
    private AnnualWaterfall BuildWaterfall()
    {
        var rows = DeltaRows;
        if (rows.Count == 0)
            return AnnualWaterfall.Empty;

        var totals = Statistics.YearOverYear.ByYear.ToDictionary(year => year.Year, year => year.TotalForYear);
        var first = rows[0];
        return new AnnualWaterfall(
        [
            WaterfallStep(first.FromYear, totals[first.FromYear], previousTotal: null, first.FromNote, change: null),
            .. rows.Select(row => WaterfallStep(row.ToYear, totals[row.ToYear], totals[row.FromYear], row.ToNote, row)),
        ]);
    }

    private static AnnualWaterfallStep WaterfallStep(int year, int total, int? previousTotal, string? partialNote, DeltaRow? change)
    {
        var yearText = year.ToString(CultureInfo.InvariantCulture);
        List<string> lines = [partialNote is null ? yearText : $"{yearText} ({partialNote})", NumberFormat.Quantity(total, "message")];
        if (change is not null)
        {
            var percent = change.PercentageText == Placeholder.Missing ? "" : $" ({change.PercentageText})";
            lines.Add($"vs {change.FromYear}: {NumberFormat.SignedInteger(change.Difference)}{percent}");
            if (change.ChangeNote is { } note)
                lines.Add(note);
        }
        return new AnnualWaterfallStep(year, total, previousTotal, partialNote is not null, lines);
    }

    private static PartialPeriod? PartialYear(int year, CoveredDays covered) =>
        PartialPeriods.Of(new DateTime(year, 1, 1), TrendPeriodGrouping.Year, covered);
}

public enum ActivityCalendarView
{
    YearMonth,
    DayLevel,
}

public enum YearlyWordsView
{
    Flow,
    Table,
}

public sealed record YearlyWordsRow
{
    public int Year { get; init; }
    public required string YearText { get; init; }
    public required string WordOfTheYear { get; init; }
    public required string TopWordsText { get; init; }
    public required string TopEmojisText { get; init; }
}

public sealed record DeltaRow
{
    public int FromYear { get; init; }
    public int ToYear { get; init; }
    public int Difference { get; init; }
    public required string PercentageText { get; init; }

    public string? FromNote { get; init; }

    public string? ToNote { get; init; }

    /// <summary>Set when the change is not between two whole years; the change then reads muted.</summary>
    public string? ChangeNote { get; init; }
}
