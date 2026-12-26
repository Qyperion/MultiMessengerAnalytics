using MultiMessengerAnalytics.TestData.Scenario;

using System.Globalization;
using System.Text.Json;

namespace MultiMessengerAnalytics.TestData.Exports;

/// <summary>A message of the export: who wrote it, what it answers, came from or came through, its attachment, its text
/// cut into marked pieces, and its reactions.</summary>
internal static class TelegramMessageWriter
{
    internal const string NotIncluded = "(File not included. Change data exporting settings to download.)";

    public static void Write(Utf8JsonWriter json, TelegramEntry entry, Message message)
    {
        if (message.EditedAtUtc is { } edited)
            TelegramDesktopExport.WriteTime(json, "edited", edited);

        WriteAuthor(json, entry.Chat, message);
        if (message.Forwarded is { } forward)
        {
            json.WriteString("forwarded_from", forward.FromName);
            if (forward.From is { } from)
                json.WriteString("forwarded_from_id", TelegramDesktopExport.UserPeer(from));
        }

        if (message.Answers is { } answered)
            json.WriteNumber("reply_to_message_id", entry.IdOf(answered));
        if (message.ViaBot is { Username: { } bot })
            json.WriteString("via_bot", "@" + bot);
        if (message.Attachment is { } attachment)
            WriteAttachment(json, attachment);

        TelegramTextWriter.Write(json, message.Text, message.Marks);
        if (message.Reactions.Count > 0)
            WriteReactions(json, message.Reactions);
    }

    private static void WriteAuthor(Utf8JsonWriter json, Chat chat, Message message)
    {
        if (chat.Kind != ChatKind.Channel)
        {
            TelegramDesktopExport.WritePerson(json, "from", message.Author);
            return;
        }

        json.WriteString("from", chat.Name);
        json.WriteString("from_id", TelegramDesktopExport.ChannelPeer(chat));
        if (chat.SignsPosts)
            json.WriteString("author", message.Author.FullName);
    }

    private static void WriteAttachment(Utf8JsonWriter json, Attachment attachment)
    {
        switch (attachment.Kind)
        {
            case AttachmentKind.Photo:
                json.WriteString("photo", NotIncluded);
                WriteSize(json, "photo_file_size", attachment);
                json.WriteNumber("width", 1280);
                json.WriteNumber("height", 960);
                break;
            case AttachmentKind.Location when attachment.Place is var (latitude, longitude):
                json.WriteStartObject("location_information");
                json.WriteNumber("latitude", Math.Round(latitude, 6));
                json.WriteNumber("longitude", Math.Round(longitude, 6));
                json.WriteEndObject();
                break;
            case AttachmentKind.Contact when attachment.Contact is { } contact:
                json.WriteStartObject("contact_information");
                json.WriteString("first_name", contact.FirstName);
                json.WriteString("last_name", contact.LastName);
                json.WriteString("phone_number", contact.Phone ?? string.Empty);
                json.WriteEndObject();
                break;
            case AttachmentKind.Poll when attachment.Poll is { } poll:
                WritePoll(json, poll);
                break;
            case AttachmentKind.Other:
                json.WriteString("game_title", "Word Race");
                json.WriteString("game_description", "Find the longest word.");
                break;
            case AttachmentKind.LinkPreview or AttachmentKind.Die:
                // The export keeps the link in the text and no preview of it, and nothing of a thrown die.
                break;
            default:
                WriteFile(json, attachment);
                break;
        }
    }

    private static void WriteFile(Utf8JsonWriter json, Attachment attachment)
    {
        json.WriteString("file", NotIncluded);
        if (attachment.FileName is { } fileName)
            json.WriteString("file_name", fileName);
        WriteSize(json, "file_size", attachment);
        if (MediaTypeOf(attachment.Kind) is { } mediaType)
            json.WriteString("media_type", mediaType);
        if (attachment.Sticker is { } sticker)
            json.WriteString("sticker_emoji", sticker.Emoji);
        if (attachment.MimeType is { } mimeType)
            json.WriteString("mime_type", mimeType);
        if (attachment.Length is { } length)
            json.WriteNumber("duration_seconds", (long)length.TotalSeconds);
    }

    private static string? MediaTypeOf(AttachmentKind kind) => kind switch
    {
        AttachmentKind.Sticker => "sticker",
        AttachmentKind.Animation => "animation",
        AttachmentKind.Video => "video_file",
        AttachmentKind.VideoMessage => "video_message",
        AttachmentKind.VoiceMessage => "voice_message",
        AttachmentKind.Audio => "audio_file",
        _ => null,
    };

    private static void WriteSize(Utf8JsonWriter json, string name, Attachment attachment)
    {
        if (attachment.SizeBytes is { } size)
            json.WriteNumber(name, size);
    }

    private static void WritePoll(Utf8JsonWriter json, Poll poll)
    {
        json.WriteStartObject("poll");
        json.WriteString("question", poll.Question);
        json.WriteBoolean("closed", poll.IsClosed);
        json.WriteNumber("total_voters", poll.Voters);
        json.WriteStartArray("answers");
        foreach (var option in poll.Options)
        {
            json.WriteStartObject();
            json.WriteString("text", option.Text);
            json.WriteNumber("voters", option.Voters);
            json.WriteBoolean("chosen", option.IsOwnersChoice);
            json.WriteEndObject();
        }

        json.WriteEndArray();
        json.WriteEndObject();
    }

    private static void WriteReactions(Utf8JsonWriter json, IReadOnlyList<Reaction> reactions)
    {
        json.WriteStartArray("reactions");
        foreach (var reaction in reactions)
        {
            json.WriteStartObject();
            json.WriteString("type", reaction.CustomEmojiId is null ? "emoji" : "custom_emoji");
            json.WriteNumber("count", reaction.Count);
            if (reaction.CustomEmojiId is { } documentId)
                json.WriteString("document_id", PictureOf(documentId));
            else
                json.WriteString("emoji", reaction.Emoji);

            if (reaction.By.Count > 0)
                WriteReactors(json, reaction);

            json.WriteEndObject();
        }

        json.WriteEndArray();
    }

    // The export names a custom emoji by where it saved its picture, not by its id; some it could not get.
    private static string PictureOf(long customEmojiId) => customEmojiId % 5 == 0
        ? "(unavailable)"
        : string.Create(CultureInfo.InvariantCulture, $"stickers/AnimatedSticker ({customEmojiId % 100}).tgs");

    private static void WriteReactors(Utf8JsonWriter json, Reaction reaction)
    {
        json.WriteStartArray("recent");
        foreach (var reactor in reaction.By)
        {
            json.WriteStartObject();
            TelegramDesktopExport.WritePerson(json, "from", reactor);
            json.WriteString("date", reaction.LastAtUtc.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture));
            json.WriteEndObject();
        }

        json.WriteEndArray();
    }
}
