using MultiMessengerAnalytics.Application.Components.Visual;
using MultiMessengerAnalytics.Domain.DataAnalysis.Channel;

namespace MultiMessengerAnalytics.Application.Pages.ChannelTabs;

public class ChannelPostsTabComponent : ChannelTabBase
{
    protected PostRanking Ranking
    {
        get => CardView(Rankings[0]) is var kept && Rankings.Contains(kept) ? kept : Rankings[0];
        set => KeepCardView(value);
    }

    // Only the reactions ranking needs no post counter.
    protected IReadOnlyList<PostRanking> Rankings => HasPostCounters
        ? [.. Enum.GetValues<PostRanking>().Where(ranking => ranking != PostRanking.Comments || HasComments)]
        : [PostRanking.Reactions];

    protected IReadOnlyList<PostProjection> RankedPosts => Ranking switch
    {
        PostRanking.Views => Performance.TopByViews,
        PostRanking.Forwards => Performance.TopByForwards,
        PostRanking.Reactions => Performance.TopByReactions,
        PostRanking.Comments => Performance.TopByComments,
        PostRanking.Virality => Performance.TopByVirality,
        _ => [],
    };

    protected string EmptyDescription => Ranking switch
    {
        PostRanking.Views => "No post has been viewed yet; the ranking lists only posts with at least one view.",
        PostRanking.Forwards => "No post has been forwarded yet; the ranking lists only posts with at least one forward.",
        PostRanking.Reactions => "No posts carry reactions.",
        PostRanking.Comments => "No posts drew comments.",
        PostRanking.Virality => $"No forwarded post among {PostsAboveViewFloor}.",
        _ => string.Empty,
    };

    private PostPerformanceStatistics Performance => Statistics.PostPerformance;

    protected static string RankingLabel(PostRanking ranking) => ranking switch
    {
        PostRanking.Virality => "Viral",
        _ => ranking.ToString(),
    };
}
