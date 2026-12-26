namespace MultiMessengerAnalytics.ConversationProvider.Models.Utility;

public enum DtoMediaType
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

    /// <summary>A reel or an IGTV video someone posted on Instagram, sent on.</summary>
    SharedReel,

    /// <summary>An Instagram post sent on.</summary>
    SharedPost,

    /// <summary>An Instagram story sent on, or answered.</summary>
    SharedStory,
}
