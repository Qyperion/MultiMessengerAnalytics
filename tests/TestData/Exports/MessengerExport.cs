using MultiMessengerAnalytics.TestData.Scenario;

using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace MultiMessengerAnalytics.TestData.Exports;

/// <summary>
/// Writes a world as the two archives of a Messenger account, each a part of one export: the export of the account's
/// information, with every chat's messages from before it was encrypted end to end, and the download of secure storage,
/// with those from then on. A chat that has messages on both sides of <see cref="EncryptedFromUtc"/> lies in the first
/// archive's folder of chats that became encrypted, to be joined with its part in the second by the partner's or the
/// group's name. Messenger has no bots and no channels, and neither archive holds a reply, an edit, a forward, an album, a
/// mention, a pin, a poll or a group's events; secure storage holds no call either. The same world gives the same bytes.
/// </summary>
public static class MessengerExport
{
    public const string AccountFileName = "facebook-export.zip";
    public const string SecureStorageFileName = "messenger-chat-backup.zip";

    private const string MessagesRoot = "your_facebook_activity/messages";
    private const string CutoverBox = "e2ee_cutover";

    /// <summary>The name Messenger gives an account that is gone.</summary>
    private const string GoneAccount = "Facebook user";

    public static DateTime EncryptedFromUtc { get; } = new(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    /// <summary>The export of the account's information: every chat's messages from before the encryption.</summary>
    public static ExportedFile Account(World world)
    {
        ArgumentNullException.ThrowIfNull(world);

        List<(string Name, byte[] Content)> entries = [];
        foreach (var chat in ChatsOf(world))
        {
            var writer = new ChatWriter(world.Owner, chat);
            List<MetaMessage> before = [.. writer.Before()];
            if (before.Count == 0)
                continue;

            var box = writer.After().Any() ? CutoverBox : "inbox";
            var folder = MetaThreadJson.FolderOf(writer.Title, chat.Id);
            entries.Add(($"{MessagesRoot}/{box}/{folder}/message_1.json", MetaThreadJson.Write(
                writer.Title, writer.Participants, chat.Kind == ChatKind.Group, $"{box}/{folder}", before)));
        }

        return new ExportedFile(AccountFileName, ExportedFile.ZipType, ExportZip.Of(entries));
    }

    /// <summary>The download of secure storage: every chat's messages from the encryption on, each chat a file named after
    /// its partner or its group and its number among the download's chats.</summary>
    public static ExportedFile SecureStorage(World world)
    {
        ArgumentNullException.ThrowIfNull(world);

        List<(string Name, byte[] Content)> entries = [];
        foreach (var chat in ChatsOf(world))
        {
            var writer = new ChatWriter(world.Owner, chat);
            List<SecureStorageMessage> after = [.. writer.After()];
            if (after.Count == 0)
                continue;

            var threadName = $"{writer.Title}_{(entries.Count + 1).ToString(CultureInfo.InvariantCulture)}";
            entries.Add(($"{threadName}.json", SecureStorageJson(threadName, writer.SecureStorageParticipants, after)));
        }

        return new ExportedFile(SecureStorageFileName, ExportedFile.ZipType, ExportZip.Of(entries));
    }

    internal static string NameOf(Person person) => person.HasName ? person.FullName : GoneAccount;

    private static IEnumerable<Chat> ChatsOf(World world) =>
        world.Chats.Where(chat => chat.Kind is ChatKind.Private or ChatKind.Self or ChatKind.Group && !chat.OwnerHasLeft);

    private static byte[] SecureStorageJson(string threadName, IEnumerable<string> participants, IEnumerable<SecureStorageMessage> oldestFirst)
    {
        using var buffer = new MemoryStream();
        using (var json = new Utf8JsonWriter(buffer, new JsonWriterOptions { Indented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
        {
            json.WriteStartObject();
            json.WriteStartArray("participants");
            foreach (var name in participants)
                json.WriteStringValue(name);
            json.WriteEndArray();
            json.WriteString("threadName", threadName);
            json.WriteStartArray("messages");
            foreach (var message in oldestFirst)
                WriteSecureStorageMessage(json, message);
            json.WriteEndArray();
            json.WriteEndObject();
        }

        return buffer.ToArray();
    }

    private static void WriteSecureStorageMessage(Utf8JsonWriter json, SecureStorageMessage message)
    {
        json.WriteStartObject();
        json.WriteBoolean("isUnsent", false);
        json.WriteStartArray("media");
        if (message.Media is { } media)
        {
            json.WriteStartObject();
            json.WriteString("uri", media);
            json.WriteEndObject();
        }

        json.WriteEndArray();
        json.WriteStartArray("reactions");
        foreach (var (emoji, actor) in message.Reactions)
        {
            json.WriteStartObject();
            json.WriteString("actor", actor);
            json.WriteString("reaction", emoji);
            json.WriteEndObject();
        }

        json.WriteEndArray();
        json.WriteString("senderName", message.Sender);
        json.WriteString("text", message.Text);
        json.WriteNumber("timestamp", MetaThreadJson.MillisecondsOf(message.AtUtc));
        json.WriteString("type", message.Type);
        json.WriteEndObject();
    }

    /// <param name="Media">The place of the file sent, which tells its kind by its extension.</param>
    private sealed record SecureStorageMessage(
        string Sender, DateTime AtUtc, string Type, string Text, string? Media, IReadOnlyList<(string Emoji, string Actor)> Reactions);

    private sealed class ChatWriter(Person owner, Chat chat)
    {
        public string Title => chat.Kind switch
        {
            ChatKind.Group => chat.Name,
            ChatKind.Self => NameOf(owner),
            _ => NameOf(chat.Partner(owner)),
        };

        public IEnumerable<string> Participants => chat.Kind switch
        {
            ChatKind.Self => [NameOf(owner)],
            ChatKind.Group when chat.Roster.Count > 0 => chat.Roster.Select(place => NameOf(place.Person)),
            _ => chat.Members.OrderBy(member => member.Id == owner.Id).Select(NameOf),
        };

        /// <summary>Secure storage lists the owner twice in the chat with oneself.</summary>
        public IEnumerable<string> SecureStorageParticipants => chat.Kind == ChatKind.Self ? [NameOf(owner), NameOf(owner)] : Participants;

        public IEnumerable<MetaMessage> Before()
        {
            foreach (var entry in chat.History.Where(entry => entry.AtUtc < EncryptedFromUtc))
            {
                switch (entry)
                {
                    case Message message:
                        yield return MessageOf(message);
                        break;
                    case Call call:
                        yield return CallOf(call);
                        break;
                }
            }
        }

        public IEnumerable<SecureStorageMessage> After()
        {
            foreach (var message in chat.Messages.Where(message => message.AtUtc >= EncryptedFromUtc))
            {
                var reactions = ReactionsOf(message);
                var sender = NameOf(message.Author);
                if (message.Attachment is { Kind: AttachmentKind.Location, Place: var (latitude, longitude) })
                {
                    var place = string.Create(CultureInfo.InvariantCulture, $"messenger://location_share?lat={latitude:0.000000}&long={longitude:0.000000}");
                    yield return new SecureStorageMessage(sender, message.AtUtc, "link", place, null, reactions);
                }
                else if (message.Attachment is { } attachment && FileOf(attachment, message.AtUtc) is { } file)
                {
                    yield return new SecureStorageMessage(sender, message.AtUtc, "media", message.Text, file, reactions);
                }
                else if (message.Text.Length > 0)
                {
                    yield return new SecureStorageMessage(sender, message.AtUtc, message.Marks.Any(mark => mark.Kind == MarkKind.Link) ? "link" : "text", message.Text, null, reactions);
                }
            }
        }

        private MetaMessage MessageOf(Message message)
        {
            var sender = NameOf(message.Author);
            var draft = new MetaMessage(sender, message.AtUtc, message.Text.Length > 0 ? message.Text : null) { Reactions = ReactionsOf(message) };
            if (message.Attachment is not { } attachment)
                return draft;

            var key = attachment.Kind switch
            {
                AttachmentKind.Photo => "photos",
                AttachmentKind.Video or AttachmentKind.VideoMessage => "videos",
                AttachmentKind.VoiceMessage or AttachmentKind.Audio => "audio_files",
                AttachmentKind.Animation => "gifs",
                AttachmentKind.File => "files",
                _ => null,
            };

            var uri = $"{MessagesRoot}/inbox/{MetaThreadJson.FolderOf(Title, chat.Id)}/files/{FileNameOf(attachment, message.AtUtc)}";
            if (key is not null)
                return draft with { Files = [(key, uri)] };

            if (attachment.Kind == AttachmentKind.Sticker)
                return draft with { StickerUri = uri };

            if (attachment.Kind == AttachmentKind.LinkPreview)
                return draft;

            // An attachment the export does not hold: Meta's line about one stands in its place.
            var name = message.Author.Id == owner.Id ? "You" : FirstWordOf(sender);
            return draft with { Content = $"{name} sent an attachment." };
        }

        // The export does not say whether a call had video, and a call no one answered lasted nothing.
        private MetaMessage CallOf(Call call)
        {
            var answered = call.Outcome is CallOutcome.Answered or CallOutcome.Dropped;
            return new MetaMessage(NameOf(call.Author), call.AtUtc, "The call ended.") { CallSeconds = answered ? (long)call.Length.TotalSeconds : 0 };
        }

        private static List<(string Emoji, string Actor)> ReactionsOf(Message message) =>
            [.. message.Reactions.SelectMany(reaction => reaction.By.Select(by => (reaction.Emoji, NameOf(by))))];

        private static string? FileOf(Attachment attachment, DateTime at) => attachment.Kind switch
        {
            AttachmentKind.Photo or AttachmentKind.Video or AttachmentKind.VideoMessage or AttachmentKind.VoiceMessage or AttachmentKind.Audio
                or AttachmentKind.Animation or AttachmentKind.Sticker or AttachmentKind.File => "./media/" + FileNameOf(attachment, at),
            _ => null,
        };

        private static string FileNameOf(Attachment attachment, DateTime at)
        {
            var stem = MetaThreadJson.MillisecondsOf(at).ToString(CultureInfo.InvariantCulture);
            var extension = attachment.Kind switch
            {
                AttachmentKind.Photo => "jpeg",
                AttachmentKind.Video or AttachmentKind.VideoMessage => "mp4",
                AttachmentKind.Animation => "gif",
                AttachmentKind.VoiceMessage => "ogg",
                AttachmentKind.Audio => "mp3",
                AttachmentKind.Sticker => "webp",
                _ => Path.GetExtension(attachment.FileName ?? "file.pdf").TrimStart('.'),
            };
            return $"{stem}.{extension}";
        }

        private static string FirstWordOf(string name)
        {
            var space = name.IndexOf(' ', StringComparison.Ordinal);
            return space < 0 ? name : name[..space];
        }
    }
}
