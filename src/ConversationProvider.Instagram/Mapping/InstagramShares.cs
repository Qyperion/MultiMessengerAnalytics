using MultiMessengerAnalytics.ConversationProvider.MetaExport.Reading;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;

namespace MultiMessengerAnalytics.ConversationProvider.Instagram.Mapping;

/// <summary>What a share is shows only in its link.</summary>
internal static class InstagramShares
{
    private const string InstagramHost = "instagram.com";

    public static DtoMediaType TypeOf(RawShare share)
    {
        if (share.ProfileUsername is not null)
            return DtoMediaType.Contact;

        if (string.IsNullOrEmpty(share.Link))
            return DtoMediaType.Other;

        if (!Uri.TryCreate(share.Link, UriKind.Absolute, out var link))
            return DtoMediaType.WebLink;

        if (link.Host.Contains("giphy", StringComparison.OrdinalIgnoreCase))
            return DtoMediaType.Gif;

        if (!IsInstagram(link.Host))
            return DtoMediaType.WebLink;

        return FirstSegment(link) switch
        {
            "reel" or "reels" or "tv" => DtoMediaType.SharedReel,
            "p" => DtoMediaType.SharedPost,
            "stories" => DtoMediaType.SharedStory,
            _ => DtoMediaType.WebLink,
        };
    }

    /// <summary>The shares whose accompanying text, when there is one, is Meta's line about an attachment.</summary>
    public static bool IsReelOrPost(RawShare? share) =>
        share is not null && TypeOf(share) is DtoMediaType.SharedReel or DtoMediaType.SharedPost;

    private static bool IsInstagram(string host) =>
        host.Equals(InstagramHost, StringComparison.OrdinalIgnoreCase)
        || host.EndsWith("." + InstagramHost, StringComparison.OrdinalIgnoreCase);

    private static string FirstSegment(Uri link) =>
        link.Segments is [_, var first, ..] ? first.TrimEnd('/').ToLowerInvariant() : string.Empty;
}
