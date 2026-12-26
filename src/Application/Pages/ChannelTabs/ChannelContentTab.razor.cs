using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Channel;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Media;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;

namespace MultiMessengerAnalytics.Application.Pages.ChannelTabs;

public class ChannelContentTabComponent : ChannelTabBase
{
    // The text pipeline already ordered the lists.
    private const int TopTextItems = 25;

    private WordsStatistics Words => Statistics.ChannelStatistics.WordsStatistics;

    protected MediaStatistics Media => Statistics.ChannelStatistics.MediaStatistics;

    protected IReadOnlyList<WordElement> TopWords => GetOrCompute(nameof(TopWords), () => (IReadOnlyList<WordElement>)Words.WordsCounts
        .WhereShown(ShowCommonWords, CommonWords)
        .Where(word => word.Word.Length >= StatisticsConstants.Words.DefaultMinWordLength)
        .Take(TopTextItems)
        .ToList());
    protected IReadOnlyList<EmojiElement> TopEmojis => GetOrCompute(nameof(TopEmojis), () =>
        (IReadOnlyList<EmojiElement>)Words.EmojisCounts.Take(TopTextItems).ToList());

    protected string? SignatureHint
    {
        get
        {
            var signature = Statistics.Signature;
            if (signature.IsEmpty)
                return null;

            var posts = NumberFormat.Integer(signature.TextPostsCount);
            var lines = string.Join("; ", signature.Lines.Select(line =>
                $"“{line.Text}” — in {NumberFormat.Integer(line.PostsCount)} of {posts} posts with text"));
            return $"Lines repeated word for word in at least {NumberFormat.Integer(StatisticsConstants.Channel.SignatureMinPostsPercent)}% " +
                $"of posts with text (the channel's signature) are left out of words and emoji, and the links they repeat out of links by host: {lines}.";
        }
    }

    protected IReadOnlyList<HashtagElement> TopHashtags => GetOrCompute(nameof(TopHashtags), () =>
        (IReadOnlyList<HashtagElement>)Words.HashtagCounts.Take(TopTextItems).ToList());
    protected IReadOnlyList<LinkHostAggregate> Links => Media.Links;

    protected string NoLinksText => Statistics.Signature.IsEmpty
        ? "No links in this channel's posts."
        : "No links in this channel's posts outside its signature.";

    // Kept with the derived values: a new list would redraw the treemap on every render.
    protected IReadOnlyList<TreemapTile> HostTiles => GetOrCompute(nameof(HostTiles), () =>
        TreemapTile.Top(Links, StatisticsDisplayConstants.Links.TreemapTopHosts, host => host.Host, host => host.LinksCount));

    protected IReadOnlyList<CategoryPerformance> Categories => Statistics.ContentPerformance.Categories;

    protected string CompositionPriorityText => string.Join(" → ", CompositionPriority);

    // Without post counters the engagement is the reactions alone, so the column says so.
    protected string AverageEngagementTitle => HasPostCounters ? "Average engagement" : "Average reactions";

    protected string AverageEngagementHint => HasPostCounters
        ? "Reactions + comments + forwards per post of this type."
        : "Reactions per post of this type.";
}
