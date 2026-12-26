using ApexCharts;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;

using static MultiMessengerAnalytics.Application.Charting.ApexChartOptionsFactory;

namespace MultiMessengerAnalytics.Application.Pages.Global.Tabs;

public enum DistributionMetric
{
    Count,
    Percent,
}

public class GlobalAggregatesCountsTabComponent : GlobalAggregatesTabBase
{
    protected ComparisonTableModel CountsTable => GetOrCompute(nameof(CountsTable), () => ScopeTable(CountRows));

    protected string? ForwardsNote => MissingNote(SourceData.Forwards);

    private IReadOnlyList<ScopeStatRow> CountRows =>
    [
        ScopeStatRow.Count("Messages", scope => scope.MessagesCount),
        ScopeStatRow.Count("Text messages", scope => scope.TextMessagesCount),
        ScopeStatRow.Count("Words", scope => scope.WordsCount),
        ScopeStatRow.Count("Characters", scope => scope.CharsCount),
        ScopeStatRow.Count("Lines", scope => scope.LinesCount, HintOf(MetricKey.Lines)),
        .. ShownIf(Tells(SourceData.Forwards), ScopeStatRow.Count("Forwarded", scope => scope.ForwardedMessagesCount)),
        new("Average message length",
            scope => scope.MeanMessageLength is { } length ? NumberFormat.Average(length) : Placeholder.Missing,
            Magnitude: scope => scope.MeanMessageLength),
        new("Median message length",
            scope => scope.MedianMessageLength is { } length ? NumberFormat.Median(length) : Placeholder.Missing,
            Magnitude: scope => scope.MedianMessageLength),
        ScopeStatRow.Count($"Micro messages ({ThresholdFormat.MicroUnder(Configuration)})", scope => scope.MicroMessagesCount),
        ScopeStatRow.Count($"Long messages ({ThresholdFormat.LongFrom(Configuration)})", scope => scope.LongMessagesCount),
        new("Distinct words", scope => NumberFormat.Integer(scope.VocabularyDiversity),
            "How many different words appear across all these chats together; a word used in several chats counts once." +
            (IsGroup ? " Words do not divide among members, so in groups the row has no average other member." : ""),
            Magnitude: scope => scope.VocabularyDiversity),
    ];

    protected DistributionMetric DistMode { get; set; } = DistributionMetric.Percent;

    protected string DistYAxisTitle => DistMode == DistributionMetric.Percent ? "Share %" : "Count";

    protected IReadOnlyList<DistributionPoint> MessageLengthPoints(GlobalScopeView scope) =>
        GetOrCompute($"msgdist:{scope.Key}", () => View.MessageLengthDistribution(scope.Scope));

    // Trimmed so one absurdly long token never exceeds the ApexCharts point limit; percent keeps the untrimmed total.
    protected IReadOnlyList<DistributionPoint> WordLengthPoints(GlobalScopeView scope) =>
        GetOrCompute($"worddist:{scope.Key}", () => Trim(View.WordLengthDistribution(scope.Scope)));

    protected static decimal DistY(DistributionPoint point, DistributionMetric mode) =>
        mode == DistributionMetric.Percent ? RoundChartValue(point.Percent, 2) : point.Count;

    protected bool HasMessageLengthData => Scopes.Any(scope => MessageLengthPoints(scope).Count > 0);
    protected bool HasWordLengthData => Scopes.Any(scope => WordLengthPoints(scope).Count > 0);

    protected ApexChartOptions<DistributionPoint> MessageLengthOptions =>
        GetOrCompute($"msgdistopt:{DistMode}", () => BuildDistributionOptions("Message length (chars)"));

    protected ApexChartOptions<DistributionPoint> WordLengthOptions =>
        GetOrCompute($"worddistopt:{DistMode}", () =>
        {
            var options = BuildDistributionOptions("Word length (chars)");
            UseSparseCategoryLabels(options, Scopes.Max(scope => WordLengthPoints(scope).Count), MaxWordLengthLabels);
            return options;
        });

    private const int MaxWordLengthLabels = 40;

    private ApexChartOptions<DistributionPoint> BuildDistributionOptions(string xAxisTitle) =>
        CreateChartOptions<DistributionPoint>(
            colors: ScopeColors,
            yAxisTitle: DistYAxisTitle,
            xAxisTitle: xAxisTitle);

    private static IReadOnlyList<DistributionPoint> Trim(IReadOnlyList<DistributionPoint> points) =>
        points.Count <= StatisticsDisplayConstants.Activity.MaxChartPoints
            ? points
            : points.Take(StatisticsDisplayConstants.Activity.MaxChartPoints).ToList();
}
