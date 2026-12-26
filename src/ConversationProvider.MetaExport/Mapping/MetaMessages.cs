using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.MetaExport.Reading;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;

namespace MultiMessengerAnalytics.ConversationProvider.MetaExport.Mapping;

/// <summary>What a message of either of Meta's exports holds, read the same way for both.</summary>
internal static class MetaMessages
{
    public static DtoMessage Message(
        string messageId, string fromId, long timestampMs, string? text, DtoMedia media, DtoCall call, IEnumerable<DtoReaction> reactions) =>
        ExportMessages.Message(messageId, fromId, DateOf(timestampMs), text ?? string.Empty, media, call, reactions);

    public static DateTime DateOf(long timestampMs) => DateTimeOffset.FromUnixTimeMilliseconds(timestampMs).UtcDateTime;

    /// <param name="idOfName">Who a name is within the chat.</param>
    public static IReadOnlyList<DtoReaction> ReactionsOf(IEnumerable<RawReaction> reactions, Func<string, string> idOfName) =>
        ExportReactions.Grouped(reactions, reaction => reaction.Emoji, reaction => idOfName(reaction.ActorName));

    /// <summary>A photo, a video, an audio file, a GIF or a sticker, the first of them the message holds; null for a
    /// message of none. Several photos sent together are one message: the export marks no album.</summary>
    public static DtoMedia? SentMediaOf(RawMessage raw)
    {
        if (raw.Photos > 0)
            return new DtoMedia { Type = DtoMediaType.Photo };

        if (raw.Videos > 0)
            return new DtoMedia { Type = DtoMediaType.Video };

        if (raw.AudioFiles > 0)
            return new DtoMedia { Type = DtoMediaType.VoiceMsg };

        if (raw.Gifs > 0)
            return new DtoMedia { Type = DtoMediaType.Gif };

        if (raw.HasSticker)
            return new DtoMedia { Type = DtoMediaType.Sticker };

        return null;
    }
}
