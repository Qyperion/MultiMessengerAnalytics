using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.Domain.DataAnalysis.Channel;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;

namespace MultiMessengerAnalytics.Application.Pages.Channels;

public class ChannelStatsComponent : ConversationStatsPageBase
{
    // Route-bound: every @page template declares the segment.
    [Parameter]
    public string ChannelId { get; set; } = default!;

    protected override string ConversationId => ChannelId;

    // The kind-qualified key, never the raw id an equal-id group could share.
    protected override DialogId ResidencyKey => ResidencyKeys.ForChannel(ChannelId);

    protected override string StatisticsRoute => AppRoutes.ChannelStatistics(ChannelId);

    protected override string LoadingRoute => AppRoutes.ChannelLoading(ChannelId);

    protected DtoChannel? Channel => AppState.Channels.FirstOrDefault(c => c.Id == ChannelId);

    protected ChannelAnalysisResult? Statistics => AppState.Residency.GetChannelStatistics(ResidencyKey);

    protected override bool HasStatistics => Statistics is not null;

    protected override bool IsEmptyConversation => AppState.Residency.IsEmptyConversation(ResidencyKey);

    protected string? Title => Statistics?.TargetChannelName ?? Channel?.Title;
    protected string? Username => Channel?.Username;

    // Without post counters there are no view or subscriber counts to date.
    protected bool HasPostCounters => AppState.Services.Tells(ProviderData.PostCounters);

    protected int? SubscribersCount => !HasPostCounters
        ? null
        : Statistics?.SubscribersCount ?? (Channel is { SubscribersCount: > 0 } channel ? channel.SubscribersCount : null);

    protected override ConversationHeaderFacts HeaderFacts => ConversationHeaderFacts.OfChannel(Statistics, Username, SubscribersCount);

    // The last counter refresh of recent posts, or the first load before any refresh went through.
    protected string CountersAsOf => Statistics is not null
        ? DateFormat.DayAndTime(Statistics.CountersFetchedAt)
        : string.Empty;

    protected string CountersHint => HasUnrefreshedPosts ? $"{CounterRefreshNote} {UnrefreshedPostsNote}" : CounterRefreshNote;

    private const string CounterRefreshNote =
        "Views, forwards and comment counts for recent posts are refreshed on each load; reaction counts refresh only " +
        "for newly downloaded posts.";

    private int CounterRefreshWindowDays => AppState.StatisticsSettings.EffectiveCounterRefreshWindowDays;
    private int CounterRefreshMaxPosts => AppState.StatisticsSettings.EffectiveCounterRefreshMaxPosts;

    private bool HasUnrefreshedPosts =>
        Statistics is { } stats
        && (stats.Posts.Count > CounterRefreshMaxPosts
            || stats.Posts.Any(post => post.Date < stats.CountersFetchedAt.AddDays(-CounterRefreshWindowDays)));

    private string UnrefreshedPostsNote =>
        $"Posts older than {CounterRefreshWindowDays} days, or beyond the {NumberFormat.Integer(CounterRefreshMaxPosts)} most recent, " +
        "keep the counts of their last refresh.";

    private readonly ReferenceCached<(ChannelAnalysisResult? Statistics, bool ShowDebug), IReadOnlyList<StatTabDefinition>> _visibleStatTabs = new();

    /// <summary>The same list until the analysis or the Debug setting changes, so the simple view's row is built once.</summary>
    protected override IReadOnlyList<StatTabDefinition> VisibleStatTabs => _visibleStatTabs.Get(
        (Statistics, AppState.Settings.HasFlag(UserSettings.ShowDebugTab)),
        sources => ChannelStatTabs.VisibleFor(sources.Statistics, sources.ShowDebug));

    protected override IReadOnlyList<StatTabPick> SimpleViewTabs => ChannelStatTabs.SimpleView;

    /// <summary>Keyed by the analysis too: a different result must rebuild every tab and chart, which otherwise keep the
    /// old data.</summary>
    protected (ChannelAnalysisResult? Statistics, bool IsSimpleView, string? GuestKey) TabsKey =>
        (Statistics, IsSimpleView, GuestPaneKey);

    private readonly ReferenceCached<(IReadOnlyList<StatTabDefinition> Tabs, string ChannelId), IReadOnlyList<PageTabLink>> _tabTree = new();

    protected IReadOnlyList<PageTabLink> PageTabs => PageTabsOf(
        _tabTree.Get((VisibleStatTabs, ChannelId), sources => PageTabLink.TreeOf(sources.Tabs, tab => tab.Title, UrlOf)),
        UrlOf);

    private string UrlOf(string tabKey, string? subTabKey) => StatisticsRoute + StatTabUrlState.ToQuery(tabKey, subTabKey);
}
