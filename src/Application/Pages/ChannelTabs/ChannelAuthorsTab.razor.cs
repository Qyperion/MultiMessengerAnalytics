using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Channel;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;

namespace MultiMessengerAnalytics.Application.Pages.ChannelTabs;

/// <summary>Registered unconditionally; the page's visibility gate hides it when no post carries a signature.</summary>
public class ChannelAuthorsTabComponent : ChannelTabBase
{
    protected AuthorSignatureStatistics Authors => Statistics.Authors;

    private const int TopAuthorsCount = GroupPresentationContext.DefaultTopK;

    // Below it the chart draws the same few rows as the table under it.
    private const int MinAuthorsForChart = 4;

    protected bool ShowsAuthorsChart => Authors.Authors.Count >= MinAuthorsForChart;

    protected const string IntroMessage = "Posts attributed to the admin who signed them.";

    protected string IntroDetails =>
        "Unsigned posts are listed as the channel itself. An admin is known by their profile, else by the signed name, " +
        "so two admins of one name count as one."
        + (AuthorsBreakdown.HasOthers ? " The per-author columns show — on the folded Others row." : string.Empty);

    private string EngagementRateHint =>
        $"{HintOf(MetricKey.EngagementRate)} An author's rate " +
        "averages only their posts, so it can sit above or below the channel's.";

    private IReadOnlyList<ChannelAuthor> SigningAuthors =>
        Authors.SigningAuthors.ToList();

    protected string SigningAuthorsValue => NumberFormat.Integer(SigningAuthors.Count);

    protected string SignedPostsValue => NumberFormat.Integer(Authors.SignedPostsCount);

    protected string SignedPostsShare => NumberFormat.Percent((double)Authors.SignedPostsCount / Statistics.Posts.Count);

    // Authors come ranked by posts descending.
    private ChannelAuthor? MostProlific => SigningAuthors.FirstOrDefault();

    protected string MostProlificName => MostProlific?.DisplayName ?? Placeholder.Missing;

    protected string MostProlificPosts =>
        MostProlific is { } author ? NumberFormat.Quantity(author.PostsCount, "post") : string.Empty;

    // A non-null EngagementRate means at least one post cleared the view floor, so a few-view author cannot win.
    private ChannelAuthor? BestByMeanViews => SigningAuthors
        .Where(author => author.MeanViews.HasValue && author.EngagementRate.HasValue)
        .OrderByDescending(author => author.MeanViews)
        .ThenBy(author => author.Key, StringComparer.Ordinal)
        .FirstOrDefault();

    protected string BestMeanViewsName => BestByMeanViews?.DisplayName ?? Placeholder.Missing;

    protected string BestMeanViewsValue =>
        BestByMeanViews is { } author ? $"{Compact(author.MeanViews)} average views" : string.Empty;

    protected GroupBreakdown AuthorsBreakdown => GetOrCompute(nameof(AuthorsBreakdown), BuildAuthorsBreakdown);

    private const string TopTypeTitle = "Top type";

    private static readonly IReadOnlyList<string> ColumnTitles =
        ["Posts", "Share", "Views", "Average views", "Engagement", "Engagement rate", TopTypeTitle, "Active"];

    // Without the counters a post's engagement is its reactions alone, so that column goes by their name.
    private static readonly IReadOnlyList<string> ColumnTitlesWithoutCounters =
        ["Posts", "Share", "Reactions", TopTypeTitle, "Active"];

    private static readonly int[] ColumnsWithoutCounters = [0, 1, 4, 6, 7];

    private IReadOnlyList<T> ShownColumns<T>(IReadOnlyList<T> columns) =>
        HasPostCounters ? columns : [.. ColumnsWithoutCounters.Select(index => columns[index])];

    private IReadOnlyList<string> ShownTitles => HasPostCounters ? ColumnTitles : ColumnTitlesWithoutCounters;

    private GroupBreakdown BuildAuthorsBreakdown() =>
        GroupPresentationContext.FoldTopK(
            Authors.Authors,
            ShownTitles,
            TopAuthorsCount,
            rowFactory: (author, rank) => new GroupBreakdownRow(
                Rank: rank,
                Name: RowName(author),
                BarValue: author.PostsCount,
                Cells: ShownColumns(AuthorCells(author)),
                IsOthers: false)
            {
                SortValues = ShownColumns(AuthorSortValues(author)),
            },
            othersCells: tail => ShownColumns(FoldedCells(tail))) with
        {
            ColumnHints = [null, null, null, null, null, EngagementRateHint],
            TagColumns = new HashSet<int> { ShownTitles.ToList().IndexOf(TopTypeTitle) },
        };

    private static string RowName(ChannelAuthor author) =>
        author.IsChannelPseudoAuthor ? $"{author.DisplayName} (unsigned posts)" : author.DisplayName;

    private IReadOnlyList<string> AuthorCells(ChannelAuthor author) =>
    [
        NumberFormat.Integer(author.PostsCount),
        NumberFormat.Percent(author.Share),
        CompactInColumn(author.TotalViews),
        CompactInColumn(author.MeanViews),
        NumberFormat.CompactInColumn(author.TotalEngagement),
        Percent(author.EngagementRate),
        CompositionCategoryLabels.ForChannels[author.TopCategory],
        PeriodLabel.DayRange(author.FirstPostDate, author.LastPostDate, Statistics.Configuration.DayBoundary),
    ];

    private static IReadOnlyList<double?> AuthorSortValues(ChannelAuthor author) =>
    [
        author.PostsCount,
        author.Share,
        author.TotalViews,
        author.MeanViews,
        author.TotalEngagement,
        author.EngagementRate,
        null,
        null,
    ];

    private IReadOnlyList<string> FoldedCells(IReadOnlyList<ChannelAuthor> tail) =>
    [
        NumberFormat.Integer(tail.Sum(author => author.PostsCount)),
        NumberFormat.Percent(tail.Sum(author => author.Share)),
        tail.Any(author => author.TotalViews.HasValue)
            ? NumberFormat.CompactInColumn(tail.Sum(author => author.TotalViews ?? 0))
            : Placeholder.Missing,
        Placeholder.Missing,
        NumberFormat.CompactInColumn(tail.Sum(author => author.TotalEngagement)),
        Placeholder.Missing,
        Placeholder.Missing,
        PeriodLabel.DayRange(
            tail.Min(author => author.FirstPostDate), tail.Max(author => author.LastPostDate), Statistics.Configuration.DayBoundary),
    ];
}
