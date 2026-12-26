using MultiMessengerAnalytics.ConversationProvider.Models.Utility;

namespace MultiMessengerAnalytics.ConversationProvider;

public static class ProviderMediaTypes
{
    /// <summary>What a messenger attaches to a message itself, as opposed to posts passed on from a feed.</summary>
    public static IReadOnlySet<DtoMediaType> Attachments { get; } = new HashSet<DtoMediaType>
    {
        DtoMediaType.Photo,
        DtoMediaType.Video,
        DtoMediaType.Audio,
        DtoMediaType.Sticker,
        DtoMediaType.File,
        DtoMediaType.WebLink,
        DtoMediaType.Geo,
        DtoMediaType.VoiceMsg,
        DtoMediaType.VideoMsg,
        DtoMediaType.Other,
        DtoMediaType.Gif,
        DtoMediaType.Poll,
        DtoMediaType.Dice,
        DtoMediaType.Contact,
    };
}
