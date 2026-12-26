namespace MultiMessengerAnalytics.Domain.Models;

public enum MediaType
{
    None,
    Photo,
    Video,
    Audio,
    Sticker,
    File,
    WebLink,
    Geo,
    VoiceMsg,
    VideoMsg,
    Other,
    Gif,
    Poll,
    Dice,
    Contact,

    /// <summary>A reel or a long video someone else posted, sent on.</summary>
    SharedReel,

    /// <summary>A post someone else published, sent on.</summary>
    SharedPost,

    /// <summary>A story sent on, or answered.</summary>
    SharedStory,
}
