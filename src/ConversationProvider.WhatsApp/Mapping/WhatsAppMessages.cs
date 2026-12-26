using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;

using System.Globalization;

namespace MultiMessengerAnalytics.ConversationProvider.WhatsApp.Mapping;

/// <summary>
/// A message of the corpus from an entry of the file: its author, moment and id, its text, the kind of its media with
/// the file's name, and what only the whole chat tells — the message it answers, the album it is a photo of. Nothing the
/// chat does not list is written: no size of a file, though an archive may tell it.
/// </summary>
internal static class WhatsAppMessages
{
    /// <param name="replyTo">The id of the message it answers, where the chat tells it.</param>
    /// <param name="album">The id of the first photo of its album, which names the album.</param>
    /// <param name="told">What the chat tells of its messages. A phone marks an edit with no time, so an edited message
    /// takes its own time as the edit's, and the chat lists no edit times; Web marks a forward with no source or date.</param>
    public static DtoMessage Of(
        WhatsAppEntry entry, string fromId, WhatsAppStamp stamp, string? replyTo = null, string? album = null,
        ProviderData told = ProviderData.None)
    {
        var message = ExportMessages.Message(
            stamp.Id.ToString(CultureInfo.InvariantCulture), fromId, stamp.Utc, entry.Text,
            new DtoMedia { Type = TypeOf(entry.Media), FileName = entry.FileName },
            told.HasFlag(ProviderData.Calls) && entry.Call is { } call ? WhatsAppCalls.Of(call) : new DtoCall(),
            reactions: []);
        message.Entities = told.HasFlag(ProviderData.Formatting) ? WhatsAppFormatting.Of(entry.Text) : [];
        message.ReplyToMessageId = replyTo;
        message.GroupedId = album ?? string.Empty;
        message.EditDate = told.HasFlag(ProviderData.Edits) && entry.IsEdited ? stamp.Utc : null;
        message.ForwardInfo = told.HasFlag(ProviderData.Forwards) && entry.IsForwarded ? new DtoForwardInfo() : null;
        return message;
    }

    /// <summary>A group's event, which stays out of every member's own messages: its people are on its action.</summary>
    public static DtoMessage OfEvent(DtoServiceAction action, WhatsAppStamp stamp) =>
        ExportMessages.Event(stamp.Id.ToString(CultureInfo.InvariantCulture), stamp.Utc, action);

    /// <summary>The trace of a message its author deleted for everyone, which stays out of their own messages.</summary>
    public static DtoMessage OfUnsent(DtoUser? author, WhatsAppStamp stamp) =>
        ExportMessages.Unsent(stamp.Id.ToString(CultureInfo.InvariantCulture), stamp.Utc, author?.Id.Id ?? string.Empty);

    /// <summary>A video message is told only by Web, so it is a video like everywhere else.</summary>
    public static DtoMediaType TypeOf(WhatsAppMedia media) => media switch
    {
        WhatsAppMedia.None => DtoMediaType.None,
        WhatsAppMedia.Photo => DtoMediaType.Photo,
        WhatsAppMedia.Video or WhatsAppMedia.VideoMessage => DtoMediaType.Video,
        WhatsAppMedia.Audio => DtoMediaType.Audio,
        WhatsAppMedia.Voice => DtoMediaType.VoiceMsg,
        WhatsAppMedia.Gif => DtoMediaType.Gif,
        WhatsAppMedia.Sticker => DtoMediaType.Sticker,
        WhatsAppMedia.File => DtoMediaType.File,
        WhatsAppMedia.Contact => DtoMediaType.Contact,
        WhatsAppMedia.Poll => DtoMediaType.Poll,
        WhatsAppMedia.Location => DtoMediaType.Geo,
        _ => DtoMediaType.Other,
    };
}
