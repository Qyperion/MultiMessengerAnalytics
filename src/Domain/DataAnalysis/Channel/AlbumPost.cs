using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.Domain.Utilities.Extensions;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Channel;

/// <summary>Telegram shows an album as one post and repeats its counters on the elements, so every figure built on
/// counters takes the album once, with each counter's maximum, and so do the gaps between posts; post counts, lengths and
/// edits still count every message.</summary>
internal sealed class AlbumPost
{
    private AlbumPost(IReadOnlyList<Message> elements)
    {
        Elements = elements;
        // The caption usually rides one element only; without one the album is its first element.
        Representative = elements.FirstOrDefault(message => !string.IsNullOrWhiteSpace(message.Text)) ?? elements[0];

        var mostReacted = elements.MaxBy(message => message.ReactionsCount) ?? elements[0];
        Reactions = mostReacted.Reactions ?? [];
        ReactionsCount = mostReacted.ReactionsCount;
        Views = elements.Max(message => message.Views);
        ForwardsCount = elements.Max(message => message.ForwardsCount);
        CommentsCount = elements.Max(message => message.CommentsCount);
    }

    public IReadOnlyList<Message> Elements { get; }

    public Message Representative { get; }

    public DateTime Date => Elements[0].Date;

    public int? Views { get; }

    public int? ForwardsCount { get; }

    public int? CommentsCount { get; }

    /// <summary>Of the element that has the most.</summary>
    public IEnumerable<Reaction> Reactions { get; }

    public int ReactionsCount { get; }

    public long EngagementActions => (long)ReactionsCount + (CommentsCount ?? 0) + (ForwardsCount ?? 0);

    public static IReadOnlyList<AlbumPost> Of(IEnumerable<Message> messages) =>
        messages
            .GroupBy(message => string.IsNullOrEmpty(message.GroupedId) ? "message:" + message.MessageId : "album:" + message.GroupedId)
            .Select(post => new AlbumPost(post.InSentOrder().ToList()))
            .ToList();
}
