using ApexCharts;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;

namespace MultiMessengerAnalytics.Application.Components.StatisticSections;

public class OverviewPrivateSectionComponent : ComponentBase
{
    protected const string AsymmetryNote =
        "Each bar starts at 1×, where the two are level, and reaches toward whoever does more: twice as long is twice " +
        "as much, and the number at its end says how many times more.";

    protected static readonly string TopMessagesHint =
        $"Each row adds up each person's longest messages — the {StatisticsConstants.TopMessages.TopCounts[0]} longest, " +
        $"the {StatisticsConstants.TopMessages.TopCounts[1]} longest and so on: their words, characters and characters " +
        "per message.";

    [Parameter, EditorRequired] public DialogAnalysisResult Statistics { get; set; } = default!;

    [Parameter] public bool IsSavedMessages { get; set; }
    [Parameter, EditorRequired] public IReadOnlyList<UserMessagesStatistics> UsersStatistics { get; set; } = default!;
    [Parameter, EditorRequired] public IReadOnlyList<OverviewStatsSection> StatsSections { get; set; } = default!;
    [Parameter, EditorRequired] public ApexChartOptions<UserMessagesStatistics> RatioMessagesDonutOptions { get; set; } = default!;
    [Parameter, EditorRequired] public IReadOnlyList<AverageLengthEntry> AverageMessageLengths { get; set; } = default!;
    [Parameter, EditorRequired] public ApexChartOptions<UserMessagesStatistics> RatioCharsDonutOptions { get; set; } = default!;
    [Parameter, EditorRequired] public ApexChartOptions<ChartPoint> MessagesDistributionByCountOptions { get; set; } = default!;
    [Parameter, EditorRequired] public ApexChartOptions<ChartPoint> MessagesDistributionByPercentOptions { get; set; } = default!;
    [Parameter] public int TopCount { get; set; }

    /// <summary>Set while the shown chat or period holds no text message: the charts of characters and of lengths then have
    /// nothing to draw.</summary>
    [Parameter] public string? NoTextMessagesLine { get; set; }

    /// <summary>Null where the chat is not between exactly two people.</summary>
    [Parameter] public AsymmetryProfile? Asymmetry { get; set; }
    [Parameter] public IReadOnlyList<string> AsymmetryColors { get; set; } = [];
    [Parameter] public TableItem[] TopCountEnumeration { get; set; } = [];
    [Parameter] public IReadOnlyList<CountStatistics> TopAllMsgStat { get; set; } = [];

    protected static string LengthText(AverageLengthEntry entry) =>
        entry.Length is { } length ? NumberFormat.Average(length) : Placeholder.Missing;

    protected static string? LengthUnit(AverageLengthEntry entry) => entry.Length is null ? null : "chars";

    protected static string MeanLengthText(CountStatistics counts) =>
        counts.MeanMessageLength is { } length ? NumberFormat.Average(length) : Placeholder.Missing;

    /// <summary>A column each, the whole chat last, and left out where it would repeat the only person of the chat.</summary>
    protected IReadOnlyList<UserMessagesStatistics> TableUsersStatistics =>
    [
        .. ComparisonColumns.Participants(Statistics.UsersStatistics),
        .. ComparisonColumns.Aggregate(Statistics.UsersStatistics) is { } all ? [all] : Array.Empty<UserMessagesStatistics>(),
    ];

    /// <summary>Null outside a conversation's statistics page.</summary>
    [CascadingParameter(Name = CascadeNames.CardViews)]
    public CardViews? PageCardViews { get; set; }

    private readonly CardViews _ownCardViews = new();

    private CardViews CardViews => PageCardViews ?? _ownCardViews;

    protected DistributionScaleMode LengthDistributionScale
    {
        get => CardViews.Get(CardViews.KeyOf(this, nameof(LengthDistributionScale)), DistributionScaleMode.Absolute);
        set => CardViews.Set(CardViews.KeyOf(this, nameof(LengthDistributionScale)), value);
    }

    protected ApexChartOptions<ChartPoint> LengthDistributionOptions =>
        LengthDistributionScale == DistributionScaleMode.Percent
            ? MessagesDistributionByPercentOptions
            : MessagesDistributionByCountOptions;

    /// <summary>Members only: the ranges are cut to equal shares of all messages, so "All" is flat.</summary>
    protected IReadOnlyList<ChartSeries> LengthDistributionSeries =>
    [
        .. ((LengthDistributionScale == DistributionScaleMode.Percent
                ? Statistics.BaseChartStatistics.MessagesLengthDistributionByPercentChart
                : Statistics.BaseChartStatistics.MessagesLengthDistributionByCountChart) ?? [])
            .Where(series => series.UserId is not null)
            .Select(series => series with { Points = [.. series.Points.Zip(LengthRangeLabels, (point, label) => point with { X = label })] }),
    ];

    private IEnumerable<string> LengthRangeLabels =>
        Statistics.BaseChartStatistics.MessageLengthRanges.Select(range => NumberFormat.IntegerRange(range.From, range.To));

    protected bool LengthDistributionInPercent => LengthDistributionScale == DistributionScaleMode.Percent;

    private (DialogAnalysisResult Statistics, DistributionScaleMode Scale, MirroredBars? Bars)? _mirroredLengthDistribution;

    /// <summary>Null unless exactly two people wrote: Saved Messages and a chat with a third author keep the lines.</summary>
    protected MirroredBars? MirroredLengthDistribution
    {
        get
        {
            if (_mirroredLengthDistribution is { } drawn
                && ReferenceEquals(drawn.Statistics, Statistics)
                && drawn.Scale == LengthDistributionScale)
                return drawn.Bars;

            var bars = LengthDistributionSeries is [var left, var right]
                ? new MirroredBars(SideOf(left), SideOf(right))
                : null;
            _mirroredLengthDistribution = (Statistics, LengthDistributionScale, bars);
            return bars;
        }
    }

    private static MirroredBarSide SideOf(ChartSeries series) =>
        new(series.DisplayName, [.. series.Points.Select(point => new MirroredBarPoint(point.X, point.Y))]);
}
