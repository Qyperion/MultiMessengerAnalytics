using ApexCharts;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Channel;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;

using static MultiMessengerAnalytics.Application.Charting.ApexChartOptionsFactory;

namespace MultiMessengerAnalytics.Application.Pages.ChannelTabs;

public class ChannelEngagementTabComponent : ChannelTabBase
{
    protected EngagementStatistics Engagement => Statistics.Engagement;

    protected string TotalViewsValue => Compact(Engagement.TotalViews);
    protected string TotalForwardsValue => Compact(Engagement.TotalForwards);
    protected string TotalReactionsValue => NumberFormat.Compact(Engagement.TotalReactions);
    protected string TotalCommentsValue => Compact(Engagement.TotalComments);

    protected string EngagementRateValue => Percent(Engagement.EngagementRate);
    protected string CommentRateValue => Percent(Engagement.CommentRate);
    protected bool HasCustomEmojiReactions => Engagement.CustomEmojiReactions > 0;
    protected string CustomEmojiValue => NumberFormat.Integer(Engagement.CustomEmojiReactions);

    // At the subscriber tier a paid star looks like a plain "⭐" reaction; they are also in the reaction totals.
    protected bool HasStarReactions => Engagement.PaidStarReactions > 0;
    protected string StarReactionsValue => NumberFormat.Integer(Engagement.PaidStarReactions);

    private EngagementFunnel? Funnel => Engagement.Funnel;
    protected string BreakdownActions => HasComments ? "reacted, commented and forwarded" : "reacted and forwarded";
    protected string ReactedShare => Funnel is { } funnel ? NumberFormat.Percent(funnel.ReactedShare) : Placeholder.Missing;
    protected string CommentedShare => Funnel is { } funnel ? NumberFormat.Percent(funnel.CommentedShare) : Placeholder.Missing;
    protected string ForwardedShare => Funnel is { } funnel ? NumberFormat.Percent(funnel.ForwardedShare) : Placeholder.Missing;

    protected IReadOnlyList<EmojiReactionTotal> Reactions => Engagement.ReactionsByEmoji;
    protected bool HasReactions => Reactions.Count > 0;

    protected string ShareOf(EmojiReactionTotal reaction) => NumberFormat.Percent((double)reaction.Count / Engagement.TotalReactions);

    protected IReadOnlyList<ChartPoint> TopReactionsSeries => Reactions
        .Take(StatisticsDisplayConstants.Reactions.TopReactionsChartCount)
        .Select(reaction => new ChartPoint
        {
            X = ReactionLabel.Glyph(reaction.Emoji, reaction.IsCustomEmoji),
            Y = reaction.Count,
        })
        .ToList();

    // Lower than ChartHeights.FullWidth: the table of every reaction follows the chart in the same card.
    private const int ReactionsChartBaseHeight = 300;

    protected static int ReactionsChartHeight => EmojiCategoryChartHeight(ReactionsChartBaseHeight);

    protected readonly ApexChartOptions<ChartPoint> ReactionsOptions = UseLabelsAboveColumns(UseEmojiCategoryLabels(
        CreateChartOptions<ChartPoint>(colors: [UserColorsPalette.Primary], yAxisTitle: "Reactions", xAxisTitle: "Emoji")));
}
