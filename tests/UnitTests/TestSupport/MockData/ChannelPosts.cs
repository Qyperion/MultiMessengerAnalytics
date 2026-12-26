using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

internal static class ChannelPosts
{
    public static Message Post(
        string id,
        DateTime date,
        string text = "",
        int? views = null,
        int? forwards = null,
        int? comments = null,
        IEnumerable<Reaction>? reactions = null,
        MediaType media = MediaType.None,
        bool forwarded = false,
        string fromId = "",
        string postAuthor = "",
        string groupedId = "") => new()
        {
            MessageId = id,
            FromId = fromId,
            Date = date,
            Text = text,
            IsPost = true,
            Views = views,
            ForwardsCount = forwards,
            CommentsCount = comments,
            Reactions = reactions?.ToList() ?? [],
            Media = new Media { Type = media },
            IsForwarded = forwarded,
            PostAuthor = postAuthor,
            GroupedId = groupedId,
        };

    /// <summary>One post of ten photos, its counters where Telegram puts them: views and forwards on every photo, the
    /// views of the first the highest, the reactions and the comments on one alone. As a post: 100 000 views, 50 forwards,
    /// 50 comments and 900 reactions, an engagement rate of 1%.</summary>
    public static IEnumerable<Message> TenPhotoAlbum(DateTime date, string caption = "", string postAuthor = "") =>
        Enumerable.Range(0, 10).Select(photo => Post(
            $"album-{photo}", date,
            text: photo == 0 ? caption : "",
            views: 100_000 - photo * 1_000,
            forwards: 50,
            comments: photo == 3 ? 50 : 0,
            reactions: photo == 3 ? [React("👍", 900)] : [],
            media: MediaType.Photo,
            postAuthor: postAuthor,
            groupedId: "album"));

    public static Reaction React(string emoji, int count, bool custom = false) =>
        new() { Emoji = emoji, Count = count, IsCustomEmoji = custom };
}
