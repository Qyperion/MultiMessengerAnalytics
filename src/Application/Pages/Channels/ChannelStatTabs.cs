using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Pages.ChannelTabs;
using MultiMessengerAnalytics.Domain.DataAnalysis.Channel;

using Fas = Rocket.Surgery.Blazor.FontAwesome6.Free.FaSolid;

namespace MultiMessengerAnalytics.Application.Pages.Channels;

/// <summary>Keys and order are part of the page address.</summary>
public static class ChannelStatTabs
{
    public static IReadOnlyList<StatTabDefinition> All { get; } =
    [
        new(OverviewTabKey, "Overview", Fas.Calculator, typeof(ChannelOverviewTab), []),
        new(PostsTabKey, "Posts", Fas.RankingStar, typeof(ChannelPostsTab), []),
        new("engagement", "Engagement", Fas.Heart, typeof(ChannelEngagementTab), []),
        new(ContentTabKey, "Content", Fas.PhotoVideo, typeof(ChannelContentTab), []),
        new("time", "Time", Fas.CalendarAlt, typeof(ChannelTimeTab), []),
        new("trends", "Over time", Fas.ChartLine, typeof(ChannelTrendsTab), []),
        new(AuthorsTabKey, "Authors", Fas.Signature, typeof(ChannelAuthorsTab), []),
        new(HighlightsTabKey, "Highlights", Fas.Trophy, typeof(ChannelHighlightsTab), []),
        new(MessagesTabKey, "Post search", Fas.Envelope, typeof(ChannelMessagesTab), []),
        new(DebugTabKey, "Debug", Fas.Bug, typeof(ChannelDebugTab), []),
    ];

    /// <summary>The tabs the one-row strip of the simple view shows.</summary>
    public static IReadOnlyList<StatTabPick> SimpleView { get; } =
    [
        new(OverviewTabKey),
        new(PostsTabKey),
        new(ContentTabKey),
        new(HighlightsTabKey),
        new(MessagesTabKey),
    ];

    private const string OverviewTabKey = "overview";
    private const string PostsTabKey = "posts";
    private const string ContentTabKey = "content";
    private const string HighlightsTabKey = "highlights";
    private const string MessagesTabKey = "messages";

    private const string DebugTabKey = "debug";
    private const string AuthorsTabKey = "authors";

    public static IReadOnlyList<StatTabDefinition> VisibleFor(ChannelAnalysisResult? statistics, bool showDebug) =>
        [.. All.Where(tab => IsTabVisible(tab, statistics, showDebug))];

    private static bool IsTabVisible(StatTabDefinition tab, ChannelAnalysisResult? statistics, bool showDebug) => tab.Key switch
    {
        DebugTabKey => showDebug,
        // An unsigned corpus is a single pseudo-author.
        AuthorsTabKey => statistics?.Authors.HasSignatures == true,
        _ => true,
    };
}
