using ApexCharts;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;
using MultiMessengerAnalytics.Domain.Utilities.Extensions;

using static MultiMessengerAnalytics.Application.Charting.ApexChartOptionsFactory;

namespace MultiMessengerAnalytics.Application.Charting;

public enum TrendMetric
{
    MeanMessageLength,
    MicroSharePercent,
    LongSharePercent,
    VocabularyRichness,
    MeanEmojiPerMessage,
    MeanReactionsPerMessage,
    ReactionCoveragePercent,
    QuestionSharePercent,
    MonologueSharePercent,
    ActiveDays,
}

public enum SessionTrendMetric
{
    MedianMessagesPerSession,
    MeanMessagesPerSession,
    MedianDurationMinutes,
    MedianGapBeforeHours,
    SingleMessageSharePercent,
}

public enum CompositionDisplayMode
{
    Percent,
    Absolute,
}

/// <summary>A null <see cref="Value"/> renders as a gap in ApexCharts.</summary>
public sealed record TrendChartPoint(string Period, decimal? Value);

public sealed record CompositionSeries(MessageCompositionCategory Category, string Name, string Color, IReadOnlyList<TrendChartPoint> Points);

public static class TrendViz
{
    /// <summary>Plain text, the bulk of most chats, goes on top and faint, so rarer kinds sit on the axis.</summary>
    public static IReadOnlyList<MessageCompositionCategory> CompositionStackOrder { get; } =
    [
        .. Enum.GetValues<MessageCompositionCategory>().Where(category => category != MessageCompositionCategory.NormalText),
        MessageCompositionCategory.NormalText,
    ];

    public static Fill CompositionFill(IEnumerable<MessageCompositionCategory> categories) => new()
    {
        Type = FillType.Solid,
        Opacity = categories
            .Select(category => category == MessageCompositionCategory.NormalText ? NormalTextFillOpacity : CompositionFillOpacity)
            .ToList(),
    };

    private const double CompositionFillOpacity = 0.85;
    private const double NormalTextFillOpacity = 0.18;

    public static IReadOnlyList<CompositionSeries> CompositionSeriesOf(
        IReadOnlyList<CompositionPeriod> periods, CompositionDisplayMode mode, Func<DateTime, string> labelOf,
        IReadOnlyDictionary<MessageCompositionCategory, string>? labels = null) =>
    [
        .. CompositionStackOrder
            .Where(category => periods.Sum(period => period.Counts[category]) > 0)
            .Select(category => new CompositionSeries(
                category,
                (labels ?? CompositionCategoryLabels.ByCategory)[category],
                CompositionCategoryColors.ByCategory[category],
                [.. periods.Select(period => new TrendChartPoint(labelOf(period.PeriodStart), CompositionValue(period, category, mode)))])),
    ];

    /// <summary>A period without messages has no shares: a gap, never a 0% that would pull the stack down to the axis.</summary>
    private static decimal? CompositionValue(CompositionPeriod period, MessageCompositionCategory category, CompositionDisplayMode mode)
    {
        int count = period.Counts[category];
        if (mode != CompositionDisplayMode.Percent)
            return count;
        return period.TotalMessages > 0 ? Math.Round(100m * count / period.TotalMessages, 1, MidpointRounding.ToEven) : null;
    }

    public static ApexChartOptions<TrendChartPoint> CompositionOptions(
        IReadOnlyList<CompositionSeries> series, int periodCount, TrendPeriodGrouping grouping, CompositionDisplayMode mode,
        string countAxisTitle, PartialPeriodMarks partialPeriods)
    {
        var options = CreateChartOptions<TrendChartPoint>(
            yAxisTitle: mode == CompositionDisplayMode.Percent ? "Share %" : countAxisTitle,
            xAxisTitle: "Period",
            stacked: true);
        options.Colors = [.. series.Select(item => item.Color)];
        options.Fill = CompositionFill(series.Select(item => item.Category));
        options.Stroke = new Stroke { Width = 1, Curve = Curve.Straight };
        UseSparsePeriodLabels(options, periodCount, grouping);

        if (mode == CompositionDisplayMode.Percent)
            UseHundredPercentAxis(options);

        MarkIsolatedStackPeriods(options, StackBands(series.Select(item => (item.Points, item.Color))));
        MarkPartialPeriods(options, partialPeriods);
        return ApplyPrecision(options, 1, percent: mode == CompositionDisplayMode.Percent);
    }

    public static int MetricDecimals(TrendMetric metric) => metric switch
    {
        TrendMetric.VocabularyRichness => 3,
        TrendMetric.MeanEmojiPerMessage => 3,
        TrendMetric.MeanReactionsPerMessage => 3,
        TrendMetric.ActiveDays => 0,
        _ => 1,
    };

    public static bool IsShare(TrendMetric metric) => metric is TrendMetric.MicroSharePercent
        or TrendMetric.LongSharePercent
        or TrendMetric.ReactionCoveragePercent
        or TrendMetric.QuestionSharePercent
        or TrendMetric.MonologueSharePercent;

    /// <summary>A value as a mark over the plot names it: with the chart's decimals and the unit its axis title carries.</summary>
    public static string ValueText(TrendMetric metric, double value) =>
        WithUnit(metric, MetricDecimals(metric) > 1 ? NumberFormat.Decimal3(value) : NumberFormat.UpToOneDecimal(value));

    public static string ValueText(SessionTrendMetric metric, double value) => WithUnit(metric, NumberFormat.UpToOneDecimal(value));

    /// <summary>The end of a capped axis as its note names it, in the metric's unit.</summary>
    public static string AxisTopText(TrendMetric metric, RoundValueAxis axis) => WithUnit(metric, axis.TopText);

    public static string AxisTopText(SessionTrendMetric metric, RoundValueAxis axis) => WithUnit(metric, axis.TopText);

    private static string WithUnit(TrendMetric metric, string number) => IsShare(metric) ? $"{number}%" : number;

    private static string WithUnit(SessionTrendMetric metric, string number) => metric switch
    {
        SessionTrendMetric.SingleMessageSharePercent => $"{number}%",
        SessionTrendMetric.MedianDurationMinutes => $"{number} min",
        SessionTrendMetric.MedianGapBeforeHours => $"{number} h",
        _ => number,
    };

    /// <summary>The step a chat's trends open on: the finest whose typical period holds enough messages not to be faded,
    /// so a rare chat does not open on a chart of faded months; the coarsest when none does.</summary>
    public static TrendPeriodGrouping StartingGrouping(IReadOnlyDictionary<TrendPeriodGrouping, IReadOnlyList<TrendSeries>> summaries) =>
        Enum.GetValues<TrendPeriodGrouping>().FirstOrDefault(
            grouping => summaries.TryGetValue(grouping, out var series)
                && series.FirstOrDefault(line => line.UserId is null) is { } chat
                && chat.Points.Median(point => point.MessagesCount) >= StatisticsDisplayConstants.Trends.LowVolumeMessagesThreshold,
            TrendPeriodGrouping.Year);

    public static bool IsReactionMetric(TrendMetric metric) =>
        metric is TrendMetric.MeanReactionsPerMessage or TrendMetric.ReactionCoveragePercent;

    public static bool IsShare(SessionTrendMetric metric) => metric == SessionTrendMetric.SingleMessageSharePercent;

    /// <summary>A median needs a few sessions, so it leaves out the periods of fewer; a mean or a share has a value for any period with one.</summary>
    public static bool IsMedian(SessionTrendMetric metric) => metric is SessionTrendMetric.MedianMessagesPerSession
        or SessionTrendMetric.MedianDurationMinutes
        or SessionTrendMetric.MedianGapBeforeHours;

    public static decimal? SelectMetric(TrendPoint point, TrendMetric metric) =>
        metric == TrendMetric.ActiveDays ? point.ActiveDays : Round(MetricValue(point, metric), MetricDecimals(metric));

    /// <summary>Unrounded: a chart point rounds it through <see cref="SelectMetric"/>, a table formats it itself.</summary>
    public static double? MetricValue(TrendPoint point, TrendMetric metric) => metric switch
    {
        TrendMetric.MeanMessageLength => point.MeanMessageLength,
        TrendMetric.MicroSharePercent => point.MicroSharePercent,
        TrendMetric.LongSharePercent => point.LongSharePercent,
        TrendMetric.VocabularyRichness => point.VocabularyRichness,
        TrendMetric.MeanEmojiPerMessage => point.MeanEmojiPerMessage,
        TrendMetric.MeanReactionsPerMessage => point.MeanReactionsPerMessage,
        TrendMetric.ReactionCoveragePercent => point.ReactionCoveragePercent,
        TrendMetric.QuestionSharePercent => point.QuestionSharePercent,
        TrendMetric.MonologueSharePercent => point.MonologueSharePercent,
        TrendMetric.ActiveDays => point.ActiveDays,
        _ => null,
    };

    public static string MetricLabel(TrendMetric metric) => metric switch
    {
        TrendMetric.MeanMessageLength => "Average message length (chars)",
        TrendMetric.MicroSharePercent => "Micro messages %",
        TrendMetric.LongSharePercent => "Long messages %",
        TrendMetric.VocabularyRichness => "Vocabulary richness",
        TrendMetric.MeanEmojiPerMessage => "Average emoji per message",
        TrendMetric.MeanReactionsPerMessage => "Average reactions per message",
        TrendMetric.ReactionCoveragePercent => "Messages with reactions %",
        TrendMetric.QuestionSharePercent => "Question rate %",
        TrendMetric.MonologueSharePercent => "In monologues %",
        TrendMetric.ActiveDays => "Active days",
        _ => metric.ToString(),
    };

    /// <param name="monologueMinLength">The messages in a row a monologue takes under the chat's settings.</param>
    public static string MetricDescription(TrendMetric metric, int monologueMinLength) => metric switch
    {
        TrendMetric.MeanMessageLength => "Average characters in a text message.",
        TrendMetric.MicroSharePercent => "Share of text messages under the micro-length threshold.",
        TrendMetric.LongSharePercent => "Share of text messages at or above the long threshold.",
        TrendMetric.VocabularyRichness =>
            $"Average share of distinct words in every run of {NumberFormat.Integer(StatisticsConstants.Vocabulary.RichnessWindowWords)} words in a row.",
        TrendMetric.MeanEmojiPerMessage => "Average emoji per text message.",
        TrendMetric.MeanReactionsPerMessage => "Average reactions received per message.",
        TrendMetric.ReactionCoveragePercent => "Share of messages that got at least one reaction.",
        TrendMetric.QuestionSharePercent => "Share of text messages containing a question mark.",
        TrendMetric.MonologueSharePercent =>
            $"Share of messages in monologues: runs of at least {NumberFormat.Quantity(monologueMinLength, "message")} by one author.",
        TrendMetric.ActiveDays => "Distinct days with at least one message.",
        _ => string.Empty,
    };

    public static decimal? SelectSessionMetric(SessionTrendPeriod period, SessionTrendMetric metric) => metric switch
    {
        SessionTrendMetric.MedianMessagesPerSession => Round(period.MedianMessagesPerSession, 1),
        SessionTrendMetric.MeanMessagesPerSession => Round(period.MeanMessagesPerSession, 1),
        SessionTrendMetric.MedianDurationMinutes => Round(period.MedianDuration?.TotalMinutes, 1),
        SessionTrendMetric.MedianGapBeforeHours => Round(period.MedianGapBefore?.TotalHours, 1),
        SessionTrendMetric.SingleMessageSharePercent => Round(period.SingleMessageSessionSharePercent, 1),
        _ => null,
    };

    public static string SessionMetricLabel(SessionTrendMetric metric) => metric switch
    {
        SessionTrendMetric.MedianMessagesPerSession => "Median messages per session",
        SessionTrendMetric.MeanMessagesPerSession => "Average messages per session",
        SessionTrendMetric.MedianDurationMinutes => "Median session duration (min)",
        SessionTrendMetric.MedianGapBeforeHours => "Median gap before session (h)",
        SessionTrendMetric.SingleMessageSharePercent => "Single-message sessions %",
        _ => metric.ToString(),
    };

    public static string SessionMetricDescription(SessionTrendMetric metric) => metric switch
    {
        SessionTrendMetric.MedianMessagesPerSession => "Typical session length in messages.",
        SessionTrendMetric.MeanMessagesPerSession => "Average session length in messages.",
        SessionTrendMetric.MedianDurationMinutes => "Typical time from a session's first to last message.",
        SessionTrendMetric.MedianGapBeforeHours => "Typical silence before a session starts.",
        SessionTrendMetric.SingleMessageSharePercent => "Share of sessions that are a single message.",
        _ => string.Empty,
    };

    /// <param name="percent">The values are shares: the tooltip writes them with "%"; the axis has it in its title.</param>
    public static ApexChartOptions<T> ApplyPrecision<T>(
        ApexChartOptions<T> options, int decimals, bool listGaps = false, bool percent = false) where T : class
    {
        options.Tooltip ??= new Tooltip();
        options.Tooltip.Shared = true;
        options.Tooltip.Intersect = false;
        options.Tooltip.Y ??= new TooltipY();
        // ApexCharts leaves a series out of the shared tooltip when its formatted value is undefined.
        string gapText = listGaps ? $"'{Placeholder.Missing}'" : "undefined";
        options.Tooltip.Y.Formatter = percent
            ? ApexFormatterJs.PercentUpToDecimals(decimals, gapText)
            : ApexFormatterJs.UpToDecimals(decimals, gapText);

        if (options.Yaxis is { Count: > 0 })
        {
            options.Yaxis[0].Labels ??= new YAxisLabels();
            options.Yaxis[0].Labels.Formatter = ApexFormatterJs.UpToDecimals(decimals);
        }

        return options;
    }

    public static IReadOnlyList<(IReadOnlyList<decimal?> Values, string Color)> StackBands(
        IEnumerable<(IReadOnlyList<TrendChartPoint> Points, string Color)> series) =>
        [.. series.Select(item => ((IReadOnlyList<decimal?>)[.. item.Points.Select(point => point.Value)], item.Color))];

    public static decimal? Round(double? value, int decimals) =>
        value is { } metric ? RoundChartValue(metric, decimals) : null;

    public static IEnumerable<double> PlottedValues(IEnumerable<TrendChartPoint> points) =>
        points.Select(point => point.Value).OfType<decimal>().Select(value => (double)value);
}
