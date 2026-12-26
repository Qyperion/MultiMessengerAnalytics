using MultiMessengerAnalytics.TestData.Scenario;

using System.Globalization;
using System.Text;

namespace MultiMessengerAnalytics.TestData.Exports;

/// <summary>Writes a world as the ZIP archive of an Instagram export: the account's profile and a folder of each chat
/// with one person, of the chat with oneself and of each group. Instagram has no bots and no channels, and its archive
/// holds no reply, edit, album, mention, pin, poll or group's member list with ranks: those the world loses. A forward
/// is a reel sent on, a call two lines of Meta's own (its start and its end with the length), and an attachment the
/// archive does not hold Meta's line about one. The same world gives the same bytes.</summary>
public static class InstagramExport
{
    public const string FileName = "instagram-export.zip";

    private const string MessagesRoot = "your_instagram_activity/messages/inbox";
    private const string ProfilePath = "personal_information/personal_information/personal_information.json";

    /// <summary>The name Instagram gives an account that is gone.</summary>
    private const string GoneAccount = "Instagram User";

    /// <param name="withProfile">False for an archive without the account's profile: with no chat with one person,
    /// nothing then tells whose it is.</param>
    public static ExportedFile Write(World world, bool withProfile = true)
    {
        ArgumentNullException.ThrowIfNull(world);

        List<(string Name, byte[] Content)> entries = [];
        if (withProfile)
            entries.Add((ProfilePath, Profile(world.Owner)));

        foreach (var chat in world.Chats.Where(chat => chat.Kind is ChatKind.Private or ChatKind.Self or ChatKind.Group && !chat.OwnerHasLeft))
        {
            var writer = new ChatWriter(world.Owner, chat);
            var folder = MetaThreadJson.FolderOf(writer.Title, chat.Id);
            entries.Add(($"{MessagesRoot}/{folder}/message_1.json", MetaThreadJson.Write(
                writer.Title, writer.Participants, chat.Kind == ChatKind.Group, $"inbox/{folder}", writer.Messages())));
        }

        return new ExportedFile(FileName, ExportedFile.ZipType, ExportZip.Of(entries));
    }

    internal static string NameOf(Person person) => person.HasName ? person.FullName : GoneAccount;

    private static byte[] Profile(Person owner)
    {
        var json = $$"""
            {
              "profile_user": [ {
                "media_map_data": {},
                "string_map_data": {
                  "Name": { "href": "", "value": "{{owner.FullName}}", "timestamp": 0 },
                  "Username": { "href": "", "value": "{{owner.Username ?? string.Empty}}", "timestamp": 0 }
                }
              } ]
            }
            """;
        return Encoding.UTF8.GetBytes(json);
    }

    private sealed class ChatWriter(Person owner, Chat chat)
    {
        private const string Reels = "https://www.instagram.com/reel/";

        public string Title => chat.Kind switch
        {
            ChatKind.Group => chat.Name,
            ChatKind.Self => NameOf(owner),
            _ => NameOf(chat.Partner(owner)),
        };

        /// <summary>A group lists its members of now; a chat with one person both of them.</summary>
        public IEnumerable<string> Participants => chat.Kind switch
        {
            ChatKind.Self => [NameOf(owner)],
            ChatKind.Group when chat.Roster.Count > 0 => chat.Roster.Select(place => NameOf(place.Person)),
            _ => chat.Members.OrderBy(member => member.Id == owner.Id).Select(NameOf),
        };

        public IEnumerable<MetaMessage> Messages()
        {
            foreach (var entry in chat.History)
            {
                switch (entry)
                {
                    case Message message:
                        yield return MessageOf(message);
                        break;
                    case Call call:
                        foreach (var line in CallLines(call))
                            yield return line;
                        break;
                    case GroupEvent change when chat.Kind == ChatKind.Group && EventLine(change) is { } line:
                        yield return new MetaMessage(NameOf(change.Author), change.AtUtc, line);
                        break;
                }
            }
        }

        private MetaMessage MessageOf(Message message)
        {
            var sender = NameOf(message.Author);
            var reactions = message.Reactions.SelectMany(reaction => reaction.By.Select(by => (reaction.Emoji, NameOf(by)))).ToList();
            var text = message.Text.Length > 0 ? message.Text : null;
            if (message.Forwarded is { } forward)
            {
                // A reel sent on carries its publisher's caption, never words of the sender's.
                var reel = Reels + ReelOf(message.AtUtc) + "/";
                return new MetaMessage(sender, message.AtUtc, Content: null)
                {
                    Share = (reel, text, forward.From?.Username ?? forward.FromName),
                    Reactions = reactions,
                };
            }

            var draft = new MetaMessage(sender, message.AtUtc, text) { Reactions = reactions };
            return message.Attachment is { } attachment ? WithAttachment(draft, message, attachment) : draft;
        }

        private MetaMessage WithAttachment(MetaMessage draft, Message message, Attachment attachment)
        {
            var key = attachment.Kind switch
            {
                AttachmentKind.Photo => "photos",
                AttachmentKind.Video or AttachmentKind.VideoMessage => "videos",
                AttachmentKind.VoiceMessage or AttachmentKind.Audio => "audio_files",
                AttachmentKind.Animation => "gifs",
                _ => null,
            };

            var uri = $"{MessagesRoot}/{MetaThreadJson.FolderOf(Title, chat.Id)}/media/{MetaThreadJson.MillisecondsOf(message.AtUtc).ToString(CultureInfo.InvariantCulture)}";
            if (key is not null)
                return draft with { Files = [(key, uri)] };

            if (attachment.Kind == AttachmentKind.Sticker)
                return draft with { StickerUri = uri + ".webp" };

            // A link's preview is not kept; any other attachment is Meta's line about one, in place of a caption.
            if (attachment.Kind == AttachmentKind.LinkPreview)
                return draft;

            return draft with { Content = message.Author.Id == owner.Id ? "You sent an attachment." : $"{NameOf(message.Author)} sent an attachment." };
        }

        // The caller's start of the call, then its end: with the length when it was answered, at none when it was not.
        private IEnumerable<MetaMessage> CallLines(Call call)
        {
            var caller = NameOf(call.Author);
            var isVideo = call.Kind != CallKind.Voice;
            var who = call.Author.Id == owner.Id ? "You" : caller;
            yield return new MetaMessage(caller, call.AtUtc, $"{who} started {(isVideo ? "a video chat" : "an audio call")}");

            var answered = call.Outcome is CallOutcome.Answered or CallOutcome.Dropped;
            var length = answered ? (long)call.Length.TotalSeconds : 0;
            yield return new MetaMessage(caller, call.AtUtc.AddSeconds(Math.Max(length, 20)), isVideo ? "Video chat ended" : "Audio call ended")
            {
                CallSeconds = length,
            };
        }

        // Meta writes who joined by a link and who created the group in lines the reader takes for its own, so they are
        // left out.
        private string? EventLine(GroupEvent change)
        {
            var by = Actor(change.Author);
            return change.Change switch
            {
                GroupChange.Added => $"{by} added {MetaThreadJson.Listed([.. change.Members.Select(Named)])} to the group.",
                GroupChange.Left => $"{NameOf(change.Author)} left the group.",
                GroupChange.Removed => $"{by} removed {MetaThreadJson.Listed([.. change.Members.Select(Named)])} from the group.",
                GroupChange.Renamed => $"{by} named the group {change.Title}.",
                _ => null,
            };
        }

        private string Actor(Person person) => person.Id == owner.Id ? "You" : NameOf(person);

        private string Named(Person person) => person.Id == owner.Id ? "you" : NameOf(person);

        private static string ReelOf(DateTime at) => "R" + MetaThreadJson.MillisecondsOf(at).ToString(CultureInfo.InvariantCulture);
    }
}
