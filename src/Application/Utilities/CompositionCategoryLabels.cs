using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;
using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Application.Utilities;

public static class CompositionCategoryLabels
{
    public static IReadOnlyDictionary<MessageCompositionCategory, string> ByCategory { get; } = new Dictionary<MessageCompositionCategory, string>
    {
        [MessageCompositionCategory.Call] = "Calls",
        [MessageCompositionCategory.VoiceVideo] = new VoiceLabels(HasVideoMessages: true).Messages,
        [MessageCompositionCategory.Media] = "Media",
        [MessageCompositionCategory.Forwarded] = "Forwarded",
        [MessageCompositionCategory.Link] = "Links",
        [MessageCompositionCategory.EmojiOnly] = "Emoji-only",
        [MessageCompositionCategory.MicroText] = "Micro text",
        [MessageCompositionCategory.LongText] = "Long text",
        [MessageCompositionCategory.NormalText] = "Normal text",
        [MessageCompositionCategory.Other] = "Service / other",
    };

    private static readonly IReadOnlyDictionary<MessageCompositionCategory, string> WithoutVideoMessages =
        new Dictionary<MessageCompositionCategory, string>(ByCategory)
        {
            [MessageCompositionCategory.VoiceVideo] = new VoiceLabels(HasVideoMessages: false).Messages,
        };

    public static IReadOnlyDictionary<MessageCompositionCategory, string> For(MediaTypeSet mediaTypes) =>
        VoiceLabels.For(mediaTypes).HasVideoMessages ? ByCategory : WithoutVideoMessages;

    /// <summary>A channel counts only posts, so its <see cref="MessageCompositionCategory.Other"/> holds no service records.</summary>
    public static IReadOnlyDictionary<MessageCompositionCategory, string> ForChannels { get; } =
        new Dictionary<MessageCompositionCategory, string>(ByCategory)
        {
            [MessageCompositionCategory.Other] = "Other",
        };

    /// <summary>The buckets a chat's message can go into, in lower case and in the order it takes the first that fits.</summary>
    public static IReadOnlyList<string> ChatPriority(MediaTypeSet mediaTypes, bool tellsCalls, bool tellsForwards) =>
        [.. tellsCalls ? ["calls"] : Array.Empty<string>(), .. MediaAndTextPriority(mediaTypes, tellsForwards), "service"];

    /// <summary>A post is never a call.</summary>
    public static IReadOnlyList<string> ChannelPriority(MediaTypeSet mediaTypes, bool tellsForwards) =>
        [.. MediaAndTextPriority(mediaTypes, tellsForwards), "other"];

    /// <summary>A source without recorded messages, other media or forwards fills no such bucket.</summary>
    private static IEnumerable<string> MediaAndTextPriority(MediaTypeSet mediaTypes, bool tellsForwards)
    {
        if (mediaTypes.Contains(MediaType.VoiceMsg) || mediaTypes.Contains(MediaType.VideoMsg))
            yield return VoiceLabels.For(mediaTypes).CompositionBucket;
        if (Enum.GetValues<MediaType>().Any(type => !IsOutsideMediaBucket(type) && mediaTypes.Contains(type)))
            yield return "media";
        if (tellsForwards)
            yield return "forwarded";
        foreach (var bucket in new[] { "links", "emoji-only", "micro", "long", "normal text" })
            yield return bucket;
    }

    private static bool IsOutsideMediaBucket(MediaType type) =>
        type is MediaType.None or MediaType.WebLink or MediaType.VoiceMsg or MediaType.VideoMsg;
}
