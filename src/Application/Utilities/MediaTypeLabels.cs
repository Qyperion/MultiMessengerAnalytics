using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Application.Utilities;

/// <summary>
/// A <see cref="MediaType.WebLink"/> message carries a link preview, while "Links" counts the URLs in messages, so the
/// two are named apart. Exported files keep the enum names: there they are part of the data format.
/// </summary>
public static class MediaTypeLabels
{
    public static string Singular(MediaType type) => type switch
    {
        MediaType.None => "Text",
        MediaType.Photo => "Photo",
        MediaType.Video => "Video",
        MediaType.Audio => "Audio",
        MediaType.Sticker => "Sticker",
        MediaType.File => "File",
        MediaType.WebLink => "Link preview",
        MediaType.Geo => "Location",
        MediaType.VoiceMsg => "Voice message",
        MediaType.VideoMsg => "Video message",
        MediaType.Gif => "GIF",
        MediaType.Poll => "Poll",
        MediaType.Dice => "Dice",
        MediaType.Contact => "Contact",
        MediaType.Other => "Other",
        MediaType.SharedReel => "Shared reel",
        MediaType.SharedPost => "Shared post",
        MediaType.SharedStory => "Story",
        _ => type.ToString(),
    };

    public static string Plural(MediaType type) => type switch
    {
        MediaType.None => "Text",
        MediaType.Photo => "Photos",
        MediaType.Video => "Videos",
        MediaType.Audio => "Audio",
        MediaType.Sticker => "Stickers",
        MediaType.File => "Files",
        MediaType.WebLink => "Links",
        MediaType.Geo => "Locations",
        MediaType.VoiceMsg => "Voice messages",
        MediaType.VideoMsg => "Video messages",
        MediaType.Gif => "GIFs",
        MediaType.Poll => "Polls",
        MediaType.Dice => "Dice",
        MediaType.Contact => "Contacts",
        MediaType.Other => "Other",
        MediaType.SharedReel => "Shared reels",
        MediaType.SharedPost => "Shared posts",
        MediaType.SharedStory => "Stories",
        _ => type.ToString(),
    };

    public const string LinksNotCountedAsMedia = "Links (not counted as media)";

    public static string PluralOfMessages(MediaType type) => type == MediaType.WebLink ? "Link previews" : Plural(type);
}
