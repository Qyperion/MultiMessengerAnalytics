using ApexCharts;

using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;

using static MultiMessengerAnalytics.Application.Charting.ApexChartOptionsFactory;

namespace MultiMessengerAnalytics.Application.Pages.StatisticTabs;

public class StyleTrendsTabComponent : PeriodTrendsTabBase
{
    protected TrendMetric SelectedMetric
    {
        get => CardView(TrendMetric.MeanMessageLength) is var metric && ShownMetrics.Contains(metric) ? metric : TrendMetric.MeanMessageLength;
        set => KeepCardView(value);
    }

    /// <summary>With one reaction at most on a message, the mean per message draws the reacted share's line again; one
    /// person alone writes nothing but monologues.</summary>
    protected IReadOnlyList<TrendMetric> ShownMetrics => Enum.GetValues<TrendMetric>()
        .Where(metric => HasReactions || !TrendViz.IsReactionMetric(metric))
        .Where(metric => metric != TrendMetric.MonologueSharePercent || !HasOneParticipant)
        .Where(metric => metric != TrendMetric.MeanReactionsPerMessage
                         || Statistics.WholeDialogStatistics.ReactionStatistics is { HasMessagesWithSeveralReactions: true })
        .ToList();

    protected string? ReactionsNote => MissingNote(SourceData.Reactions);

    // A chat without a reaction would draw its reaction lines flat at zero.
    private bool HasReactions => TellsReactions && Statistics.WholeDialogStatistics.ReactionStatistics is { TotalReactions: > 0 };

    protected CompositionDisplayMode CompositionMode
    {
        get => CardView(CompositionDisplayMode.Percent);
        set => KeepCardView(value);
    }

    private IReadOnlyList<TrendSeries> CurrentSummaries => Trends.Summaries[SelectedGrouping];
    private TrendSeries AllSummary => CurrentSummaries.First(series => series.UserId is null);

    protected string SeriesNote => IsGroup
        ? $"Showing the whole-group line plus {ChartedMembers.InSentence}.{GapsNote}"
        : (HasOneParticipant ? "One line, for the only person who wrote." : "One line per participant, plus the aggregate.") + GapsNote;

    private string? GapsNote => SelectedMetric == TrendMetric.VocabularyRichness
        ? $" A line breaks in a {PeriodNoun} of fewer than {RichnessWindowWords} words."
        : IsGroup && StyleMetricRestsOnVolume
            ? $" A member's line breaks in a period where they wrote fewer than {NumberFormat.Integer(StatisticsDisplayConstants.Trends.MinMemberTextMessages)} text messages."
            : null;

    private static string RichnessWindowWords => NumberFormat.Integer(StatisticsConstants.Vocabulary.RichnessWindowWords);

    protected bool HasStyleValues => StyleSeries.Any(series => series.Points.Any(point => point.Value is not null));

    // A metric that reads no text has a value in every period with messages.
    protected string NoStyleValuesText => SelectedMetric == TrendMetric.VocabularyRichness && HasTextMessages
        ? $"No {PeriodNoun} has {RichnessWindowWords} words, so there is no line to draw."
        : NoTextMessagesLine;

    protected IReadOnlyList<NamedTrendSeries> StyleSeries =>
        GetOrCompute($"{nameof(StyleSeries)}:{SelectedGrouping}:{SelectedMetric}", BuildStyleSeries);
    /// <summary>A period without a message has no word or emoji to name, as the comparison above lists none either.</summary>
    protected IReadOnlyList<PeriodHighlight> Highlights => GetOrCompute($"{nameof(Highlights)}:{SelectedGrouping}", () =>
        (IReadOnlyList<PeriodHighlight>)Trends.PeriodHighlights[SelectedGrouping].Where(period => period.MessagesCount > 0).ToList());

    protected WordElement? TopWord(PeriodHighlight period) => period.TopWords.WhereShown(ShowCommonWords, CommonWords).FirstOrDefault();
    protected IReadOnlyList<string> CompositionPriority =>
        CompositionCategoryLabels.ChatPriority(MediaTypes, Tells(SourceData.Calls), Tells(SourceData.Forwards));

    protected IReadOnlyList<CompositionSeries> CompositionSeriesList =>
        GetOrCompute($"{nameof(CompositionSeriesList)}:{SelectedGrouping}:{CompositionMode}", () =>
            TrendViz.CompositionSeriesOf(
                Trends.Composition[SelectedGrouping], CompositionMode, LabelOf, CompositionCategoryLabels.For(MediaTypes)));

    protected IReadOnlyList<TrendSummaryRow> TrendSummaryRows
    {
        get
        {
            string? fromLabel = FromLabel;
            string? toLabel = ToLabel;
            return GetOrCompute(
                $"{nameof(TrendSummaryRows)}:{SelectedGrouping}:{fromLabel}:{toLabel}",
                () => BuildTrendSummaryRows(fromLabel, toLabel));
        }
    }

    private List<DateTime> ComparablePeriodStarts => GetOrCompute($"{nameof(ComparablePeriodStarts)}:{SelectedGrouping}", () =>
        AllSummary.Points.Where(point => point.MessagesCount > 0).Select(point => point.PeriodStart).ToList());

    protected IReadOnlyList<string> ComparablePeriodLabels => GetOrCompute($"{nameof(ComparablePeriodLabels)}:{SelectedGrouping}", () =>
        ComparablePeriodStarts.Select(LabelOf).ToList());

    protected string ComparableOptionLabel(string label) =>
        StylePartialPeriods.NotesByLabel.TryGetValue(label, out var note) ? $"{label} ({note})" : label;

    // The longest in characters stand in for the widest: a partial period's note makes its label longer than any other.
    protected IReadOnlyList<string> WidestComparableOptionLabels => GetOrCompute($"{nameof(WidestComparableOptionLabels)}:{SelectedGrouping}", () =>
        ComparablePeriodLabels.Select(ComparableOptionLabel).OrderByDescending(label => label.Length).Take(WidestOptionLabelsSized).ToList());

    private const int WidestOptionLabelsSized = 3;

    protected string? FromLabel
    {
        get => field is { } label && ComparablePeriodLabels.Contains(label) ? label : DefaultLabel(pair => pair.From);
        set;
    }

    protected string? ToLabel
    {
        get => field is { } label && ComparablePeriodLabels.Contains(label) ? label : DefaultLabel(pair => pair.To);
        set;
    }

    private string? DefaultLabel(Func<(DateTime From, DateTime To), DateTime> end) =>
        DefaultPeriodPair is { } pair ? LabelOf(end(pair)) : null;

    private (DateTime From, DateTime To)? DefaultPeriodPair => GetOrCompute($"{nameof(DefaultPeriodPair)}:{SelectedGrouping}", () =>
        YearOnYearPair(
            DefaultComparedPeriods([.. AllSummary.Points.Select(point => (point.PeriodStart, point.MessagesCount))]), LacksItsEnd));

    protected static string FullPeriodMessages => NumberFormat.Integer(StatisticsDisplayConstants.Trends.LowVolumeMessagesThreshold);

    /// <summary>The periods the charts above do not fade, while two of them are there: a period of a few messages
    /// turns a share or an average upside down. Else every period that had messages, as the lists offer.</summary>
    protected static IReadOnlyList<DateTime> DefaultComparedPeriods(IReadOnlyList<(DateTime Start, int Messages)> periods)
    {
        var full = periods
            .Where(period => period.Messages >= StatisticsDisplayConstants.Trends.LowVolumeMessagesThreshold)
            .Select(period => period.Start)
            .ToList();
        return full.Count >= MinComparedPeriods ? full : [.. periods.Where(period => period.Messages > 0).Select(period => period.Start)];
    }

    private const int MinComparedPeriods = 2;

    private bool LacksItsEnd(DateTime periodStart) =>
        PartialPeriods.Of(periodStart, SelectedGrouping, CoveredDays) is { LacksItsEnd: true };

    /// <summary>The last complete period against the one a year before it. The period still going on reads as a drop,
    /// so it is passed over unless a two-period history would then compare one period with itself.</summary>
    protected static (DateTime From, DateTime To)? YearOnYearPair(IReadOnlyList<DateTime> periodStarts, Func<DateTime, bool> inProgress)
    {
        if (periodStarts.Count == 0)
            return null;

        var to = periodStarts.Count > 2 && inProgress(periodStarts[^1]) ? periodStarts[^2] : periodStarts[^1];
        var yearBefore = to.AddYears(-1);
        var from = periodStarts.Where(start => start <= yearBefore).DefaultIfEmpty(periodStarts[0]).Last();
        return (from, to);
    }

    /// <summary>A thin period distorts a share or an average, but not the day count.</summary>
    protected bool StyleMetricRestsOnVolume => SelectedMetric != TrendMetric.ActiveDays;

    protected IReadOnlyList<PeriodVolume> StylePeriods => GetOrCompute($"{nameof(StylePeriods)}:{SelectedGrouping}", () =>
        (IReadOnlyList<PeriodVolume>)AllSummary.Points
            .Select(point => new PeriodVolume(LabelOf(point.PeriodStart), point.MessagesCount))
            .ToList());

    protected IReadOnlyList<PeriodVolume> CompositionPeriods => GetOrCompute($"{nameof(CompositionPeriods)}:{SelectedGrouping}", () =>
        (IReadOnlyList<PeriodVolume>)Trends.Composition[SelectedGrouping]
            .Select(period => new PeriodVolume(LabelOf(period.PeriodStart), period.TotalMessages))
            .ToList());

    protected PartialPeriodMarks StylePartialPeriods => GetOrCompute($"{nameof(StylePartialPeriods)}:{SelectedGrouping}", () =>
        PartialPeriodsOf(AllSummary.Points.Select(point => point.PeriodStart)));

    protected PartialPeriodMarks CompositionPartialPeriods => GetOrCompute($"{nameof(CompositionPartialPeriods)}:{SelectedGrouping}", () =>
        PartialPeriodsOf(Trends.Composition[SelectedGrouping].Select(period => period.PeriodStart)));

    protected ApexChartOptions<TrendChartPoint> StyleChartOptions =>
        GetOrCompute($"{nameof(StyleChartOptions)}:{SelectedGrouping}:{SelectedMetric}", BuildStyleOptions);

    protected ApexChartOptions<TrendChartPoint> CompositionChartOptions =>
        GetOrCompute($"{nameof(CompositionChartOptions)}:{SelectedGrouping}:{CompositionMode}", BuildCompositionOptions);

    private List<NamedTrendSeries> BuildStyleSeries()
    {
        // A group's tail is left out (it stays in the "All" line) so a many-member chart keeps a readable legend.
        if (IsGroup)
            return SelectGroupSeries(CurrentSummaries, series => series.UserId)
                .Select(selection => new NamedTrendSeries(
                    selection.Series.DisplayName,
                    selection.Color,
                    selection.Series.Points.Select(point => ToGroupPoint(selection.Series, point)).ToList()))
                .ToList();

        return CurrentSummaries
            .Where(series => !HasOneParticipant || series.UserId is not null)
            .Select(series => new NamedTrendSeries(
                series.DisplayName,
                series.UserId is { } userId ? ColorOfMember(userId) : UserColorsPalette.Aggregate,
                series.Points.Select(ToMetricPoint).ToList()))
            .ToList();
    }

    private TrendChartPoint ToMetricPoint(TrendPoint point) =>
        new(LabelOf(point.PeriodStart), TrendViz.SelectMetric(point, SelectedMetric));

    private TrendChartPoint ToGroupPoint(TrendSeries series, TrendPoint point) =>
        series.UserId is not null && StyleMetricRestsOnVolume && point.TextMessagesCount < StatisticsDisplayConstants.Trends.MinMemberTextMessages
            ? new(LabelOf(point.PeriodStart), null)
            : ToMetricPoint(point);

    private ApexChartOptions<TrendChartPoint> BuildStyleOptions()
    {
        var options = CreateChartOptions<TrendChartPoint>(yAxisTitle: TrendViz.MetricLabel(SelectedMetric), xAxisTitle: "Period");
        var styleSeries = StyleSeries;
        options.Colors = [.. styleSeries.Select(series => series.Color)];
        WithPeriodLabels(options, AllSummary.Points.Count);
        if (StyleMetricRestsOnVolume)
            FadeLowVolume(options, StylePeriods);
        MarkPartialPeriods(options, StylePartialPeriods);
        MarkIsolatedPoints(options, [.. styleSeries.Select(series => (series.Points.Select(point => point.Value), series.Color))]);
        TrendViz.ApplyPrecision(options, TrendViz.MetricDecimals(SelectedMetric), listGaps: true, percent: TrendViz.IsShare(SelectedMetric));
        if (StyleMetricRestsOnVolume)
            FitValueAxisToFullPeriods(options, StylePeriods, StyleLines, value => TrendViz.ValueText(SelectedMetric, value));
        else
            StartValueAxisAtZero(options);
        return WithLineCursor(options);
    }

    private IReadOnlyList<IReadOnlyList<TrendChartPoint>> StyleLines => [.. StyleSeries.Select(series => series.Points)];

    protected string? StyleAxisNote => GetOrCompute($"{nameof(StyleAxisNote)}:{SelectedGrouping}:{SelectedMetric}", () =>
        StyleMetricRestsOnVolume && FullPeriodsAxisCap(StylePeriods, StyleLines) is { } cap
            ? FullPeriodsAxisNote(TrendViz.AxisTopText(SelectedMetric, cap))
            : null);

    // A count is not distorted by a thin period, so only the shares fade.
    private ApexChartOptions<TrendChartPoint> BuildCompositionOptions()
    {
        var options = TrendViz.CompositionOptions(
            CompositionSeriesList, Trends.Composition[SelectedGrouping].Count, SelectedGrouping, CompositionMode, "Messages",
            CompositionPartialPeriods);
        return WithLineCursor(CompositionMode == CompositionDisplayMode.Percent ? FadeLowVolume(options, CompositionPeriods) : options);
    }

    private List<TrendSummaryRow> BuildTrendSummaryRows(string? fromLabel, string? toLabel)
    {
        var points = AllSummary.Points;
        var from = points.FirstOrDefault(point => LabelOf(point.PeriodStart) == fromLabel);
        var to = points.FirstOrDefault(point => LabelOf(point.PeriodStart) == toLabel);
        return
        [
            SummaryRow("Messages per period", from, to, point => point.MessagesCount, NumberFormat.Integer, isShare: false),
            SummaryRow(TrendMetric.MeanMessageLength, from, to, NumberFormat.Average),
            SummaryRow(TrendMetric.MicroSharePercent, from, to, NumberFormat.PercentValue),
            SummaryRow(TrendMetric.LongSharePercent, from, to, NumberFormat.PercentValue),
            SummaryRow(TrendMetric.VocabularyRichness, from, to, NumberFormat.Decimal3) with
            {
                Hint = HintOf(MetricKey.VocabularyRichnessOverTime),
            },
            SummaryRow(TrendMetric.MeanEmojiPerMessage, from, to, NumberFormat.Average),
            SummaryRow(TrendMetric.QuestionSharePercent, from, to, NumberFormat.PercentValue),
            .. ShownIf(HasReactions, SummaryRow(TrendMetric.ReactionCoveragePercent, from, to, NumberFormat.PercentValue)),
            .. ShownIf(!HasOneParticipant, SummaryRow(TrendMetric.MonologueSharePercent, from, to, NumberFormat.PercentValue)),
        ];
    }

    private static TrendSummaryRow SummaryRow(TrendMetric metric, TrendPoint? from, TrendPoint? to, Func<double, string> format) =>
        SummaryRow(TrendViz.MetricLabel(metric), from, to, point => TrendViz.MetricValue(point, metric), format, TrendViz.IsShare(metric));

    /// <summary>Two values that print alike ("0.00", "&lt;0.01") read as no change.</summary>
    internal static TrendSummaryRow SummaryRow(
        string metric, TrendPoint? from, TrendPoint? to, Func<TrendPoint, double?> selector, Func<double, string> format, bool isShare)
    {
        double? fromValue = from is null ? null : selector(from);
        double? toValue = to is null ? null : selector(to);
        string firstText = fromValue is { } shownFrom ? format(shownFrom) : Placeholder.Missing;
        string lastText = toValue is { } shownTo ? format(shownTo) : Placeholder.Missing;

        return new TrendSummaryRow
        {
            Metric = metric,
            FirstText = firstText,
            LastText = lastText,
            Direction = fromValue is not { } first || toValue is not { } last || firstText == lastText
                ? TrendDirection.Flat
                : last > first ? TrendDirection.Up : TrendDirection.Down,
            Change = fromValue is { } start && toValue is { } end
                ? ChangeText(start, end, readAlike: firstText == lastText, isShare)
                : Placeholder.Missing,
        };
    }

    private static string ChangeText(double from, double to, bool readAlike, bool isShare) => (readAlike, isShare, from) switch
    {
        (true, _, _) => NumberFormat.Percent(0),
        (_, true, _) => NumberFormat.SignedPercentagePoints(to - from),
        (_, _, 0) => Placeholder.Missing,
        _ => NumberFormat.SignedPercent((to - from) / from),
    };

    protected const string TrendHint =
        "How far the value moved from the first period to the second: in percent of the first value, and in percentage " +
        "points (pp) where the value is itself a share — from 5% to 8% is +3 pp. A dash: a period has no value, or the first one " +
        "is zero and there is nothing to take a percent of.";
}
