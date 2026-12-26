using ApexCharts;

using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Forwards;
using MultiMessengerAnalytics.Domain.Models;

using static MultiMessengerAnalytics.Application.Charting.ApexChartOptionsFactory;

namespace MultiMessengerAnalytics.Application.Pages.StatisticTabs;

/// <summary>Not offered when the source does not tell which messages were forwarded.</summary>
public class ForwardsTabComponent : StatisticsTabBase
{
    protected string NoForwardsText => $"No forwarded messages {InChatOrPeriod}.";

    private const int MaxVisibleSources = 15;

    protected ForwardStatistics? Forwards => Statistics.Forwards;

    // What follows renders only below the markup's check that there are forwards to show.
    private ForwardStatistics Shown =>
        Statistics.Forwards ?? throw new InvalidOperationException("The source does not tell which messages were forwarded.");

    protected bool TellsForwardSources => Tells(SourceData.ForwardSources);

    protected string? ForwardsNote => MissingNote(SourceData.ForwardSources | SourceData.ForwardDates);

    protected int ContentMixSpan => TellsForwardSources ? StatisticsDisplayConstants.GridSpans.HalfRow : StatisticsDisplayConstants.GridSpans.FullRow;

    protected const string ShareOfMessagesTitle = "Share of messages";
    private const string ShareOfMessagesHint = "Forwarded messages as a share of this author's total messages.";
    protected const string ForwardAgeHint = "How old the original post was when it was forwarded here.";

    protected GroupBreakdown ForwardsBreakdown => BuildBreakdown(
        nameof(ForwardsBreakdown),
        rankMetric: user => user.CountStatistics.ForwardedMessagesCount,
        columns:
        [
            BreakdownColumn.Sum("Forwarded", u => u.CountStatistics.ForwardedMessagesCount),
            BreakdownColumn.PerMember(ShareOfMessagesTitle, u => u.CountStatistics.ForwardedShare, NumberFormat.Percent, ShareOfMessagesHint),
        ]);

    protected readonly TableStatItem[] TableStats =
    [
        CountStat("Forwarded", s => s.CountStatistics.ForwardedMessagesCount),
        TableStatItem.Measure(ShareOfMessagesTitle, s => s.CountStatistics.ForwardedShare, NumberFormat.Percent, ShareOfMessagesHint),
    ];

    protected string ForwardedShareOfMessages => NumberFormat.Percent(AllUsersStatistics.CountStatistics.ForwardedShare ?? 0);

    protected string? MedianAge => Shown.Age is { } age ? FormatAgeDays(age.MedianDays) : null;

    protected int DistinctSourceCount => Shown.TopSources.Count;

    protected IReadOnlyList<ForwardSourceRow> VisibleSources =>
        GetOrCompute(nameof(VisibleSources), () => Shown.TopSources
            .Take(MaxVisibleSources)
            .Select((source, index) => new ForwardSourceRow(
                Rank: index + 1,
                Name: MemberDisplayName.Of(source.Name, source.SourceUserId),
                Count: source.Count,
                Share: Shown.WithSourceInfoCount > 0 ? (double)source.Count / Shown.WithSourceInfoCount : 0,
                IsHidden: source.IsHidden))
            .ToList());

    protected IReadOnlyList<TreemapTile> SourceTiles => GetOrCompute(nameof(SourceTiles), () =>
        (IReadOnlyList<TreemapTile>)[.. VisibleSources.Select(source => new TreemapTile(source.Name, source.Count))]);

    protected bool HasSources => Shown.WithSourceInfoCount > 0;
    protected bool HasMoreSources => Shown.TopSources.Count > MaxVisibleSources;
    protected bool HasAgeData => Shown.Age is not null;

    protected int AgeChartHeight => TellsForwardSources ? ChartHeights.Half : ChartHeights.FullWidth;

    protected string? ClockSkewNote => Shown.Age is { ClockSkewCount: > 0 and var skewed }
        ? $"{NumberFormat.Quantity(skewed, "forward")} had an original date after the message date (clock skew) and {(skewed == 1 ? "is" : "are")} counted as within a day."
        : null;

    protected IReadOnlyList<ForwardAgeViewModel> AgeViewModels =>
        GetOrCompute(nameof(AgeViewModels), () => (Shown.Age?.Buckets ?? [])
            .Select(bucket => new ForwardAgeViewModel { Label = AgeLabel(bucket.Category), Count = bucket.Count })
            .ToList());

    protected IReadOnlyList<ForwardContentViewModel> ContentMixViewModels =>
        GetOrCompute(nameof(ContentMixViewModels), () => Shown.ContentMix
            .Select(slice => new ForwardContentViewModel
            {
                Type = slice.Type,
                Name = MediaTypeLabels.PluralOfMessages(slice.Type),
                Value = slice.Count,
            })
            .ToList());

    protected ApexChartOptions<ForwardAgeViewModel> AgeChartOptions => GetOrCompute(nameof(AgeChartOptions), () =>
        UseWholeNumberValueAxis(
            UseLabelsAboveColumns(CreateChartOptions<ForwardAgeViewModel>(
                [SeriesColorsPalette.WholeConversation],
                yAxisTitle: "Forwards",
                xAxisTitle: "Age")),
            AgeViewModels.Select(age => (double)age.Count)));

    protected ApexChartOptions<ForwardContentViewModel> ContentMixOptions => GetOrCompute(nameof(ContentMixOptions), () =>
        CreateCircularChartOptions<ForwardContentViewModel>(
            [.. ContentMixViewModels.Select(slice => MediaTypeColors.Of(slice.Type))], donutTotalLabel: "Forwarded"));

    private static string FormatAgeDays(double days) => DurationFormat.FromSeconds(TimeSpan.FromDays(days).TotalSeconds);

    private static string AgeLabel(ForwardAgeCategory category) => category switch
    {
        ForwardAgeCategory.SameDay => $"<{Days(StatisticsConstants.Forwards.SameDayUnderDays)}",
        ForwardAgeCategory.Week => $"{NumberFormat.Integer(StatisticsConstants.Forwards.SameDayUnderDays)}–{Days(StatisticsConstants.Forwards.WeekUnderDays)}",
        ForwardAgeCategory.Month => $"{NumberFormat.Integer(StatisticsConstants.Forwards.WeekUnderDays)}–{Days(StatisticsConstants.Forwards.MonthUnderDays)}",
        ForwardAgeCategory.Older => $"≥{Days(StatisticsConstants.Forwards.MonthUnderDays)}",
        _ => category.ToString(),
    };

    private static string Days(double days) => NumberFormat.Quantity((long)days, "day");
}

public sealed record ForwardSourceRow(int Rank, string Name, int Count, double Share, bool IsHidden);

public class ForwardAgeViewModel
{
    public required string Label { get; set; }
    public int Count { get; set; }
}

public class ForwardContentViewModel
{
    public required MediaType Type { get; set; }
    public required string Name { get; set; }
    public int Value { get; set; }
}
