using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Highlights;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Time;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.Domain.Utilities.Extensions;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Channel;

public sealed class ChannelHighlights
{
    public DayHighlight? BiggestDay { get; }
    public HourHighlight? BusiestHour { get; }

    public PostHighlight? MostViewedPost { get; }
    public PostHighlight? MostForwardedPost { get; }
    public PostHighlight? MostReactedPost { get; }
    public PostHighlight? MostCommentedPost { get; }

    /// <summary>Own (non-forwarded) text posts only.</summary>
    public PostHighlight? LongestPost { get; }

    public TimePeriod? LongestStreak { get; }
    public TimePeriod? LongestSilence { get; }

    /// <inheritdoc cref="HighlightBuilders.TopWords"/>
    public IReadOnlyList<WordElement> TopWords { get; } = [];
    public EmojiHighlight? TopEmoji { get; }
    public HashtagHighlight? TopHashtag { get; }

    internal ChannelHighlights(
        IReadOnlyCollection<Message> messages, IReadOnlyList<AlbumPost> posts, WordsStatistics words, DateStatistics dates,
        DayBoundary dayBoundary)
    {
        ArgumentNullException.ThrowIfNull(messages);
        ArgumentNullException.ThrowIfNull(posts);
        ArgumentNullException.ThrowIfNull(words);
        ArgumentNullException.ThrowIfNull(dates);

        if (messages.IsEmpty())
            return;

        BiggestDay = HighlightBuilders.BiggestDay(messages, dayBoundary);
        BusiestHour = HighlightBuilders.BusiestHour(dates);

        MostViewedPost = BuildTopPost(posts, post => post.Views);
        MostForwardedPost = BuildTopPost(posts, post => post.ForwardsCount);
        MostReactedPost = BuildTopPost(posts, post => post.ReactionsCount);
        MostCommentedPost = BuildTopPost(posts, post => post.CommentsCount);
        LongestPost = BuildLongestPost(messages);

        LongestStreak = dates.MaxPeriodWithMessages;
        LongestSilence = dates.MaxPeriodWithoutMessages;

        TopWords = HighlightBuilders.TopWords(words);
        TopEmoji = HighlightBuilders.TopEmoji(words);
        if (words.HashtagCounts.Count > 0)
            TopHashtag = new HashtagHighlight { Hashtag = words.HashtagCounts[0].Hashtag, Count = words.HashtagCounts[0].Count };
    }

    private static PostHighlight? BuildTopPost(IReadOnlyList<AlbumPost> posts, Func<AlbumPost, int?> selector) =>
        TopMessage.Of(posts.Select(post => (post.Representative, selector(post) ?? 0))) is (var top, var value)
            ? HighlightOf(top, value)
            : null;

    private static PostHighlight? BuildLongestPost(IReadOnlyCollection<Message> messages) =>
        TopMessage.LongestText(messages) is (var longest, var chars)
            ? HighlightOf(longest, chars)
            : null;

    private static PostHighlight HighlightOf(Message message, int value) => new()
    {
        PostId = message.MessageId,
        Date = message.Date,
        TextPreview = TextPreview.Of(message.Text),
        Value = value,
    };
}

public sealed record PostHighlight
{
    public required string PostId { get; init; }
    public required DateTime Date { get; init; }
    public required string TextPreview { get; init; }
    public required int Value { get; init; }
}

/// <summary><see cref="Hashtag"/> has no leading "#" and is lower-cased.</summary>
public sealed record HashtagHighlight
{
    public required string Hashtag { get; init; }
    public required int Count { get; init; }
}
