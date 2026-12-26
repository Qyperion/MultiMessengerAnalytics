using ApexCharts;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;

namespace MultiMessengerAnalytics.Application.Components.StatisticSections;

public class WordsComparisonPrivateSectionComponent : ComponentBase
{
    protected const int PageSize = StatisticsDisplayConstants.Tables.PageSize;
    protected const int TopComparisonCount = StatisticsDisplayConstants.Words.TopComparisonCount;
    protected const int MinWordLength = StatisticsConstants.Words.DefaultMinWordLength;
    protected const int ExclusiveWordsMinCount = StatisticsDisplayConstants.Words.ExclusiveWordsMinCount;
    protected const int ComparisonChartHeight = ChartHeights.FullWidth;

    protected static int EmojiComparisonChartHeight => ApexChartOptionsFactory.EmojiCategoryChartHeight(ComparisonChartHeight);

    [Parameter, EditorRequired] public IReadOnlyList<UserMessagesStatistics> UsersStatistics { get; set; } = default!;
    [Parameter] public IReadOnlyList<UserComparisonChartItem> WordComparisonChartItems { get; set; } = [];
    [Parameter] public IReadOnlyList<UserComparisonChartItem> EmojiComparisonChartItems { get; set; } = [];

    /// <summary>The same rows as <see cref="WordComparisonChartItems"/> when exactly two people are compared.</summary>
    [Parameter] public MirroredBars? WordComparisonBars { get; set; }

    [Parameter] public MirroredBars? EmojiComparisonBars { get; set; }

    [Parameter, EditorRequired] public ApexChartOptions<UserComparisonChartItem> WordsComparisonChartOptions { get; set; } = default!;
    [Parameter, EditorRequired] public ApexChartOptions<UserComparisonChartItem> EmojisComparisonChartOptions { get; set; } = default!;
    [Parameter] public IReadOnlyList<ExclusiveWordsRow> ExclusiveWordsRows { get; set; } = [];

    [Parameter, EditorRequired] public string ParticipantNoun { get; set; } = "User";

    protected string Noun => ParticipantNoun.ToLowerInvariant();
}
