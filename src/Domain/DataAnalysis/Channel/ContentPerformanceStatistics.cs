using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;
using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Channel;

public sealed class ContentPerformanceStatistics
{
    public IReadOnlyList<CategoryPerformance> Categories { get; } = [];

    /// <param name="facts">Of the very messages in <paramref name="albumPosts"/>: looked up by reference.</param>
    internal ContentPerformanceStatistics(
        IReadOnlyList<MessageFacts> facts, IReadOnlyList<AlbumPost> albumPosts, StatisticsConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(facts);
        ArgumentNullException.ThrowIfNull(albumPosts);

        if (facts.Count == 0)
            return;

        var categories = facts.ToDictionary<MessageFacts, Message, MessageCompositionCategory>(
            fact => fact.Message, fact => MessageClassifier.Classify(fact, configuration), ReferenceEqualityComparer.Instance);
        var albumPostsByCategory = albumPosts.ToLookup(post => categories[post.Representative]);

        Categories = categories.Values
            .GroupBy(category => category)
            .Select(group => BuildCategory(group.Key, group.Count(), [.. albumPostsByCategory[group.Key]]))
            .OrderByDescending(category => category.PostCount)
            .ThenBy(category => category.Category.ToString(), StringComparer.Ordinal)
            .ToList();
    }

    private static CategoryPerformance BuildCategory(
        MessageCompositionCategory category, int postCount, IReadOnlyList<AlbumPost> albumPosts)
    {
        var views = albumPosts.Select(post => post.Views).OfType<int>().ToList();

        return new CategoryPerformance
        {
            Category = category,
            PostCount = postCount,
            MeanViews = views.Count > 0 ? views.Average() : null,
            MeanEngagement = albumPosts.Count > 0 ? albumPosts.Average(post => (double)post.EngagementActions) : null,
        };
    }
}

public sealed record CategoryPerformance
{
    public required MessageCompositionCategory Category { get; init; }
    public required int PostCount { get; init; }
    public required double? MeanViews { get; init; }
    /// <summary>Null when every message of the category is an album's element that does not stand for it.</summary>
    public required double? MeanEngagement { get; init; }
}
